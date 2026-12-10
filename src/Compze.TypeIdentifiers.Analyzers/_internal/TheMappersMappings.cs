using Compze.TypeIdentifiers.Analyzers._private;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Operations;

namespace Compze.TypeIdentifiers.Analyzers._internal;

/// <summary>
/// The types an assembly's type mapper maps, as read from the calls on the registrar in its <c>Map</c> method:<br/>
/// <c>map.Map&lt;TheType&gt;("…")</c> and <c>map.MapOpenGeneric(typeof(TheType&lt;&gt;), "…")</c>, whether one after the other or as<br/>
/// statements of their own; and each part of the method that can't be read so, which leaves which types it maps unknown.
/// </summary>
/// <remarks>
/// Read from the code, not run: a mapping is read wherever in the method it is written, and a part that could map types the reading<br/>
/// can't see, such as the registrar passed to another method, or <c>MapOpenGeneric</c> given a <see cref="System.Type"/> that is no<br/>
/// <c>typeof</c>, is a part that can't be read.
/// </remarks>
sealed class TheMappersMappings
{
   readonly HashSet<INamedTypeSymbol> _mappedTypes;

   /// <summary>The mapper's <c>Map</c> method as its source declares it: null when this assembly's source doesn't declare it.</summary>
   internal BaseMethodDeclarationSyntax? MapMethod { get; }

   /// <summary>The registrar the <c>Map</c> method is given, which it maps types with: null when <see cref="MapMethod"/> is.</summary>
   internal IParameterSymbol? Registrar { get; }

   /// <summary>Each part of the mapper that can't be read, which leaves which types it maps unknown.</summary>
   internal IReadOnlyList<UnreadableMapping> WhatCantBeRead { get; }

   /// <summary>Whether every part of the mapper could be read, so that which types it maps is known.</summary>
   internal bool CanAllBeRead => WhatCantBeRead.Count == 0;

   TheMappersMappings(BaseMethodDeclarationSyntax? mapMethod, IParameterSymbol? registrar, HashSet<INamedTypeSymbol> mappedTypes, IReadOnlyList<UnreadableMapping> whatCantBeRead)
   {
      MapMethod = mapMethod;
      Registrar = registrar;
      _mappedTypes = mappedTypes;
      WhatCantBeRead = whatCantBeRead;
   }

   /// <summary>
   /// Whether the mapper maps <paramref name="type"/>: the type itself with <c>Map&lt;T&gt;</c>, or, for a generic type, its<br/>
   /// definition with <c>MapOpenGeneric</c>. A constructed generic type mapped with <c>Map&lt;T&gt;</c>, such as <c>Map&lt;TheType&lt;int&gt;&gt;</c>,<br/>
   /// maps only that one, not the definition.
   /// </summary>
   internal bool Maps(INamedTypeSymbol type) => _mappedTypes.Contains(type.OriginalDefinition);

   /// <summary>
   /// Reads what <paramref name="mapper"/> maps from its <c>Map</c> method, with <paramref name="semanticModelOf"/> giving the semantic<br/>
   /// model of the syntax tree that declares it.
   /// </summary>
   internal static TheMappersMappings Of(TheAssemblysTypeMapper mapper, Func<SyntaxTree, SemanticModel> semanticModelOf, CancellationToken cancellation)
   {
      var mapMethodSymbol = mapper.Types.AssemblyTypeMapper.GetMembers("Map").OfType<IMethodSymbol>().FirstOrDefault() is {} interfacesMapMethod
                               ? mapper.Mapper.FindImplementationForInterfaceMember(interfacesMapMethod) as IMethodSymbol
                               : null;
      var mapMethod = !mapper.IsDeclaredInTheAssembly ? null : mapMethodSymbol?.DeclaringSyntaxReferences
                                     .Select(it => it.GetSyntax(cancellation))
                                     .OfType<BaseMethodDeclarationSyntax>()
                                     .FirstOrDefault(it => it.Body is not null || it.ExpressionBody is not null);
      if(mapMethodSymbol is null || mapMethod is null)
         return new TheMappersMappings(null, null, [], [new UnreadableMapping(mapper.Declaration.ApplicationSyntaxReference?.GetSyntax(cancellation).GetLocation() ?? Location.None,
                                                                              $"'{Display.Of(mapper.Mapper)}' declares no Map method in this assembly's source")]);

      var reading = new Reading(mapper.Types, mapMethodSymbol.Parameters[0]);
      reading.Read(semanticModelOf(mapMethod.SyntaxTree).GetOperation(mapMethod, cancellation));
      return new TheMappersMappings(mapMethod, mapMethodSymbol.Parameters[0], reading.MappedTypes, reading.WhatCantBeRead);
   }

   /// <summary>The reading of one <c>Map</c> method's operations: what each call on the registrar maps, and what can't be read.</summary>
   sealed class Reading
   {
      readonly CompzeTypeIdentifiersTypes _types;
      readonly IParameterSymbol _registrar;
      internal HashSet<INamedTypeSymbol> MappedTypes { get; } = new(SymbolEqualityComparer.Default);
      internal List<UnreadableMapping> WhatCantBeRead { get; } = [];

      internal Reading(CompzeTypeIdentifiersTypes types, IParameterSymbol registrar)
      {
         _types = types;
         _registrar = registrar;
      }

      internal void Read(IOperation? mapMethod)
      {
         if(mapMethod is null) return;
         foreach(var operation in mapMethod.DescendantsAndSelf())
         {
            switch(operation)
            {
               case IInvocationOperation invocation when _types.IsAMethodOfTheRegistrar(invocation.TargetMethod):
                  ReadTheCall(invocation);
                  CheckTheRegistrarItReturnsGoesNowhereElse(invocation);
                  break;
               case IParameterReferenceOperation reference when SymbolEqualityComparer.Default.Equals(reference.Parameter, _registrar):
                  CheckItIsCalled(reference);
                  break;
            }
         }
      }

      void ReadTheCall(IInvocationOperation call)
      {
         switch(call.TargetMethod.Name)
         {
            case "Map":
               if(call.TargetMethod.TypeArguments[0] is ITypeParameterSymbol typeParameter)
                  CantRead(call, $"Map<{typeParameter.Name}> maps a type parameter, which names no type until the code runs");
               else if(call.TargetMethod.TypeArguments[0] is INamedTypeSymbol type && IsADefinition(type))
                  MappedTypes.Add(type);
               break;
            case "MapOpenGeneric":
               if(call.Arguments.FirstOrDefault(it => it.Parameter?.Ordinal == 0)?.Value is ITypeOfOperation { TypeOperand: INamedTypeSymbol openGenericType })
                  MappedTypes.Add(openGenericType.OriginalDefinition);
               else
                  CantRead(call, "MapOpenGeneric is given a type that is no typeof(TheType<>), which names no type until the code runs");
               break;
            case "ReadRetiredTypeAs":
               break;
            default:
               CantRead(call, $"{call.TargetMethod.Name} is a method of the registrar that this analyzer doesn't know");
               break;
         }
      }

      /// <summary>
      /// Each method of the registrar returns it, so that its calls can follow one another. Used as anything but the registrar of<br/>
      /// the next call, or left unused at the end of a statement, it may reach code that maps types this reading doesn't see.
      /// </summary>
      void CheckTheRegistrarItReturnsGoesNowhereElse(IInvocationOperation call)
      {
         var isCalledNext = call.Parent is IInvocationOperation next && ReferenceEquals(next.Instance, call) && _types.IsAMethodOfTheRegistrar(next.TargetMethod);
         if(!isCalledNext && call.Parent is not IExpressionStatementOperation)
            CantRead(call, "the registrar it returns goes on to other code, which may map types this analyzer doesn't see");
      }

      void CheckItIsCalled(IParameterReferenceOperation registrar)
      {
         if(registrar.Parent is not IInvocationOperation call || !ReferenceEquals(call.Instance, registrar) || !_types.IsAMethodOfTheRegistrar(call.TargetMethod))
            CantRead(registrar, $"the registrar, '{_registrar.Name}', goes on to other code, which may map types this analyzer doesn't see");
      }

      void CantRead(IOperation operation, string why) => WhatCantBeRead.Add(new UnreadableMapping(operation.Syntax.GetLocation(), why));

      static bool IsADefinition(INamedTypeSymbol type) => SymbolEqualityComparer.Default.Equals(type, type.OriginalDefinition);
   }
}
