using System.Diagnostics;
using System.Transactions;
using Compze.Must;
using static Compze.Must.MustActions;

namespace Compze.Tests.Integration.CQRS.MemoryImageStateStore;

///<summary>Has MySQL commit a unit of work while MySqlConnector loses the acknowledgement, so that the unit of work's outcome is in doubt.</summary>
///<remarks>MySqlConnector ends its Commit activity after MySQL commits, just before its Commit method returns to Compze. Failing that return<br/>
/// makes the transaction manager deliver a real in-doubt notification. Only the commit of the unit of work run here is interrupted.</remarks>
static class LostCommitAcknowledgement
{
   ///<summary>Runs <paramref name="unitOfWork"/>, which commits on MySQL, losing the acknowledgement of its commit, and asserts that its outcome is<br/>
   /// in doubt.</summary>
   internal static void Simulate(Action unitOfWork)
   {
      using var writeActivity = new Activity("A unit of work whose commit acknowledgement is lost");
      writeActivity.Start();
      using var listener = new ActivityListener();
      listener.ShouldListenTo = source => source.Name == "MySqlConnector";
      listener.Sample = (ref options) => options.Name == "Commit" && options.Parent.SpanId == writeActivity.SpanId ? ActivitySamplingResult.AllData : ActivitySamplingResult.None;
      listener.ActivityStopped = activity =>
      {
         if(activity.OperationName == "Commit" && activity.ParentSpanId == writeActivity.SpanId) throw new IOException("The commit acknowledgement was lost.");
      };
      ActivitySource.AddActivityListener(listener);
      Invoking(unitOfWork).Must().Throw<TransactionInDoubtException>();
   }
}
