using System.Reflection.Metadata;
using System.Security.Cryptography;
using System.Text;
using Compze.Tessaging._private.Routing;
using Compze.TypeIdentifiers;

namespace Compze.Tessaging._internal.SqlLayer.StoredTessageTypes;

///<summary>The type closure of a tevent type, as the ids of the types in it: every type that a subscription matching the tevent can be built<br/>
/// from (<see cref="TeventTypeClosures"/>). It says what could match the tevent in the build that published it, also to a later build<br/>
/// whose types have changed.</summary>
///<remarks>A constructed generic type is in it as its parts, its definition and its type arguments: a covariant type that is its own type<br/>
/// argument is matched by endlessly many constructed types, all of the same few parts.</remarks>
class TeventTypeClosure
{
   ///<summary>Computed from <see cref="TypeIds"/>, so that every build whose types say the same has the same closure.</summary>
   internal Guid Id { get; }

   ///<summary>The canonical ids of the types in the closure, constructed generic types as their parts.</summary>
   internal IReadOnlySet<string> TypeIds { get; }

   internal TeventTypeClosure(IEnumerable<string> typeIds)
   {
      TypeIds = typeIds.SelectMany(GetParts).ToHashSet(StringComparer.Ordinal);
      Id = new Guid(SHA256.HashData(Encoding.UTF8.GetBytes(string.Join('\n', TypeIds.Order(StringComparer.Ordinal)))).AsSpan(0, 16));
   }

   ///<summary>Whether any of <paramref name="advertisedTypeIds"/> could be a subscription that matches a tevent with this closure: whether<br/>
   /// all of its parts are in the closure.</summary>
   ///<remarks>True for every subscription that matched when the tevent was published, since such a subscription is built of nothing else.<br/>
   /// It can be true for one that didn't match, as for a wrapper around a type that stood elsewhere in the closure.</remarks>
   ///<param name="advertisedTypeIds">The ids of the types a peer advertises, whether <paramref name="typeMap"/> has them or not.</param>
   ///<param name="typeMap">This build's, which reads the id of a type that was merged into another as that other type's.</param>
   internal bool CouldBeMatchedByAnyOf(IEnumerable<string> advertisedTypeIds, ITypeMap typeMap)
   {
      var closure = TypeIds.Select(ReadAsCurrentId).ToHashSet(StringComparer.Ordinal);
      return advertisedTypeIds.Any(advertised => GetParts(ReadAsCurrentId(advertised)).Select(ReadAsCurrentId).All(closure.Contains));

      string ReadAsCurrentId(string typeId) => typeMap.TryGetId(typeId, out var current) ? current.CanonicalString : typeId;
   }

   ///<summary>Without the limit, a type id of more than 20 types can't be parsed: a constructed generic type, its definition and each type argument count.</summary>
   static readonly TypeNameParseOptions NoLimit = new() { MaxNodes = int.MaxValue };

   ///<summary>A type id is spelled as an assembly-qualified type name, with a GUID for the name of a mapped type, and is parsed as one.</summary>
   static IEnumerable<string> GetParts(string typeId) => GetParts(TypeName.Parse(typeId, NoLimit));

   static IEnumerable<string> GetParts(TypeName type) =>
      type.IsArray
         ? GetParts(type.GetElementType())
         : type.IsConstructedGenericType
            ? [Format(type.GetGenericTypeDefinition()), ..type.GetGenericArguments().SelectMany(GetParts)]
            : [Format(type)];

   static string Format(TypeName type) => $"{type.FullName}, {type.AssemblyName?.Name}";
}
