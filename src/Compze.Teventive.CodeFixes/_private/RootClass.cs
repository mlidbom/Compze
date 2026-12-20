using Compze.Teventive.Analyzers._internal;
using Microsoft.CodeAnalysis;

namespace Compze.Teventive.CodeFixes._private;

/// <summary>
/// The class the code fix adds for the root of a taggregate's tevents that has none: abstract, deriving from Compze's<br/>
/// <c>TaggregateTevent</c>, or <c>TaggregateTeventWithIdentity</c> for a root of <c>ITaggregateTeventWithIdentity</c>, or, for the root of<br/>
/// a taggregate that inherits another, the class of the other's root; with a constructor that takes nothing, and one that takes the<br/>
/// taggregate's id, for its created tevents.
/// </summary>
sealed class RootClass
{
   internal INamedTypeSymbol Interface { get; }
   internal string Name { get; }
   internal string Accessibility { get; }

   /// <summary>The class it derives from, as its new file names it.</summary>
   internal string BaseClass { get; }

   /// <summary>Whether it has a constructor that takes the taggregate's id: the class it derives from has one.</summary>
   internal bool HasTaggregateIdParameter { get; }

   /// <summary>The name of that constructor's parameter, such as <c>userId</c> for <c>UserTevent</c>.</summary>
   internal string TaggregateIdParameterName { get; }

   RootClass(INamedTypeSymbol @interface, string baseClass, bool hasTaggregateIdParameter)
   {
      Interface = @interface;
      Name = TeventClassShape.GetClassName(@interface);
      Accessibility = TeventClassShape.GetAccessibility(@interface);
      BaseClass = baseClass;
      HasTaggregateIdParameter = hasTaggregateIdParameter;
      var taggregate = Name.EndsWith("Tevent", StringComparison.Ordinal) && Name.Length > "Tevent".Length ? Name.Substring(0, Name.Length - "Tevent".Length) : "Taggregate";
      TaggregateIdParameterName = TeventClassShape.GetParameterName($"{taggregate}Id");
   }

   /// <summary>The class to add for <paramref name="root"/>, or null where the class it derives from can't be found.</summary>
   internal static RootClass? FromInterface(INamedTypeSymbol root, TaggregateTevents tevents, Compilation compilation, Spelling spelling)
   {
      if(root.Interfaces.Any(it => it.Name == "ITaggregateTeventWithIdentity" && tevents.IsCompzeSymbol(it))) return new RootClass(root, "TaggregateTeventWithIdentity", hasTaggregateIdParameter: true);
      if(root.Interfaces.Any(it => tevents.IsRootOnlyBaseInterface(it))) return new RootClass(root, "TaggregateTevent", hasTaggregateIdParameter: true);

      var inheritedRoot = root.Interfaces.FirstOrDefault(tevents.IsRoot);
      if(inheritedRoot is null || new AssemblyTeventClasses(inheritedRoot.ContainingAssembly).FindDeclaringClass(inheritedRoot) is not {} baseRootClass) return null;
      var hasTaggregateIdConstructor = baseRootClass.InstanceConstructors.Any(it => it.Parameters.Length == 1 && it.Parameters[0].Type.Name == "EntityId" && IsAccessibleToDerivedClass(compilation, it));
      return new RootClass(root, spelling.FormatType(baseRootClass), hasTaggregateIdConstructor);
   }

   static bool IsAccessibleToDerivedClass(Compilation compilation, IMethodSymbol constructor) =>
      constructor.DeclaredAccessibility is Microsoft.CodeAnalysis.Accessibility.Public or Microsoft.CodeAnalysis.Accessibility.Protected or Microsoft.CodeAnalysis.Accessibility.ProtectedOrInternal
      || constructor.DeclaredAccessibility is Microsoft.CodeAnalysis.Accessibility.Internal or Microsoft.CodeAnalysis.Accessibility.ProtectedAndInternal
      && SymbolEqualityComparer.Default.Equals(constructor.ContainingAssembly, compilation.Assembly);

   /// <summary>Its constructors, as a class nested in it calls them.</summary>
   internal IReadOnlyList<BaseConstructor> Constructors =>
      HasTaggregateIdParameter
         ? [new BaseConstructor([], false), new BaseConstructor([new ConstructorParameter("EntityId", TaggregateIdParameterName)], true)]
         : [new BaseConstructor([], false)];
}
