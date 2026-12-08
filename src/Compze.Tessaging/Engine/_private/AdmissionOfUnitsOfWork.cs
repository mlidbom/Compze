using Compze.Contracts;
using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.Tessaging.TessageTypes;
using Compze.Threading.ResourceAccess;
using Compze.Threading.Tasks;

namespace Compze.Tessaging.Engine._private;

///<summary>The engine's admission of units of work: a unit of work that publishes a tevent or sends a tommand through the engine is<br/>
/// admitted as it first does so, and stays admitted until it has committed or rolled back. The engine's stop closes the admission and<br/>
/// waits for the units of work it admitted (<see cref="CloseAsync"/>), so that what they commit reaches the observers before the stop<br/>
/// drains them, and, in an exactly-once endpoint, is written before the endpoint gives up its process lock. From the close on, a unit<br/>
/// of work that would begin publishing or sending is refused, inside itself, so it rolls back: nothing commits through an engine whose<br/>
/// stop has begun.</summary>
///<remarks>A unit of work admitted before the close goes on publishing and sending until it ends: the stop waits for it. A stop of a<br/>
/// plain container's engine that doesn't complete reopens the admission (<see cref="ReopenAfterAStopThatDidNotComplete"/>), since<br/>
/// the engine then goes on running. The admission stays closed while any other stop is under way, and for good once a stop has<br/>
/// completed.</remarks>
sealed class AdmissionOfUnitsOfWork
{
   internal static void RegisterWith(IComponentRegistrar registrar) =>
      registrar.Register(Singleton.For<AdmissionOfUnitsOfWork>().CreatedBy(() => new AdmissionOfUnitsOfWork()));

   readonly IAwaitableThreadShared<NonThreadSafeState> _state = IAwaitableThreadShared.New(new NonThreadSafeState());

   AdmissionOfUnitsOfWork() {}

   ///<summary>Admits <paramref name="unitOfWork"/>, which is about to publish or send <paramref name="tessage"/>. A unit of work admitted<br/>
   /// already stays admitted. Once a stop has closed the admission, a unit of work not admitted before it is refused: this throws an<br/>
   /// <see cref="InvalidOperationException"/> that names what stopped and the tessage.</summary>
   internal void Admit(IUnitOfWorkResolver unitOfWork, ITessage tessage)
   {
      var (outcome, whatStops) = _state.Update(it => it.Admit(unitOfWork.Id, tessage));
      State.Assert(outcome != AdmissionOutcome.Refused, () => RefusalBy(whatStops!, $"that would begin {(tessage is ITevent ? "publishing the tevent" : "sending the tommand")} {tessage.GetType().FullName}"));
      if(outcome == AdmissionOutcome.AdmittedNow) unitOfWork.OnCompleted(() => _state.Update(it => it.Release(unitOfWork.Id)));
   }

   ///<summary>Asserts that a unit of work about to begin, which will execute <paramref name="tommand"/>, would be admitted: for a door that<br/>
   /// runs each tommand as a unit of work of its own, which so refuses it at its start, before its handler runs.</summary>
   internal void AssertAdmitsANewUnitOfWorkExecuting(ITommand tommand)
   {
      var whatStops = _state.Read(it => it.WhatStops);
      State.Assert(whatStops == null, () => RefusalBy(whatStops!, $"that would execute {tommand.GetType().FullName}"));
   }

   ///<summary>Whether <paramref name="unitOfWork"/> is admitted: it has begun publishing or sending, and not yet committed or rolled back.</summary>
   internal bool HasAdmitted(UnitOfWorkId? unitOfWork) => unitOfWork != null && _state.Read(it => it.HasAdmitted(unitOfWork));

   ///<summary>Closes the admission for the stop of <paramref name="whatStops"/>, then waits, holding no thread, until every unit of work<br/>
   /// it admitted has committed or rolled back.</summary>
   ///<param name="whatStops">What the stop stops, as the messages of the refusals name it, such as an endpoint by its name and id.</param>
   ///<param name="reportTheUnitsOfWorkItWaitsFor">Told which units of work the wait waits for, unless there are none, each described by<br/>
   /// what it first published or sent.</param>
   ///<param name="cancellationToken">Ends the wait. The admission stays closed: a stop that doesn't complete reopens it with<br/>
   /// <see cref="ReopenAfterAStopThatDidNotComplete"/>.</param>
   ///<param name="theUnitOfWorkTheStopRunsIn">The unit of work the stop runs in, if any, which the wait doesn't wait for: it can end only<br/>
   /// after the stop has.</param>
   internal async Task CloseAsync(string whatStops, Action<IReadOnlyList<string>> reportTheUnitsOfWorkItWaitsFor, CancellationToken cancellationToken, UnitOfWorkId? theUnitOfWorkTheStopRunsIn = null)
   {
      var waitingFor = _state.Update(it =>
      {
         it.Close(whatStops);
         return it.TheUnitsOfWorkAdmittedBut(theUnitOfWorkTheStopRunsIn);
      });
      if(waitingFor.Count != 0) reportTheUnitsOfWorkItWaitsFor(waitingFor);
      await _state.AwaitAsync(it => it.NoneAdmittedBut(theUnitOfWorkTheStopRunsIn), cancellationToken).caf();
   }

   ///<summary>Undoes the close of one stop that ended before it completed, cancelled or failed: the admission opens again unless<br/>
   /// another stop is under way, or one has completed.</summary>
   internal void ReopenAfterAStopThatDidNotComplete() => _state.Update(it => it.Reopen());

   static string RefusalBy(string whatStops, string whatItRefuses) =>
      $"{whatStops} has stopped, or is stopping, so it refuses a unit of work {whatItRefuses}, and the unit of work rolls back. A unit of work that "
    + "publishes or sends once the stop has begun would commit after the stop has drained what observes and delivers what it commits, and, in an "
    + "exactly-once endpoint, after the endpoint has given up its database to its next process. Let the work that runs through it end before stopping it.";

   enum AdmissionOutcome
   {
      AdmittedNow,
      AdmittedBefore,
      Refused
   }

   class NonThreadSafeState
   {
      readonly Dictionary<UnitOfWorkId, ITessage> _firstTessageOfEachAdmitted = [];
      int _stopsUnderWay;

      ///<summary>What the latest stop that closed the admission stops, while the admission is closed; null while it is open.</summary>
      internal string? WhatStops { get; private set; }

      internal bool NoneAdmittedBut(UnitOfWorkId? unitOfWork) => _firstTessageOfEachAdmitted.Keys.All(it => it == unitOfWork);

      internal bool HasAdmitted(UnitOfWorkId unitOfWork) => _firstTessageOfEachAdmitted.ContainsKey(unitOfWork);

      internal (AdmissionOutcome Outcome, string? WhatStops) Admit(UnitOfWorkId unitOfWork, ITessage tessage)
      {
         if(_firstTessageOfEachAdmitted.ContainsKey(unitOfWork)) return (AdmissionOutcome.AdmittedBefore, WhatStops);
         if(WhatStops != null) return (AdmissionOutcome.Refused, WhatStops);
         _firstTessageOfEachAdmitted.Add(unitOfWork, tessage);
         return (AdmissionOutcome.AdmittedNow, null);
      }

      internal void Release(UnitOfWorkId unitOfWork) => State.Assert(_firstTessageOfEachAdmitted.Remove(unitOfWork));

      internal void Close(string whatStops)
      {
         _stopsUnderWay++;
         WhatStops = whatStops;
      }

      internal void Reopen()
      {
         State.Assert(_stopsUnderWay > 0);
         if(--_stopsUnderWay == 0) WhatStops = null;
      }

      ///<summary>The units of work admitted but <paramref name="unitOfWork"/>, each described by what it first published or sent.</summary>
      internal IReadOnlyList<string> TheUnitsOfWorkAdmittedBut(UnitOfWorkId? unitOfWork) =>
         [.._firstTessageOfEachAdmitted.Where(it => it.Key != unitOfWork).Select(it => $"one that {(it.Value is ITevent ? "published the tevent" : "sent the tommand")} {it.Value.GetType().FullName}")];
   }
}
