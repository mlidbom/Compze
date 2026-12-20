using Compze.Abstractions;
using Compze.Contracts;
using Compze.Tessaging.Endpoints.ExactlyOnce;

namespace Compze.Tessaging.TessageBus;

///<summary>Names an ordering partition of an exactly-once endpoint: the tessages of one ordering partition are handled one at a<br/>
/// time, in the order the endpoint's inbox admitted them, while tessages of different ordering partitions are handled at the<br/>
/// same time. An endpoint's ordering partitioner returns it for a tessage: see<br/>
/// <see cref="ExactlyOnceEndpointBuilder.PartitionTheHandlingOrderBy"/>.</summary>
///<remarks>Usually the id of the thing the tessage concerns, such as a taggregate's id. Two ids are the same ordering partition<br/>
/// when they were made from equal values: a <see cref="Guid"/> and an <see cref="EntityId"/> of the same value are the same,<br/>
/// and no <see cref="Named"/> one equals either.</remarks>
public readonly struct OrderingPartitionId : IEquatable<OrderingPartitionId>
{
   //review-naming: OrderingPartitionId, after Magnus's draft on topic 9440928fd3fc4df0834eaab63c62f6ed, and Named: put to him on
   //   topic 7d123507fdf24e51ba7681154c449938 ("Order per key: the public API's snames").
   readonly Guid _id;
   readonly string? _name;

   OrderingPartitionId(Guid id, string? name)
   {
      _id = id;
      _name = name;
   }

   ///<summary>The ordering partition of the thing with the id <paramref name="id"/>.</summary>
   public static OrderingPartitionId FromGuid(Guid id) => new(id, name: null);

   ///<summary>The ordering partition of the entity with the id <paramref name="id"/>, such as a taggregate.</summary>
   ///<remarks>No implicit conversion from <see cref="EntityId"/> goes with it: an <see cref="EntityId"/> is a class, so a partitioner's<br/>
   /// <c>null</c>, which declines a tessage, would convert through it into the partition of a missing id, and throw.</remarks>
   public static OrderingPartitionId FromEntityId(EntityId id) => FromGuid(Argument.NotNull(id).__(id).Value);

   ///<summary>The same as <see cref="FromGuid"/>.</summary>
   public static implicit operator OrderingPartitionId(Guid id) => FromGuid(id);

   ///<summary>The ordering partition named <paramref name="name"/>: for a thing with no <see cref="Guid"/> for an id, and for a<br/>
   /// partition that is no one thing's, such as one for every tessage of a type.</summary>
   public static OrderingPartitionId Named(string name) => new(Guid.Empty, Argument.NotNull(name).__(name));

   ///<inheritdoc />
   public bool Equals(OrderingPartitionId other) => _id == other._id && string.Equals(_name, other._name, StringComparison.Ordinal);

   ///<inheritdoc />
   public override bool Equals(object? obj) => obj is OrderingPartitionId other && Equals(other);

   ///<inheritdoc />
   public override int GetHashCode() => HashCode.Combine(_id, _name is null ? 0 : StringComparer.Ordinal.GetHashCode(_name));

   ///<summary>Whether <paramref name="left"/> and <paramref name="right"/> are the same ordering partition.</summary>
   public static bool operator ==(OrderingPartitionId left, OrderingPartitionId right) => left.Equals(right);

   ///<summary>Whether <paramref name="left"/> and <paramref name="right"/> are different ordering partitions.</summary>
   public static bool operator !=(OrderingPartitionId left, OrderingPartitionId right) => !left.Equals(right);

   ///<summary>The name of a <see cref="Named"/> ordering partition, or else the text of its id.</summary>
   public override string ToString() => _name ?? _id.ToString();
}
