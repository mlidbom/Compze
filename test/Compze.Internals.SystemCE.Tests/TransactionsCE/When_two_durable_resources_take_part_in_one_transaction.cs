using System.Transactions;
using Compze.Internals.SystemCE.TransactionsCE;

using static Compze.Must.MustActions;

namespace Compze.Internals.SystemCE.Tests.TransactionsCE;

///<summary>Two durable resources that say, through <see cref="DurableResourcesOfTransactions.TakesPart"/>, that they take part in one<br/>
/// transaction: one after the other, as a unit of work's database connection and a store's files would.</summary>
public sealed class When_two_durable_resources_take_part_in_one_transaction : IDisposable
{
   readonly CommittableTransaction _transaction = new();
   readonly CommittableTransaction _anotherTransaction = new();

   static DurableResource ADatabaseConnection() => DurableResource.ThatCanShareItsTransaction("a database connection");

   static DurableResource FilesThatCantShareTheirTransaction() =>
      DurableResource.ThatCantShareItsTransaction("a store's files", other => $"The store's files can't share their transaction with {other.Description}.");

   void TakesPart(DurableResource resource) => DurableResourcesOfTransactions.TakesPart(_transaction, resource);

   [XF] public void two_that_can_share_it_both_take_part()
   {
      TakesPart(ADatabaseConnection());
      TakesPart(ADatabaseConnection());
   }

   [XF] public void one_that_cant_share_it_refuses_the_second_with_its_reason_naming_the_second() =>
      Invoking(() =>
      {
         TakesPart(FilesThatCantShareTheirTransaction());
         TakesPart(ADatabaseConnection());
      }).Must().Throw<InvalidOperationException>().Which.Message.Must().Contain("The store's files can't share their transaction with a database connection.");

   [XF] public void one_that_cant_share_it_is_refused_as_the_second_with_its_reason_naming_the_first() =>
      Invoking(() =>
      {
         TakesPart(ADatabaseConnection());
         TakesPart(FilesThatCantShareTheirTransaction());
      }).Must().Throw<InvalidOperationException>().Which.Message.Must().Contain("The store's files can't share their transaction with a database connection.");

   [XF] public void one_that_cant_share_it_takes_part_beside_one_in_another_transaction()
   {
      TakesPart(ADatabaseConnection());
      DurableResourcesOfTransactions.TakesPart(_anotherTransaction, FilesThatCantShareTheirTransaction());
   }

   public void Dispose()
   {
      _transaction.Dispose();
      _anotherTransaction.Dispose();
   }
}
