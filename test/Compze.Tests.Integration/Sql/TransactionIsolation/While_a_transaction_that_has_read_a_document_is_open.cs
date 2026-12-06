using Compze.DependencyInjection;
using Compze.Tests.Infrastructure.Matrix;
using Compze.Internals.SystemCE.TransactionsCE;
using Compze.Must;
using Compze.Tests.Common;
using Compze.Tests.Common.Sql.DocumentDb;
using Compze.Tests.Infrastructure.XUnit;
using Compze.Threading;
using Compze.Threading.Testing;
using Compze.xUnitMatrix;

#pragma warning disable IDE1006 //Reviewed OK: Test Naming Styles

namespace Compze.Tests.Integration.Sql.TransactionIsolation;

///<summary>Specifies the isolation level each sql layer runs Compze's transactions at, as a consumer sees it. Every transaction Compze<br/>
/// opens, through <see cref="TransactionScopeCe"/>, asks for read committed: a read in it never finds another transaction's<br/>
/// uncommitted change, and does find a change another transaction committed after its earlier reads, which repeatable read,<br/>
/// snapshot and serializable would not.</summary>
///<remarks>A provider can run the transaction at another level without anything else failing: MySqlConnector's XA transactions,<br/>
/// which Compze used until <c>CompzeMySqlConnectionSettings</c> turned them off, ran at the server's default, repeatable read.</remarks>
public class While_a_transaction_that_has_read_a_document_is_open : DocumentDbTestsBase
{
   ///<summary>How long the specifications wait for the other unit of work, or for the transaction, before they fail: far longer than either takes.</summary>
   static readonly TimeSpan OtherUnitOfWorkTimeout = 20.Seconds();

   readonly User _document = new();

   protected While_a_transaction_that_has_read_a_document_is_open() => UseInTransactionalScope((_, updater) => updater.Save(_document));

   ///<summary>Reads the document in a scope of its own, so that the database answers, not a session's cache of an earlier read: inside a<br/>
   /// transaction, the read joins it. Returns null when the document is not found.</summary>
   User? ReadTheDocument() => Container.ExecuteInIsolatedScope(scope => scope.DocumentDbReader().TryGet(_document.Id, out User? found) ? found : null);

   ///<summary>Starts deleting the document in a unit of work of its own, on a thread of its own, outside the transaction the specification<br/>
   /// has open. Runs <paramref name="beforeCommitting"/> once the deletion is made, before the unit of work commits.</summary>
   Task DeleteTheDocumentInAnotherUnitOfWork(TestingTaskRunner runner, Action? beforeCommitting = null) =>
      runner.RunAsync(() => TransactionScopeCe.SuppressAmbient(() => Container.ExecuteUnitOfWork(unitOfWork =>
      {
         unitOfWork.DocumentDbUpdater().Delete(_document);
         beforeCommitting?.Invoke();
      })));

   public class and_another_unit_of_work_has_deleted_the_document_but_not_committed_yet : While_a_transaction_that_has_read_a_document_is_open
   {
      User? _readWhileTheDeletionIsUncommitted;

      protected override async Task InitializeAsyncInternal()
      {
         await base.InitializeAsyncInternal();
         var deletedButNotCommittedGate = IThreadGate.NewClosed(new WaitTimeout(OtherUnitOfWorkTimeout));
         await using var otherUnitOfWork = new TestingTaskRunner(OtherUnitOfWorkTimeout);

         await TransactionScopeCe.ExecuteAsync(async () =>
         {
            ReadTheDocument();
            _ = DeleteTheDocumentInAnotherUnitOfWork(otherUnitOfWork, beforeCommitting: () => deletedButNotCommittedGate.AwaitPassThrough());
            await deletedButNotCommittedGate.AwaitQueueLengthEqualToAsync(1);
            _readWhileTheDeletionIsUncommitted = ReadTheDocument();
            deletedButNotCommittedGate.Open();
         });
      }

      [PCT] public void the_transaction_still_finds_the_document() => _readWhileTheDeletionIsUncommitted.Must().NotBeNull();
   }

   public class and_another_unit_of_work_has_deleted_the_document_and_committed : While_a_transaction_that_has_read_a_document_is_open
   {
      User? _readAfterTheDeletionCommitted;

      protected override async Task InitializeAsyncInternal()
      {
         await base.InitializeAsyncInternal();
         await using var otherUnitOfWork = new TestingTaskRunner(OtherUnitOfWorkTimeout);

         await TransactionScopeCe.ExecuteAsync(async () =>
         {
            ReadTheDocument();
            //Times out where the transaction's read holds a lock the deletion waits for, as repeatable read and serializable do on SQL Server.
            await DeleteTheDocumentInAnotherUnitOfWork(otherUnitOfWork).WaitAsync(OtherUnitOfWorkTimeout);
            _readAfterTheDeletionCommitted = ReadTheDocument();
         });
      }

      [PCT] public void the_transaction_no_longer_finds_the_document() => _readAfterTheDeletionCommitted.Must().BeNull();
   }
}
