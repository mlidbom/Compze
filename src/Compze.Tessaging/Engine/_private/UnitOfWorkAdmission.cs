using Compze.Internals.Contracts;
using Compze.Tessaging.TessageTypes;
using Compze.Threading.ResourceAccess;
using Compze.Threading.Tasks;
using Compze.UnitOfWork;

namespace Compze.Tessaging.Engine._private;

///<summary>Admits a unit of work on its first publication or send until it commits or rolls back.<br/>
/// <see cref="CloseAsync"/> rejects new units of work and waits for admitted ones to finish. This lets observers<br/>
/// receive committed tevents before shutdown and ensures an exactly-once endpoint completes writes before<br/>
/// releasing its process lock.</summary>
sealed class UnitOfWorkAdmission
{
   readonly IAwaitableThreadShared<NonThreadSafeState> _state = IAwaitableThreadShared.New(new NonThreadSafeState());

   ///<summary>Created by its <see cref="LocalTessagingEngine"/>, which owns it.</summary>
   internal UnitOfWorkAdmission() {}

   ///<summary>Admits <paramref name="unitOfWork"/> for <paramref name="tessage"/>. Once admission closes, only<br/>
   /// previously admitted units of work may publish or send. Rejection throws <see cref="InvalidOperationException"/>.</summary>
   internal void Admit(IUnitOfWorkResolver unitOfWork, ITessage tessage)
   {
      var (outcome, stopTarget) = _state.Update(it => it.Admit(unitOfWork.Id, tessage));
      State.Assert(outcome != AdmissionOutcome.Rejected, () => GetRejectionMessage(stopTarget!, $"that would begin {(tessage is ITevent ? "publishing the tevent" : "sending the tommand")} {tessage.GetType().FullName}"));
      if(outcome == AdmissionOutcome.NewlyAdmitted) unitOfWork.OnCompleted(() => _state.Update(it => it.Release(unitOfWork.Id)));
   }

   ///<summary>Rejects <paramref name="tommand"/> before invoking its handler if admission is closed and the<br/>
   /// handler requires a new unit of work.</summary>
   internal void AssertTommandAdmissionOpen(ITommand tommand)
   {
      var stopTarget = _state.Read(it => it.StopTarget);
      State.Assert(stopTarget == null, () => GetRejectionMessage(stopTarget!, $"that would execute {tommand.GetType().FullName}"));
   }

   ///<summary>Whether <paramref name="unitOfWork"/> is admitted: it has begun publishing or sending, and not yet committed or rolled back.</summary>
   internal bool HasAdmitted(UnitOfWorkId? unitOfWork) => unitOfWork != null && _state.Read(it => it.HasAdmitted(unitOfWork));

   ///<summary>Closes admission and waits for admitted units of work to finish without blocking a thread.</summary>
   ///<param name="stopTarget">Identifies the endpoint or engine in rejection messages.</param>
   ///<param name="reportPendingUnitsOfWork">Reports pending units of work by their first publication or send.</param>
   ///<param name="stopCallerUnitOfWork">Excluded from the wait because it can finish only after the stop returns.</param>
   internal async Task CloseAsync(string stopTarget, Action<IReadOnlyList<string>> reportPendingUnitsOfWork, UnitOfWorkId? stopCallerUnitOfWork)
   {
      var pendingUnitsOfWork = _state.Update(it =>
      {
         it.Close(stopTarget);
         return it.DescribeOtherAdmittedUnitsOfWork(stopCallerUnitOfWork);
      });
      if(pendingUnitsOfWork.Count != 0) reportPendingUnitsOfWork(pendingUnitsOfWork);
      await _state.AwaitAsync(it => it.HasNoOtherAdmittedUnitsOfWork(stopCallerUnitOfWork)).caf();
   }

   static string GetRejectionMessage(string stopTarget, string operation) =>
      $"{stopTarget} has stopped, or is stopping, so it rejects a unit of work {operation}, and the unit of work rolls back. A unit of work that "
    + "publishes or sends once the stop has begun would commit after the stop has drained what observes and delivers what it commits, and, in an "
    + "exactly-once endpoint, after the endpoint has given up its database to its next process. Let the work that runs through it end before stopping it.";

   enum AdmissionOutcome
   {
      NewlyAdmitted,
      AlreadyAdmitted,
      Rejected
   }

   class NonThreadSafeState
   {
      readonly Dictionary<UnitOfWorkId, ITessage> _firstTessageByUnitOfWork = [];

      ///<summary>Identifies the endpoint or engine stopping. Null while admission is open.</summary>
      internal string? StopTarget { get; private set; }

      internal bool HasNoOtherAdmittedUnitsOfWork(UnitOfWorkId? unitOfWork) => _firstTessageByUnitOfWork.Keys.All(it => it == unitOfWork);

      internal bool HasAdmitted(UnitOfWorkId unitOfWork) => _firstTessageByUnitOfWork.ContainsKey(unitOfWork);

      internal (AdmissionOutcome Outcome, string? StopTarget) Admit(UnitOfWorkId unitOfWork, ITessage tessage)
      {
         if(_firstTessageByUnitOfWork.ContainsKey(unitOfWork)) return (AdmissionOutcome.AlreadyAdmitted, StopTarget);
         if(StopTarget != null) return (AdmissionOutcome.Rejected, StopTarget);
         _firstTessageByUnitOfWork.Add(unitOfWork, tessage);
         return (AdmissionOutcome.NewlyAdmitted, null);
      }

      internal void Release(UnitOfWorkId unitOfWork) => State.Assert(_firstTessageByUnitOfWork.Remove(unitOfWork));

      internal void Close(string stopTarget) => StopTarget = stopTarget;

      ///<summary>The units of work admitted but <paramref name="unitOfWork"/>, each described by what it first published or sent.</summary>
      internal IReadOnlyList<string> DescribeOtherAdmittedUnitsOfWork(UnitOfWorkId? unitOfWork) =>
         [.._firstTessageByUnitOfWork.Where(it => it.Key != unitOfWork).Select(it => $"one that {(it.Value is ITevent ? "published the tevent" : "sent the tommand")} {it.Value.GetType().FullName}")];
   }
}
