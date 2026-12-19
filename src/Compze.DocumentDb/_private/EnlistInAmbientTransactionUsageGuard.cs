using System.Transactions;
using Compze.Internals.SystemBX.UsageGuards;
using Compze.Internals.TransactionsBX;

namespace Compze.DocumentDb._private;

///<summary>Enlists the session in the ambient transaction on each use, so that its changes are flushed as the transaction prepares.</summary>
sealed class EnlistInAmbientTransactionUsageGuard(Action flushCallback) : IUsageGuard
{
   readonly VolatileLambdaTransactionParticipant _transactionParticipant = new(EnlistmentOptions.EnlistDuringPrepareRequired, onPrepare: flushCallback);

   public void EnsureAccessValid() => _transactionParticipant.EnsureEnlistedInAnyAmbientTransaction();
}
