using System.Transactions;
using Compze.Internals.Contracts;
using static Compze.Internals.Contracts.Contract;

namespace Compze.Teventive.MemoryImageStateStore._private.Files;

///<summary>A memory image state store's files taking part in a unit of work's transaction as its one durable participant: the write commits in a<br/>
/// single phase, as the transaction's decision, before the unit of work and any volatile participant commit. This prevents a transaction<br/>
/// from writing both files and a database when the two writes can't commit atomically.</summary>
///<remarks>A transaction has at most one durable participant unless it becomes distributed, which .NET rejects by default, so a<br/>
/// database connection of Compze's, also durable, is rejected by .NET itself. When the files take part second, they replace .NET's<br/>
/// error with one that names them, and the declaration that allows commits that aren't atomic with a database's.<br/>
/// The files never commit as part of a distributed transaction: they reject a transaction that is distributed when they join it, and<br/>
/// vote to roll back if the transaction requests preparation for a two-phase commit. There is no recovery: the journal finishes or discards an<br/>
/// interrupted commit at the next start, and nothing is reenlisted.</remarks>
sealed class DurableFileParticipant : ISinglePhaseNotification
{
   ///<summary>Identifies the memory image state store's files as a resource manager to the transaction. Only a recovery would use it, and there is none.</summary>
   static readonly Guid ResourceManagerIdentifier = new("4a1c2a3e-5e5b-4d0f-9a0e-9c4b3b8e6f21");

   readonly PreparedFileWrite _write;

   DurableFileParticipant(PreparedFileWrite write) => _write = write;

   ///<summary>Has <paramref name="write"/>, the files of the memory image state store in <paramref name="storeFolder"/>, take part in<br/>
   /// <paramref name="transaction"/> as its one durable participant, committing as its decision. Rejected if the transaction is<br/>
   /// distributed, or if another durable resource, such as a database connection, takes part in it.</summary>
   internal static void Enlist(Transaction transaction, PreparedFileWrite write, string storeFolder)
   {
      State.Assert(transaction.TransactionInformation.DistributedIdentifier == Guid.Empty,
                   $"A memory image state store with its storage in files, in {storeFolder}, can't take part in a distributed transaction: it commits only as a transaction's one durable participant, in a single phase, and has no recovery.");
      try
      {
         transaction.EnlistDurable(ResourceManagerIdentifier, new DurableFileParticipant(write), EnlistmentOptions.None);
      }
      catch(NotSupportedException rejection) //.NET rejects promotion to a distributed transaction, which a second durable participant requires.
      {
         throw new InvalidOperationException(GetEnlistmentError(storeFolder), rejection);
      }
      write.MarkEnlistedForSinglePhaseCommit();
   }

   static string GetEnlistmentError(string storeFolder) =>
      $"This transaction holds another durable resource, such as a database connection, so a memory image state store with its storage in files, in {storeFolder}, can't take part in it. A crash between their commits would lose the files' change, "
    + "or, in an endpoint with exactly-once delivery, deliver a tevent about a change that was lost, or count a tessage as handled while its change was lost. "
    + "Compze can't make them commit as one. Put them in separate units of work, or, if that loss is acceptable, declare it on the store's files: "
    + $"files => files.{nameof(TaggregateFilesBuilder.AllowNonAtomicCommitsWithDatabase)}().";

   ///<summary>The transaction's decision, made by the files as its one durable participant: the write commits, or, if it fails before its<br/>
   /// journal is written, the transaction rolls back with the failure.</summary>
   public void SinglePhaseCommit(SinglePhaseEnlistment singlePhaseEnlistment)
   {
      try
      {
         _write.CommitSinglePhase();
      }
#pragma warning disable CA1031 //A failure of the transaction's decision is surfaced by aborting the transaction with it: the consumer gets it as the rollback's cause.
      catch(Exception exception)
#pragma warning restore CA1031
      {
         singlePhaseEnlistment.Aborted(exception);
         return;
      }
      singlePhaseEnlistment.Committed();
   }

   ///<summary>The transaction requests preparation for a two-phase commit. The files vote to<br/>
   /// roll it back, having no recovery to make a two-phase commit safe.</summary>
   public void Prepare(PreparingEnlistment preparingEnlistment)
   {
      _write.Discard();
      preparingEnlistment.ForceRollback(new InvalidOperationException("A memory image state store with its storage in files commits only as a transaction's one durable participant, in a single phase. It can't take part in a distributed transaction, having no recovery."));
   }

   ///<summary>Only a two-phase commit commits here, and the files vote to roll back every one in <see cref="Prepare"/>.</summary>
   public void Commit(Enlistment enlistment) => enlistment.Done();

   public void Rollback(Enlistment enlistment)
   {
      _write.Discard();
      enlistment.Done();
   }

   public void InDoubt(Enlistment enlistment) => enlistment.Done();
}
