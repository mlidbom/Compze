using Compze.Contracts;
using Compze.Internals.SystemCE.ThreadingCE.TasksCE;

namespace Compze.Threading.Testing;

public partial interface IGatedCodeSection
{
   ///<summary>Opens both <see cref="EntranceGate"/> and <see cref="ExitGate"/>.</summary>
   IGatedCodeSection Open()
   {
      EntranceGate.Open();
      ExitGate.Open();
      return this;
   }

   ///<summary>Lets one thread pass through <see cref="EntranceGate"/> and blocks it at <see cref="ExitGate"/>. The section must be empty when called.</summary>
   IGatedCodeSection LetOneThreadEnterAndReachExit(CancellationToken cancellationToken = default)
   {
      AssertSectionIsEmpty(cancellationToken);
      EntranceGate.AwaitLetOneThreadPassThrough(cancellationToken);
      ExitGate.AwaitQueueLengthEqualTo(1, cancellationToken);
      return this;
   }

   ///<summary>Lets one thread pass completely through both <see cref="EntranceGate"/> and <see cref="ExitGate"/>. The section must be empty when called.</summary>
   IGatedCodeSection LetOneThreadPass(CancellationToken cancellationToken = default)
   {
      LetOneThreadEnterAndReachExit(cancellationToken);
      ExitGate.AwaitLetOneThreadPassThrough(cancellationToken);
      return this;
   }

   ///<summary>The async counterpart of <see cref="LetOneThreadEnterAndReachExit"/>: lets one thread pass through <see cref="EntranceGate"/> and awaits, holding no thread,<br/>
   /// its arrival at <see cref="ExitGate"/>, where it is held. The section must be empty when called.</summary>
   async Task LetOneThreadEnterAndReachExitAsync(CancellationToken cancellationToken = default)
   {
      AssertSectionIsEmpty(cancellationToken);
      await EntranceGate.AwaitLetOneThreadPassThroughAsync(cancellationToken).caf();
      await ExitGate.AwaitQueueLengthEqualToAsync(1, cancellationToken).caf();
   }

   ///<summary>The async counterpart of <see cref="LetOneThreadPass"/>: lets one thread pass completely through both <see cref="EntranceGate"/> and <see cref="ExitGate"/>,<br/>
   /// holding no thread while it waits for that. The section must be empty when called.</summary>
   async Task LetOneThreadPassAsync(CancellationToken cancellationToken = default)
   {
      await LetOneThreadEnterAndReachExitAsync(cancellationToken).caf();
      await ExitGate.AwaitLetOneThreadPassThroughAsync(cancellationToken).caf();
   }

   private void AssertSectionIsEmpty(CancellationToken cancellationToken) => ExecuteWithExclusiveLock(it =>
   {
      var visitorsThatLeft = it.ExitGate.Requested - it.ExitGate.Queued;
      State.Assert(it.EntranceGate.Passed == visitorsThatLeft, () => $"{nameof(IGatedCodeSection)} must be empty when calling this method");
   }, cancellationToken);

   ///<summary>Executes <paramref name="action"/> while holding the shared lock that guards both gates.</summary>
   void ExecuteWithExclusiveLock(Action<IGatedCodeSection> action, CancellationToken cancellationToken = default) => ExecuteWithExclusiveLock(action.ToFunc(), cancellationToken);

   ///<summary>Passes through <see cref="EntranceGate"/>, executes <paramref name="action"/>, then passes through <see cref="ExitGate"/>.</summary>
   Unit Execute(Action action, CancellationToken cancellationToken = default) => Execute(action.ToFunc(), cancellationToken);

   ///<summary>The async counterpart of <see cref="Execute(Action, CancellationToken)"/>, for async code under test: passes through <see cref="EntranceGate"/>, awaits <paramref name="asyncAction"/>,<br/>
   /// then passes through <see cref="ExitGate"/>, holding no thread while either gate keeps it waiting.</summary>
   Task ExecuteAsync(Func<Task> asyncAction, CancellationToken cancellationToken = default) => ExecuteAsync(async () =>
   {
      await asyncAction().caf();
      return unit;
   }, cancellationToken);
}
