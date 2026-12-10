namespace Compze.Sql.Common._internal.ProcessLocks;

///<summary>How a take that asks the lock's holder to let go of it, <see cref="IDatabaseProcessLocks.TryTakeAskingItsHolderAsync"/>, ended: with<br/>
/// the lock held (<see cref="Hold"/>), or refused, either once it had asked the holder for <see cref="TimeItAsked"/>, or without ever asking, as<br/>
/// another process asked for the lock all the time it waited.</summary>
sealed class AskingTake
{
   AskingTake(IDatabaseProcessLockHold? hold, TimeSpan? timeItAsked)
   {
      Hold = hold;
      TimeItAsked = timeItAsked;
   }

   ///<summary>The take took the lock, which <paramref name="hold"/> holds.</summary>
   internal static AskingTake Taken(IDatabaseProcessLockHold hold) => new(hold, timeItAsked: null);

   ///<summary>The take asked the lock's holder to let go of it for <paramref name="timeItAsked"/>, and the holder held it still.</summary>
   internal static AskingTake RefusedOnceAsked(TimeSpan timeItAsked) => new(hold: null, timeItAsked);

   ///<summary>The take never asked: another process asked for the lock all the time it waited, and a take asks only once another's ask has ended.</summary>
   internal static AskingTake RefusedWhileAnotherAsked { get; } = new(hold: null, timeItAsked: null);

   ///<summary>The hold of the lock: null when the take was refused.</summary>
   internal IDatabaseProcessLockHold? Hold { get; }

   ///<summary>How long the take asked the lock's holder to let go of it before it was refused: null when it took the lock, or never asked.</summary>
   internal TimeSpan? TimeItAsked { get; }
}
