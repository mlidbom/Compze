using System.Collections;
using System.Text.Json.Serialization;
using Compze.Abstractions;
using Compze.Contracts;
using Compze.TypeIdentifiers;
using Compze.TypeIdentifiers._internal;
using static Compze.Contracts.Contract;

namespace Compze.Serialization.SystemTextJson._private;

///<summary>The types the <see cref="ITypeMap"/> can list that a value may have, with each one's <see cref="TypeId"/>: what System.Text.Json's<br/>
/// polymorphism needs, as it takes every derived type of a declared type when it makes the declared type's contract.</summary>
///<remarks>The type map lists the types an assembly maps to a GUID of their own, and the types of the assemblies declared stable-named,<br/>
/// whose ids are their names. It can't list the constructed types of a generic type definition it maps, whose ids it composes when<br/>
/// asked, nor the framework's types, whose names it keeps as well.</remarks>
sealed class TypesTheTypeMapLists
{
   readonly ITypeMap _typeMap;
   readonly ITypeMapListingItsMappedTypes _listing;
   readonly Type[] _typesThatCanBeWrittenWithTheirTypeId;
   readonly HashSet<Type> _listed;
   readonly Type[] _typesWrittenAsNoObject;

   internal TypesTheTypeMapLists(ITypeMap typeMap)
   {
      _typeMap = typeMap;
      var listing = typeMap as ITypeMapListingItsMappedTypes;
      State.Assert(listing != null, () => $"The type map, a {typeMap.GetType().FullName}, can't list the types it maps, which System.Text.Json's polymorphism needs.");
      _listing = listing;
      var identifiedTypes = _listing.TypesMappedToAGuidOfTheirOwn.Concat(_listing.TypesOfTheAssembliesDeclaredStableNamed).Where(it => typeMap.TryGetId(it, out _)).ToArray();
      _typesThatCanBeWrittenWithTheirTypeId = [..identifiedTypes.Where(CanBeWrittenWithItsTypeId)];
      _listed = [.._typesThatCanBeWrittenWithTheirTypeId];
      _typesWrittenAsNoObject = [..identifiedTypes.Where(IsWrittenAsNoObject)];
   }

   ///<summary>Whether <paramref name="type"/> is one of the types listed, which System.Text.Json's polymorphism may take as a derived type.</summary>
   internal bool Lists(Type type) => _listed.Contains(type);

   ///<summary>Each listed type, other than <paramref name="declaredType"/> itself, that a value declared as <paramref name="declaredType"/> can have.</summary>
   internal Type[] AssignableTo(Type declaredType) => _typesThatCanBeWrittenWithTheirTypeId.Where(it => it != declaredType && declaredType.IsAssignableFrom(it)).ToArray();

   internal string TypeIdOf(Type type) => _typeMap.GetId(type).CanonicalString;

   ///<summary>Whether the type map lists every type a value declared as the interface or abstract class <paramref name="declaredType"/> can have,<br/>
   /// and at least one: so that System.Text.Json's own polymorphism can write and read such values.</summary>
   ///<remarks>It can't when the framework's types may implement <paramref name="declaredType"/>, as they may a type whose name the type map<br/>
   /// keeps, or when a generic type definition it maps may: a taggregate's wrapper tevents are such, constructed over the tevent each wraps.<br/>
   /// Nor when one of the types it identifies is written as no object, but as a collection or through a converter of its own: that one is<br/>
   /// written wrapped beside its <c>$type</c>, which System.Text.Json's polymorphism doesn't do.</remarks>
   internal bool ListsTheTypesOfEveryValueDeclaredAs(Type declaredType) =>
      !_listing.KeepsTheNameOf(declaredType)
   && !_listing.OpenGenericTypesMappedToAGuidOfTheirOwn.Any(it => SomeConstructionOf(it, declaredType))
   && !_typesWrittenAsNoObject.Any(declaredType.IsAssignableFrom)
   && AssignableTo(declaredType).Length > 0;

   ///<summary>Whether a type constructed from <paramref name="genericTypeDefinition"/> may be of <paramref name="declaredType"/>: the definition,<br/>
   /// a class it derives from or an interface it implements is the declared type, or of the same generic type definition.</summary>
   static bool SomeConstructionOf(Type genericTypeDefinition, Type declaredType) =>
      TheTypesItIs(genericTypeDefinition).Any(it => it == declaredType || it.IsGenericType && declaredType.IsGenericType && it.GetGenericTypeDefinition() == declaredType.GetGenericTypeDefinition());

   static IEnumerable<Type> TheTypesItIs(Type type)
   {
      for(var current = type; current != null; current = current.BaseType) yield return current;
      foreach(var implemented in type.GetInterfaces()) yield return implemented;
   }

   ///<summary>Whether a value of <paramref name="type"/> can be written as an object with a <c>$type</c>: a type that has instances of its<br/>
   /// own, and that System.Text.Json writes as an object, not as a collection, nor through a converter, as Compze's ids are.</summary>
   static bool CanBeWrittenWithItsTypeId(Type type) =>
      type is { IsAbstract: false, IsInterface: false, ContainsGenericParameters: false }
   && !type.IsDefined(typeof(JsonConverterAttribute), inherit: false)
   && !IsACollection(type);

   ///<summary>Whether a value of <paramref name="type"/> is written as no object: a type that has instances of its own, and that System.Text.Json<br/>
   /// writes as a collection, or through a converter of its own.</summary>
   static bool IsWrittenAsNoObject(Type type) =>
      type is { IsAbstract: false, IsInterface: false, ContainsGenericParameters: false }
   && (type.IsDefined(typeof(JsonConverterAttribute), inherit: false) || IsACollection(type));

   static bool IsACollection(Type type) => type != typeof(string) && typeof(IEnumerable).IsAssignableFrom(type);
}
