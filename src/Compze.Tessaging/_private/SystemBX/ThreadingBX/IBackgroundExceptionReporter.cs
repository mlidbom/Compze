namespace Compze.Tessaging._private.SystemBX.ThreadingBX;

///<summary>Where the failure of an application's code that runs in the background is reported: an observer's, or a<br/>
/// best-effort tevent handler's. Such a failure has a policy of its own, the next tevent goes on, so it is logged and retained,<br/>
/// and the endpoint throws it when it is disposed.</summary>
///<remarks>A failure of Compze's own machinery is not one of these: it is a fatal failure, and stops the endpoint (see<br/>
/// <see cref="FatalFailures"/>).</remarks>
interface IBackgroundExceptionReporter
{
   void ReportException(Exception exception);

   ///<summary>Every exception reported so far, in the order they were reported.</summary>
   IReadOnlyList<Exception> ReportedExceptions { get; }
}
