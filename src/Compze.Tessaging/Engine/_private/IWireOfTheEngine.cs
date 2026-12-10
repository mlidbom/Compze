using Compze.Tessaging.Engine.HandlerRegistration._private;

namespace Compze.Tessaging.Engine._private;

///<summary>What an endpoint adds to its engine, as the engine's stop sees it: an identity and a wire, which the engine's one stop takes<br/>
/// down around the engine's own phases. An endpoint gives its engine its wire as it is created<br/>
/// (<see cref="LocalTessagingEngine.AttachTheWire"/>); a plain container's engine has none.</summary>
interface IWireOfTheEngine
{
   ///<summary>What the engine's stop stops, as its log lines, its failures and the refusals of what comes after it name it, such as<br/>
   /// "Endpoint 'Accounts' (id)".</summary>
   string WhatItsStopStops { get; }

   ///<summary>What a stop on a fatal failure did of the wire, for the failure <see cref="LocalTessagingEngine.Stopped"/> faults with.</summary>
   string WhatItsFatalStopDid { get; }

   ///<summary>What the wire does the moment the stop is requested, before the stop's work begins, such as refusing remote calls.</summary>
   void OnStopRequested();

   ///<summary>Runs the stop's phases, each through <paramref name="stop"/>'s <see cref="LocalTessagingEngine.Stopping.PhaseAsync"/>: the<br/>
   /// wire's take-down, then the engine's own phases, which <paramref name="runTheEnginesOwnPhasesAsync"/> runs, told how to report the<br/>
   /// units of work the engine's stop waits for, then the wire's finish.</summary>
   Task RunTheStopsPhasesAsync(LocalTessagingEngine.Stopping stop, Func<Action<IReadOnlyList<string>>, Task> runTheEnginesOwnPhasesAsync);

   ///<summary>Hands the wire's endpoint over to the process that asked for it, once the phases of the stop a hand-over started have ended:<br/>
   /// disposes the endpoint's container, then releases its process lock, telling <paramref name="reportStopPhase"/> of each step. Does<br/>
   /// nothing when those phases kept the lock, as when the writers they join didn't join. The stop runs it outside its phases' grace, within<br/>
   /// a budget of its own (<see cref="LocalTessagingEngine.Stopping.HandOverBudget"/>), or the final join once the stop is forced.</summary>
   Task HandOverAsync(Action<string> reportStopPhase);

   ///<summary>What the wire does once the stop's work has outlived the final join after the stop was forced, such as refusing what<br/>
   /// the stop's work could otherwise still call through it.</summary>
   void OnTheFinalJoinExpired();

   ///<summary>What the wire still holds while the stop's work runs, given the <paramref name="fatalFailures"/> reported, for the failure<br/>
   /// that reports a fatal failure meanwhile: such as whether an exactly-once endpoint still holds its process lock.</summary>
   string DescribeWhatItStillHolds(IReadOnlyList<Exception> fatalFailures);

   ///<summary>Asserts that <paramref name="observer"/>, a dynamic observer about to be created, would observe the tevents it subscribes<br/>
   /// to that other endpoints publish, not only those published in its own process.</summary>
   void AssertADynamicObserverMissesNothingItsPeersPublish(TeventObserverRegistration observer);
}
