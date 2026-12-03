namespace Compze.Tessaging.Typermedia;

///<summary>The instant by which a remote call must finish: in UTC, by the clock of the machine that holds the deadline,<br/>
/// at the transport's millisecond precision.<br/>
/// A duration fixes that instant when the deadline is created. Forwarding it preserves the original budget.</summary>
///<remarks>A call carries the time that remains until its deadline, never the instant. The receiver counts that time<br/>
/// from when the call arrives, by its own clock, so the clocks of the two machines need not agree: the deadline a<br/>
/// handler sees is an instant on the receiver's clock.<br/>
/// The receiver does not count the time the call spent on its way, so its instant is that much later than the<br/>
/// caller's. The caller enforces its own.</remarks>
public readonly struct RemoteCallDeadline : IEquatable<RemoteCallDeadline>
{
   //review-naming: RemoteCallDeadline is the fixed instant passed after the caller's cancellation token.
   public DateTimeOffset Instant { get; }
   public RemoteCallDeadline(DateTimeOffset instant) => Instant = DateTimeOffset.FromUnixTimeMilliseconds(instant.ToUnixTimeMilliseconds());
   public RemoteCallDeadline(TimeSpan duration) : this(DateTimeOffset.UtcNow + duration) {}
   public static RemoteCallDeadline Seconds(double seconds) => new(TimeSpan.FromSeconds(seconds));
   public static RemoteCallDeadline Minutes(double minutes) => new(TimeSpan.FromMinutes(minutes));
   internal static RemoteCallDeadline Default => Minutes(5);

   ///<summary>How many milliseconds remain until <see cref="Instant"/>, rounded up, and zero once it has passed: what a<br/>
   /// transport sends of the deadline, read at the moment it sends the call.</summary>
   internal long MillisecondsRemaining
   {
      get
      {
         var remaining = Instant - DateTimeOffset.UtcNow;
         return remaining <= TimeSpan.Zero ? 0 : (long)Math.Ceiling(remaining.TotalMilliseconds);
      }
   }

   ///<summary>The deadline of a call that arrives now, whose caller sent it when <paramref name="millisecondsRemaining"/><br/>
   /// remained of its budget: that long from now, by this machine's clock.</summary>
   internal static RemoteCallDeadline OfACallArrivingWith(long millisecondsRemaining)
   {
      if(millisecondsRemaining < 0) throw new InvalidDataException("A call's remaining time is negative.");
      var now = DateTimeOffset.UtcNow;
      return new RemoteCallDeadline(millisecondsRemaining < (DateTimeOffset.MaxValue - now).TotalMilliseconds
                                       ? now.AddMilliseconds(millisecondsRemaining)
                                       : DateTimeOffset.MaxValue);
   }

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
