using System.Transactions;
using Compze.Internals.Contracts;
using Compze.Tessaging._private.Transport;

namespace Compze.Tessaging.TessageBus._private.Inbox;

partial class Inbox
{
   partial class HandlerExecutionEngine
   {
      partial class Coordinator
      {
         ///<summary>Tracks admission of a self-sent tessage through completion of the sender transaction. The sender reserves<br/>
         /// a queue position after writing the row while holding the lock that serializes self-sends. This preserves<br/>
         /// commit order. Commit releases the tessage for dispatch and rollback withdraws it. During shutdown a new<br/>
         /// admission waits for the next recovery scan instead of entering the ready queue.</summary>
         internal class SelfSendAdmission
         {
            //todo: A sender holds the admission row's lock through its commit, so units of work that send to the endpoint itself
            //   commit one at a time: the limit Outbox.Numbering lifted for the outbox. The same lift is outlined: a tommand takes its
            //   place in the handling order as its row is written, with no lock in the database, since the handling order already
            //   waits for each place's sender to commit or roll back. It would change the inbox's UnitOfWorkBatch, this class,
            //   each engine's SaveSelfSentTessage and the inbox schema's numbers for the endpoint's own rows.
            readonly Coordinator _coordinator;
            HandlerExecutionTask? _pendingExecution;
            bool _hasEnded;
            bool _senderCommitted;

            ///<summary>Description used when reporting pending sender transactions during shutdown.</summary>
            internal string TessageDescription { get; }

            internal SelfSendAdmission(Coordinator coordinator, string tessageDescription)
            {
               _coordinator = coordinator;
               TessageDescription = tessageDescription;
            }

            ///<summary>Reserves a position in the ready queue after writing the row and before transaction completion.</summary>
            internal void EnqueuePendingSenderCommit(TransportTessage.Incoming tessage)
            {
               //Resolve the partition outside the lock. Deserialization and the partitioner can run consumer code.
               var execution = _coordinator.CreateHandlerExecutionTask(tessage, sender: _coordinator._endpointId, HandlingFailureHistory.None);
               _coordinator._implementation.Update(implementation =>
               {
                  State.Assert(!_senderCommitted, $"The transaction that sent tessage {tessage.TessageId} to the endpoint itself committed before the send had ended: a send must be awaited before its unit of work ends.");
                  //Its sender's transaction ended without committing, as when it timed out, and its row rolled back with it.
                  if(_hasEnded) return;
                  if(!implementation.CanEnqueueSelfSends) return;
                  _pendingExecution = execution;
                  implementation.EnqueuePendingSenderCommit(_pendingExecution);
               });
            }

            ///<summary>Registers commit and withdrawal callbacks. If registration fails, withdraws the admission immediately<br/>
            /// and propagates the failure so that shutdown cannot wait indefinitely for this admission.</summary>
            internal void RegisterTransactionCompletion(Transaction senderTransaction)
            {
               try
               {
                  senderTransaction.TransactionCompleted += (_, ended) =>
                  {
                     if(ended.Transaction._assert().NotNull().TransactionInformation.Status == TransactionStatus.Committed) OnSenderCommitted();
                     else OnSenderNotCommitted();
                  };
               }
               catch
               {
                  OnSenderNotCommitted();
                  throw;
               }
            }

            void OnSenderCommitted() => _coordinator._implementation.Update(implementation =>
            {
               _hasEnded = true;
               _senderCommitted = true;
               implementation.OnSelfSendCommitted(this, _pendingExecution);
            });

            void OnSenderNotCommitted() => _coordinator._implementation.Update(implementation =>
            {
               _hasEnded = true;
               implementation.OnSelfSendWithdrawn(this, _pendingExecution);
            });
         }
      }
   }
}
