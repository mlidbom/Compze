using System.Diagnostics.Tracing;

namespace Compze.Tests.Integration.Tessaging.Given_a_backend_endpoint_with_a_tommand_tevent_and_tuery_handler;

///<summary>Cancels a publication at the start of its SqlClient reader, just before the driver clears its pending cancellation.</summary>
sealed class CancelBeforeSqlClientClearsPendingCancellation(Action cancel) : EventListener
{
   static readonly AsyncLocal<CancelBeforeSqlClientClearsPendingCancellation?> Publication = new();

   readonly Action _cancel = cancel;

   internal Task Start(Func<Task> publish)
   {
      Publication.Value = this;
      try
      {
         return publish();
      }
      finally
      {
         Publication.Value = null;
      }
   }

   protected override void OnEventSourceCreated(EventSource source)
   {
      const EventKeywords asyncCausalityOperation = (EventKeywords)8;
      if(source.Name == "System.Threading.Tasks.TplEventSource") EnableEvents(source, EventLevel.Informational, asyncCausalityOperation);
   }

   protected override void OnEventWritten(EventWrittenEventArgs eventData)
   {
      //hack: SqlClient 6.1.3 starts this FromAsync after registering the token, just before clearing its pending cancellation.
      //   Its own BeginExecute event comes after the clear. See dev_docs/hacks-and-fragile-ways.md.
      if(Publication.Value == this && eventData.EventName == "TraceOperationBegin"
         && eventData.Payload?[1] is string operation && operation.StartsWith("TaskFactory.FromAsync: <InternalExecuteReaderAsync>", StringComparison.Ordinal))
         _cancel();
   }
}
