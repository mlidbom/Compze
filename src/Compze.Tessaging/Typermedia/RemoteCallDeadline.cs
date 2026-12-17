namespace Compze.Tessaging.Typermedia;

///<summary>The instant by which a remote call must finish: in UTC, by the clock of the endpoint that holds the deadline,<br/>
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
   ///<summary>When the budget runs out, at millisecond precision.</summary>
   public DateTimeOffset Instant { get; }

   ///<summary>Sets the deadline at an instant on the caller's clock.</summary>
   public RemoteCallDeadline(DateTimeOffset instant) => Instant = DateTimeOffset.FromUnixTimeMilliseconds(instant.ToUnixTimeMilliseconds());

   ///<summary>Starts the budget now on <see cref="TimeProvider.System"/>.</summary>
   public RemoteCallDeadline(TimeSpan duration) : this(duration, TimeProvider.System) {}

   ///<summary>Starts the budget now on <paramref name="clock"/>. Pass the same <see cref="TimeProvider"/> that the caller's<br/>
   /// container uses. The deadline holds the resulting instant, so time spent before the first call counts too.</summary>
   public RemoteCallDeadline(TimeSpan duration, TimeProvider clock) : this((clock ?? throw new ArgumentNullException(nameof(clock))).GetUtcNow() + duration) {}

   ///<summary>Starts a budget of <paramref name="seconds"/> seconds on <see cref="TimeProvider.System"/>.</summary>
   public static RemoteCallDeadline Seconds(double seconds) => Seconds(seconds, TimeProvider.System);

   ///<summary>Starts a budget of <paramref name="seconds"/> seconds on the caller's <paramref name="clock"/>.</summary>
   public static RemoteCallDeadline Seconds(double seconds, TimeProvider clock) => new(TimeSpan.FromSeconds(seconds), clock);

   ///<summary>Starts a budget of <paramref name="minutes"/> minutes on <see cref="TimeProvider.System"/>.</summary>
   public static RemoteCallDeadline Minutes(double minutes) => Minutes(minutes, TimeProvider.System);

   ///<summary>Starts a budget of <paramref name="minutes"/> minutes on the caller's <paramref name="clock"/>.</summary>
   public static RemoteCallDeadline Minutes(double minutes, TimeProvider clock) => new(TimeSpan.FromMinutes(minutes), clock);

   public bool Equals(RemoteCallDeadline other) => Instant == other.Instant;
   public override bool Equals(object? obj) => obj is RemoteCallDeadline other && Equals(other);
   public override int GetHashCode() => Instant.GetHashCode();
   public static bool operator ==(RemoteCallDeadline left, RemoteCallDeadline right) => left.Equals(right);
   public static bool operator !=(RemoteCallDeadline left, RemoteCallDeadline right) => !left.Equals(right);
}
