using System.Text.Json.Serialization.Metadata;
using Compze.Contracts;
using Compze.TypeIdentifiers;
using Compze.TypeIdentifiers._internal;
using static Compze.Contracts.Contract;

namespace Compze.Serialization.SystemTextJson._private;

///<summary>What <see cref="CompzesJsonSerializerOptions"/> are made from: a type map's mappings and a serializer's rules, equal for every<br/>
/// container whose type map maps the same types and whose serializer has the same rules.</summary>
sealed class WhatTheOptionsAreMadeFrom : IEquatable<WhatTheOptionsAreMadeFrom>
{
   //wip: the measurement prototype of CompzesJsonSerializerOptions.SharedAcrossContainers: this compares the types the map lists, not
   //   their GUIDs, retired GUIDs or the stable-named assemblies.
   readonly HashSet<Type> _typesMappedToAGuidOfTheirOwn;
   readonly HashSet<Type> _openGenericTypesMappedToAGuidOfTheirOwn;
   readonly int _hashCode;

   internal WhatTheOptionsAreMadeFrom(ITypeMap typeMap, Action<JsonTypeInfo>[] rulesOfTheSerializer)
   {
      var listing = typeMap as ITypeMapListingItsMappedTypes;
      State.Assert(listing != null, () => $"The type map, a {typeMap.GetType().FullName}, can't list the types it maps.");
      TypeMap = typeMap;
      RulesOfTheSerializer = rulesOfTheSerializer;
      _typesMappedToAGuidOfTheirOwn = [..listing.TypesMappedToAGuidOfTheirOwn];
      _openGenericTypesMappedToAGuidOfTheirOwn = [..listing.OpenGenericTypesMappedToAGuidOfTheirOwn];
      _hashCode = HashCode.Combine(_typesMappedToAGuidOfTheirOwn.Count, _openGenericTypesMappedToAGuidOfTheirOwn.Count, rulesOfTheSerializer.Length,
                                   _typesMappedToAGuidOfTheirOwn.Aggregate(0, (combined, it) => combined ^ it.GetHashCode()));
   }

   internal ITypeMap TypeMap { get; }
   internal Action<JsonTypeInfo>[] RulesOfTheSerializer { get; }

   public bool Equals(WhatTheOptionsAreMadeFrom? other) =>
      other != null
   && RulesOfTheSerializer.SequenceEqual(other.RulesOfTheSerializer)
   && _typesMappedToAGuidOfTheirOwn.SetEquals(other._typesMappedToAGuidOfTheirOwn)
   && _openGenericTypesMappedToAGuidOfTheirOwn.SetEquals(other._openGenericTypesMappedToAGuidOfTheirOwn);

   public override bool Equals(object? obj) => Equals(obj as WhatTheOptionsAreMadeFrom);

   public override int GetHashCode() => _hashCode;
}
