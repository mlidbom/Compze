using Compze.Internals.Contracts;

namespace Compze.Tessaging.Endpoints._private;

///<summary>One instance of an endpoint: the endpoint's <see cref="EndpointId"/>, which stays the same across its restarts,<br/>
/// and an <see cref="Id"/> of the instance's own, new each time the endpoint is composed, as when its process restarts or<br/>
/// hands over to a new process.</summary>
///<remarks>A peer distinguishes this instance from an earlier or a later one of the same endpoint by its <see cref="Id"/>: a start notice<br/>
/// is addressed to the subscriber instance whose advertisement the publisher installed, and a subscriber accepts a<br/>
/// publisher's best-effort tevents from one of its instances at a time.</remarks>
///<remarks>The <see cref="Id"/> is a version-7 GUID, whose first 48 bits are the time the instance was created, in milliseconds<br/>
/// since the Unix epoch. That is what lets a subscriber determine which of two instances of a publisher is the newer one<br/>
/// (<see cref="IsNewerThan"/>).</remarks>
sealed class EndpointInstance : IEquatable<EndpointInstance>
{
   const int TimestampGuidVersion = 7;
   const int GuidLength = 16;
   const int TimestampByteCount = 6;

   ///<summary>The instance <paramref name="id"/> of <paramref name="endpoint"/>, as a peer named it.</summary>
   internal EndpointInstance(EndpointId endpoint, Guid id)
   {
      Argument.NotNull(endpoint);
      Argument.Assert(IsInstanceId(id), $"An endpoint instance's id is a version-7 GUID, which starts with its creation time: {id} is not.");
      Endpoint = endpoint;
      Id = id;
   }

   ///<summary>A new instance of <paramref name="endpoint"/>, created now.</summary>
   internal static EndpointInstance Create(EndpointId endpoint) => new(endpoint, Guid.CreateVersion7());

   ///<summary>Whether <paramref name="id"/> can be an instance's <see cref="Id"/>: a version-7 GUID.</summary>
   internal static bool IsInstanceId(Guid id) => id.Version == TimestampGuidVersion;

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
         var unixTimeMilliseconds = 0L;
         foreach(var idByte in id[..TimestampByteCount]) unixTimeMilliseconds = (unixTimeMilliseconds << 8) | idByte;
         return DateTimeOffset.FromUnixTimeMilliseconds(unixTimeMilliseconds);
      }
   }

   ///<summary>Whether this instance was created after <paramref name="other"/>, an instance of the same endpoint: by the time<br/>
   /// at the start of each <see cref="Id"/>, and, within one millisecond, by the rest of the ids, so that every peer decides<br/>
   /// alike.</summary>
   ///<remarks>Clock skew can reverse the order of creation. All peers still compare the same ids,<br/>
   /// so a subscriber may drop additional best-effort tevents but never handles them out of order.<br/>
   /// When two best-effort instances discover each other, the older by this ordering stops and reports the other.<br/>
   /// See <c>src/Compze.Tessaging/dev_docs/when-two-instances-of-an-endpoint-discover-each-other.md</c>.</remarks>
   internal bool IsNewerThan(EndpointInstance other)
   {
      Argument.Assert(other.Endpoint == Endpoint, $"Only two instances of one endpoint are ordered: {this} and {other} are not.");
      Span<byte> instanceId = stackalloc byte[GuidLength];
      Span<byte> otherInstanceId = stackalloc byte[GuidLength];
      Id.TryWriteBytes(instanceId, bigEndian: true, out _);
      other.Id.TryWriteBytes(otherInstanceId, bigEndian: true, out _);
      return instanceId.SequenceCompareTo(otherInstanceId) > 0;
   }

   public bool Equals(EndpointInstance? other) => other is not null && other.Endpoint == Endpoint && other.Id == Id;
   public override bool Equals(object? obj) => obj is EndpointInstance other && Equals(other);
   public override int GetHashCode() => HashCode.Combine(Endpoint, Id);
   public static bool operator ==(EndpointInstance? left, EndpointInstance? right) => Equals(left, right);
   public static bool operator !=(EndpointInstance? left, EndpointInstance? right) => !Equals(left, right);

   public override string ToString() => $"instance {Id} of endpoint {Endpoint}";
}
