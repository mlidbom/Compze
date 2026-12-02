namespace Compze.Tessaging.Typermedia;

///<summary>The UTC instant by which a remote call must finish, at the transport's millisecond precision.<br/>
/// A duration fixes that instant when the deadline is created. Forwarding it preserves the original budget.</summary>
public readonly struct RemoteCallDeadline : IEquatable<RemoteCallDeadline>
{
   //review-naming: RemoteCallDeadline is the fixed instant passed after the caller's cancellation token.
   public DateTimeOffset Instant { get; }
   public RemoteCallDeadline(DateTimeOffset instant) => Instant = DateTimeOffset.FromUnixTimeMilliseconds(instant.ToUnixTimeMilliseconds());
   public RemoteCallDeadline(TimeSpan duration) : this(DateTimeOffset.UtcNow + duration) {}
   public static RemoteCallDeadline Seconds(double seconds) => new(TimeSpan.FromSeconds(seconds));
   public static RemoteCallDeadline Minutes(double minutes) => new(TimeSpan.FromMinutes(minutes));
   internal static RemoteCallDeadline Default => Minutes(5);

   internal void ThrowIfCannotStart(CancellationToken caller)
   {
      if(caller.IsCancellationRequested) throw new RemoteCallCanceledException(false, caller);
      if(Instant <= DateTimeOffset.UtcNow)
         throw new TessageNotExecutedException("The deadline expired before the next navigation step.", new TimeoutException());
   }

   public bool Equals(RemoteCallDeadline other) => Instant == other.Instant;
   public override bool Equals(object? obj) => obj is RemoteCallDeadline other && Equals(other);
   public override int GetHashCode() => Instant.GetHashCode();
   public static bool operator ==(RemoteCallDeadline left, RemoteCallDeadline right) => left.Equals(right);
   public static bool operator !=(RemoteCallDeadline left, RemoteCallDeadline right) => !left.Equals(right);
}
