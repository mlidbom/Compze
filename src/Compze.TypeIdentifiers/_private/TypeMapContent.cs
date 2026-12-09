using System.Reflection;

namespace Compze.TypeIdentifiers._private;

///<summary>Everything a <see cref="TypeMap"/> answers from: the GUID of each type mapped to one, the type each retired GUID is read as, the<br/>
/// assemblies declared stable-named, and the public key tokens whose assemblies' types keep their .NET names.</summary>
///<remarks>Two type maps of equal content answer every question alike in each contextual reflection context, so<br/>
/// <see cref="TypeMap.WithContent"/> hands out one map for equal content, and what is built for a map, such as a serializer's options, is<br/>
/// built once for every container that declares the same.</remarks>
///<remarks>Equality takes in every field, found by reflection rather than listed: a field added later is compared without anyone remembering<br/>
/// to. A content compared on less than all of it could hand a container a map that answers differently from what the container declared,<br/>
/// and its values would be written with the wrong type ids. A field whose type lacks value equality is compared by reference, which only<br/>
/// keeps maps from being shared.</remarks>
sealed class TypeMapContent : IEquatable<TypeMapContent>
{
   static readonly FieldInfo[] EveryField = typeof(TypeMapContent).GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);

   internal TypeMapContent(IEnumerable<(Type Type, Guid Guid)> leafTypeMappings,
                           IEnumerable<(Guid RetiredGuid, Type ReadAs)> retiredGuids,
                           IEnumerable<(Type OpenGenericType, Guid Guid)> openGenericTypeMappings,
                           IEnumerable<Assembly> assembliesDeclaredStableNamed,
                           IEnumerable<string> stablePublicKeyTokens)
   {
      LeafTypeMappings = new SetWithValueEquality<(Type Type, Guid Guid)>(leafTypeMappings);
      RetiredGuids = new SetWithValueEquality<(Guid RetiredGuid, Type ReadAs)>(retiredGuids);
      OpenGenericTypeMappings = new SetWithValueEquality<(Type OpenGenericType, Guid Guid)>(openGenericTypeMappings);
      AssembliesDeclaredStableNamed = new SetWithValueEquality<Assembly>(assembliesDeclaredStableNamed);
      StablePublicKeyTokens = new SetWithValueEquality<string>(stablePublicKeyTokens);
   }

   ///<summary>Each leaf type mapped to a GUID of its own, with that GUID.</summary>
   internal SetWithValueEquality<(Type Type, Guid Guid)> LeafTypeMappings { get; }

   ///<summary>Each retired GUID, with the type a persisted type string holding it is read as.</summary>
   internal SetWithValueEquality<(Guid RetiredGuid, Type ReadAs)> RetiredGuids { get; }

   ///<summary>Each generic type definition mapped to a GUID of its own, with that GUID.</summary>
   internal SetWithValueEquality<(Type OpenGenericType, Guid Guid)> OpenGenericTypeMappings { get; }

   ///<summary>The assemblies declared stable-named: the ids of their types are the types' .NET names.</summary>
   internal SetWithValueEquality<Assembly> AssembliesDeclaredStableNamed { get; }

   ///<summary>The public key tokens of the assemblies whose types keep their .NET names as their ids, such as .NET's own.</summary>
   internal SetWithValueEquality<string> StablePublicKeyTokens { get; }

   public bool Equals(TypeMapContent? other) => other is not null && EveryField.All(field => Equals(field.GetValue(this), field.GetValue(other)));
   public override bool Equals(object? obj) => Equals(obj as TypeMapContent);
   public override int GetHashCode() => EveryField.Aggregate(0, (hashCode, field) => HashCode.Combine(hashCode, field.GetValue(this)));
}
