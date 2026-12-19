using System.Transactions;
using Compze.Contracts;

namespace Compze.Internals.TransactionsBX;

public static class TransactionBX
{
   extension(Transaction @this)
   {
      public void OnCommittedSuccessfully(Action action)
      {
         @this.TransactionCompleted += (_, args) =>
         {
            Argument.NotNull(args.Transaction);
            if(args.Transaction.TransactionInformation.Status == TransactionStatus.Committed)
            {
               action();
            }
         };
      }

      public void OnCompleted(Action action) => @this.TransactionCompleted += (_, _) => action();
   }
}
