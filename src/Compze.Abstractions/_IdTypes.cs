using System.Text.Json.Serialization;
using Compze.Abstractions.Infrastructure;
using Compze.Contracts;

namespace Compze.Abstractions;

[JsonConverter(typeof(EntityIdJsonConverter))]
public class EntityId<TPrimitive>(TPrimitive value) : ValueWrapper<TPrimitive>(Argument.Assert(!Equals(value, default(TPrimitive))).__(value))
   where TPrimitive : IEquatable<TPrimitive>;

[JsonConverter(typeof(EntityIdJsonConverter))]
public class EntityId(Guid value) : EntityId<Guid>(value)
{
   ///<summary>A new <see cref="EntityId"/>, of a new random <see cref="Guid"/>.</summary>
   public static EntityId New() => new(Guid.NewGuid());
}
