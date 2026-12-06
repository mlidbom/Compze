using Compze.Contracts;

namespace Compze.Tessaging.Endpoints._private;

///<summary>One instance of an endpoint: the endpoint's <see cref="EndpointId"/>, which stays the same across its restarts,<br/>
/// and an <see cref="Id"/> of the instance's own, new each time the endpoint is composed, as when its process restarts or<br/>
/// hands over to a new process.</summary>
///<remarks>A peer tells this instance from an earlier or a later one of the same endpoint by its <see cref="Id"/>: a start notice<br/>
/// is addressed to the subscriber instance whose advertisement the publisher installed, and a subscriber accepts a<br/>
/// publisher's best-effort tevents from one of its instances at a time.</remarks>
///<remarks>The <see cref="Id"/> is a version-7 GUID, whose first 48 bits are the time the instance was created, in milliseconds<br/>
/// since the Unix epoch. That is what lets a subscriber tell which of two instances of a publisher is the newer one<br/>
/// (<see cref="StartedAfter"/>).</remarks>
sealed class EndpointInstance : IEquatable<EndpointInstance>
{
   const int VersionOfAGuidThatStartsWithItsCreationTime = 7;
   const int GuidLength = 16;
   const int BytesOfTheCreationTime = 6;

   ///<summary>The instance <paramref name="id"/> of <paramref name="endpoint"/>, as a peer named it.</summary>
   internal EndpointInstance(EndpointId endpoint, Guid id)
   {
      Argument.NotNull(endpoint);
      Argument.Assert(IsAnInstanceId(id), () => $"An endpoint instance's id is a version-7 GUID, which starts with its creation time: {id} is not.");
      Endpoint = endpoint;
      Id = id;
   }

   ///<summary>A new instance of <paramref name="endpoint"/>, created now.</summary>
   internal static EndpointInstance CreatedNow(EndpointId endpoint) => new(endpoint, Guid.CreateVersion7());

   ///<summary>Whether <paramref name="id"/> can be an instance's <see cref="Id"/>: a version-7 GUID.</summary>
   internal static bool IsAnInstanceId(Guid id) => id.Version == VersionOfAGuidThatStartsWithItsCreationTime;

   internal EndpointId Endpoint { get; }
   internal Guid Id { get; }

   ///<summary>When the instance was created, by the clock of the machine it was created on: the time at the start of its<br/>
   /// <see cref="Id"/>.</summary>
   internal DateTimeOffset StartedAt
   {
      get
      {
         Span<byte> id = stackalloc byte[GuidLength];
         Id.TryWriteBytes(id, bigEndian: true, out _);
         var millisecondsSinceTheUnixEpoch = 0L;
         foreach(var idByte in id[..BytesOfTheCreationTime]) millisecondsSinceTheUnixEpoch = (millisecondsSinceTheUnixEpoch << 8) | idByte;
         return DateTimeOffset.FromUnixTimeMilliseconds(millisecondsSinceTheUnixEpoch);
      }
   }

   ///<summary>Whether this instance was created after <paramref name="other"/>, an instance of the same endpoint: by the time<br/>
   /// at the start of each <see cref="Id"/>, and, within one millisecond, by the rest of the ids, so that every peer decides<br/>
   /// alike.</summary>
   ///<remarks>The times are the clocks of the machines the two instances were created on. Two instances are ordered wrong when<br/>
   /// they were created on machines whose clocks differ by more than the time between the two creations, or on one machine<br/>
   /// whose clock was set back by more than that between them. Each decision made on this order is one that ordering the<br/>
   /// instances wrong keeps safe: a subscriber that orders a publisher's instances so only loses more of their tevents, and<br/>
   /// never handles them out of order (see<br/>
   /// <c>src/Compze.Tessaging/dev_docs/WIP/best-effort-delivery-across-a-publishers-instances.md</c>), and of two instances of<br/>
   /// a best-effort endpoint that meet, the one that stops says so, naming the other (see<br/>
   /// <c>src/Compze.Tessaging/dev_docs/when-two-instances-of-an-endpoint-meet.md</c>).</remarks>
   internal bool StartedAfter(EndpointInstance other)
   {
      Argument.Assert(other.Endpoint == Endpoint, () => $"Only two instances of one endpoint are ordered: {this} and {other} are not.");
      Span<byte> mine = stackalloc byte[GuidLength];
      Span<byte> theirs = stackalloc byte[GuidLength];
      Id.TryWriteBytes(mine, bigEndian: true, out _);
      other.Id.TryWriteBytes(theirs, bigEndian: true, out _);
      return mine.SequenceCompareTo(theirs) > 0;
   }

   public bool Equals(EndpointInstance? other) => other is not null && other.Endpoint == Endpoint && other.Id == Id;
   public override bool Equals(object? obj) => obj is EndpointInstance other && Equals(other);
   public override int GetHashCode() => HashCode.Combine(Endpoint, Id);
   public static bool operator ==(EndpointInstance? left, EndpointInstance? right) => Equals(left, right);
   public static bool operator !=(EndpointInstance? left, EndpointInstance? right) => !Equals(left, right);

   public override string ToString() => $"instance {Id} of endpoint {Endpoint}";
}
