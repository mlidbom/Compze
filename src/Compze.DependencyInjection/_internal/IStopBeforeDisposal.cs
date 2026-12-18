namespace Compze.DependencyInjection._internal;

///<summary>A singleton whose stop needs its container still available. Asynchronous disposal runs the stop.<br/>
/// Synchronous disposal requires it to have finished and reports any failures left for disposal.</summary>
interface IStopBeforeDisposal
{
   Task StopForTheContainersDisposalAsync();
   void AssertStopped();
   void ReportFailuresLeftForDisposal();
}
