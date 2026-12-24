using System.Globalization;
using Compze.DbPool;
using Compze.Internals.Sql.Common.Commands;
using Compze.Internals.Testing.Utilities.Awaiting;
using Compze.Must;
using Compze.Tessaging.Endpoints;
using Compze.Tests.Infrastructure.Clock;

namespace Compze.Tessaging.Specifications.ExactlyOnce;

///<summary>The deliveries that an endpoint's outbox stores, of the endpoint built first in its database, whose tables a testing host prefixes with <c>E1</c>.</summary>
static class StoredDeliveries
{
   static readonly TimeSpan CleanupInterval = TimeSpan.FromSeconds(1);

   extension(IReservedDatabase @this)
   {
      ///<summary>Each delivery stored for <paramref name="receiver"/>, in the order of their numbers, as its number and its state: <c>3 received</c>,<br/>
      /// <c>4 stranded</c>, <c>4 stranded and received</c> or <c>5 waiting</c>.</summary>
      internal IReadOnlyList<string> ReadDeliveriesTo(EndpointId receiver)
      {
         using var connection = @this.OpenConnection();
         using var command = connection.CreateCommand();
         command.SetCommandText($"SELECT DeliveryStreamSequenceNumber, IsReceived, IsStranded FROM E1_OutboxTessageDispatching WHERE EndpointId = '{receiver.Value}' ORDER BY DeliveryStreamSequenceNumber");
         using var reader = command.ExecuteReader();
         var deliveries = new List<string>();
         while(reader.Read()) deliveries.Add($"{Convert.ToString(reader.GetValue(0), CultureInfo.InvariantCulture)} {DescribeState(isReceived: IsSet(1), isStranded: IsSet(2))}");
         return deliveries;

         bool IsSet(int column) => Convert.ToBoolean(reader.GetValue(column), CultureInfo.InvariantCulture);
      }

      ///<summary>Awaits the outbox's cleanup, whose passes <paramref name="clock"/>, the endpoint's, brings on, leaving <paramref name="expected"/> of what is<br/>
      /// stored for <paramref name="receiver"/>.</summary>
      internal async Task AwaitCleanupLeavingAsync(EndpointId receiver, RunningFakeTimeProvider clock, params IReadOnlyList<string> expected)
      {
         try
         {
            await clock.AdvanceUntilCompletedAsync(@this.PollAwaitAsync(it => it.ReadDeliveriesTo(receiver).SequenceEqual(expected)), CleanupInterval);
         }
         catch(PollAwaitTimeoutException)
         {
            @this.ReadDeliveriesTo(receiver).Must().SequenceEqual(expected); //Fails with what is stored, which the wait doesn't say.
         }
      }
   }

   static string DescribeState(bool isReceived, bool isStranded) => (isReceived, isStranded) switch
   {
      (true, true) => "stranded and received",
      (false, true) => "stranded",
      (true, false) => "received",
      (false, false) => "waiting"
   };
}
