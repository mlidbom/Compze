using System.Transactions;
using Compze.Internals.SystemBX.UsageGuards;

namespace Compze.Internals.SystemBX.TransactionsBX;

public class EnlistInAmbientTransactionUsageGuard(Action flushCallback) : IUsageGuard
{
   readonly VolatileLambdaTransactionParticipant _transactionParticipant = new(EnlistmentOptions.EnlistDuringPrepareRequired, onPrepare: flushCallback);

   public void EnsureAccessValid() => _transactionParticipant.EnsureEnlistedInAnyAmbientTransaction();
}
