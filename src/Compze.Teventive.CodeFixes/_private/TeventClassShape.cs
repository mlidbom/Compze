using Compze.Teventive.Analyzers._internal;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace Compze.Teventive.CodeFixes._private;

/// <summary>
/// The shape of one tevent class the code fix adds: its name, the interface it declares, the class it derives from and the arguments<br/>
/// it passes that class's constructor, its constructor's parameters, and the properties that store their values.
/// </summary>
sealed class TeventClassShape
{
   internal INamedTypeSymbol Interface { get; }
   internal string Name { get; }
   internal string Accessibility { get; }
   internal bool IsAbstract { get; }

   /// <summary>The class it derives from, as the code it is added to names it.</summary>
   internal string BaseClass { get; }

   /// <summary>What it passes the constructor of the class it derives from: the parameters of its own that it takes on for it.</summary>
   internal IReadOnlyList<string> BaseConstructorArguments { get; }

   /// <summary>Its primary constructor's parameters: those it takes on for the class it derives from, then one for each of its properties.</summary>
   internal IReadOnlyList<ConstructorParameter> Parameters { get; }

   internal IReadOnlyList<StoredProperty> Properties { get; }

   TeventClassShape(INamedTypeSymbol @interface, bool isAbstract, string baseClass, BaseConstructor baseConstructor, IReadOnlyList<StoredProperty> properties)
   {
      Interface = @interface;
      Name = GetClassName(@interface);
      Accessibility = GetAccessibility(@interface);
      IsAbstract = isAbstract;
      BaseClass = baseClass;
      BaseConstructorArguments = baseConstructor.Parameters.Select(it => it.Name).ToList();
      Parameters = [..baseConstructor.Parameters, ..properties.Select(it => new ConstructorParameter(it.Type, it.Parameter))];
      Properties = properties;
   }

   /// <summary>
   /// The classes of <paramref name="interfaces"/>, each nested in the one before, which it derives from, the first in, and from,<br/>
   /// <paramref name="anchor"/>: the existing tevent class of the interface they are nested in. Null where they can't be added.
   /// </summary>
   internal static IReadOnlyList<TeventClassShape>? CreateNestedClassShapes(IReadOnlyList<INamedTypeSymbol> interfaces, INamedTypeSymbol anchor, TaggregateTevents tevents, Compilation compilation, Spelling spelling) =>
      CreateNestedClassShapes(interfaces,
                            anchor.Name,
                            GetConstructors(anchor, compilation, spelling),
                            new HashSet<INamedTypeSymbol>(anchor.AllInterfaces.Select(it => it.OriginalDefinition), SymbolEqualityComparer.Default),
                            tevents,
                            spelling);

   /// <summary>As <see cref="CreateNestedClassShapes(System.Collections.Generic.IReadOnlyList{Microsoft.CodeAnalysis.INamedTypeSymbol},Microsoft.CodeAnalysis.INamedTypeSymbol,Compze.Teventive.Analyzers._internal.TaggregateTevents,Microsoft.CodeAnalysis.Compilation,Compze.Teventive.CodeFixes._private.Spelling)"/>, nested in the root's class the code fix adds too.</summary>
   internal static IReadOnlyList<TeventClassShape>? CreateNestedClassShapes(IReadOnlyList<INamedTypeSymbol> interfaces, RootClass rootClass, TaggregateTevents tevents, Spelling spelling) =>
      CreateNestedClassShapes(interfaces,
                            rootClass.Name,
                            rootClass.Constructors,
                            new HashSet<INamedTypeSymbol>(rootClass.Interface.AllInterfaces.Append(rootClass.Interface).Select(it => it.OriginalDefinition), SymbolEqualityComparer.Default),
                            tevents,
                            spelling);

   static IReadOnlyList<TeventClassShape>? CreateNestedClassShapes(IReadOnlyList<INamedTypeSymbol> interfaces,
                                                                  string anchorName,
                                                                  IReadOnlyList<BaseConstructor> anchorConstructors,
                                                                  HashSet<INamedTypeSymbol> implementedAbove,
                                                                  TaggregateTevents tevents,
                                                                  Spelling spelling)
   {
      var shapes = new List<TeventClassShape>();
      var baseClass = anchorName;
      var baseConstructors = anchorConstructors;
      var namesAbove = new HashSet<string>(StringComparer.Ordinal) { anchorName };
      for(var index = 0; index < interfaces.Count; index++)
      {
         var @interface = interfaces[index];
         var isLastInterface = index == interfaces.Count - 1;
         var properties = GetStoredProperties(@interface, implementedAbove, tevents, spelling);
         var baseConstructor = BaseConstructor.FindPreferredConstructor(baseConstructors, isCreationTevent: isLastInterface && IsCreationTevent(@interface));
         if(properties is null || baseConstructor is null || !namesAbove.Add(GetClassName(@interface))) return null;

         var shape = new TeventClassShape(@interface, isAbstract: !isLastInterface, baseClass, baseConstructor, properties);
         if(shape.Parameters.Select(it => it.Name).Distinct(StringComparer.Ordinal).Count() != shape.Parameters.Count) return null;
         shapes.Add(shape);

         baseClass = shape.Name;
         baseConstructors = [new BaseConstructor(shape.Parameters, baseConstructor.HasTaggregateIdParameter)];
         implementedAbove.UnionWith(@interface.AllInterfaces.Append(@interface).Select(it => it.OriginalDefinition));
      }
      return shapes;
   }

   /// <summary>
   /// The properties of <paramref name="interface"/>, and of the tevent interfaces it extends, that no class above implements, each once,<br/>
   /// those of the interfaces it extends first: null where two of one name have different types, which one property can't implement.
   /// </summary>
   static IReadOnlyList<StoredProperty>? GetStoredProperties(INamedTypeSymbol @interface, HashSet<INamedTypeSymbol> implementedAbove, TaggregateTevents tevents, Spelling spelling)
   {
      var byName = new Dictionary<string, IPropertySymbol>(StringComparer.Ordinal);
      var properties = new List<StoredProperty>();
      foreach(var property in @interface.AllInterfaces.Reverse().Append(@interface)
                                        .Where(it => tevents.IsTaggregateTeventInterface(it) && !implementedAbove.Contains(it.OriginalDefinition))
                                        .SelectMany(it => it.GetMembers().OfType<IPropertySymbol>().Where(member => !member.IsStatic && !member.IsIndexer)))
      {
         if(byName.TryGetValue(property.Name, out var sameName))
         {
            if(!SymbolEqualityComparer.Default.Equals(sameName.Type, property.Type)) return null;
            continue;
         }
         byName.Add(property.Name, property);
         properties.Add(new StoredProperty(spelling.FormatType(property.Type), property.Name, GetAccessors(property), GetParameterName(property.Name)));
      }
      return properties;
   }

   static IReadOnlyList<BaseConstructor> GetConstructors(INamedTypeSymbol anchor, Compilation compilation, Spelling spelling) =>
      anchor.InstanceConstructors
            .Where(it => compilation.IsSymbolAccessibleWithin(it, anchor))
            .Select(it => new BaseConstructor(it.Parameters.Select(parameter => new ConstructorParameter(spelling.FormatType(parameter.Type), parameter.Name)).ToList(),
                                              it.Parameters.Length == 1 && it.Parameters[0].Type.Name == "EntityId"))
            .ToList();

   static bool IsCreationTevent(INamedTypeSymbol @interface) =>
      @interface.AllInterfaces.Any(it => it.Name == "ITaggregateCreatedTevent" && it.ContainingNamespace.ToDisplayString() == "Compze.Teventive.Taggregates.Tevents");

   static string GetAccessors(IPropertySymbol property) =>
      property.SetMethod is null ? "get;" : property.SetMethod.IsInitOnly ? "get; init;" : "get; set;";

   /// <summary>The name of the class of <paramref name="interface"/>: its name without the <c>I</c> it may start with, such as <c>UserTevent</c> for <c>IUserTevent</c>.</summary>
   internal static string GetClassName(INamedTypeSymbol @interface) =>
      @interface.Name.Length > 1 && @interface.Name[0] == 'I' && char.IsUpper(@interface.Name[1]) ? @interface.Name.Substring(1) : @interface.Name;

   /// <summary>How the class of <paramref name="interface"/> is declared accessible: public, as the interface, or else internal.</summary>
   internal static string GetAccessibility(INamedTypeSymbol @interface) =>
      @interface.DeclaredAccessibility == Microsoft.CodeAnalysis.Accessibility.Public ? "public" : "internal";

   /// <summary>The name of the parameter that sets the property <paramref name="propertyName"/>: the name, starting in lower case, such as <c>newEmail</c>.</summary>
   internal static string GetParameterName(string propertyName)
   {
      var name = char.ToLowerInvariant(propertyName[0]) + propertyName.Substring(1);
      return SyntaxFacts.GetKeywordKind(name) != SyntaxKind.None ? "@" + name : name;
   }
}
