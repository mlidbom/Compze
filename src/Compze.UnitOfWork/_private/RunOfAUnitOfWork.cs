using System.Transactions;
using Compze.Contracts;
using Compze.DependencyInjection.Abstractions;
using Compze.UnitOfWork._internal;
using static Compze.Contracts.Contract;

namespace Compze.UnitOfWork._private;

///<summary>Registers the unit of work for the lifetime of its transaction, through commit or rollback and the completion<br/>
/// callbacks, before the runner disposes the scope.</summary>
sealed class RunOfAUnitOfWork : IDisposable
{
   readonly IScopeResolver _resolver;
   IDisposable? _registration;

   internal RunOfAUnitOfWork(IScopeResolver resolver)
   {
      State.Assert(Transaction.Current == null,
                   () => "A unit of work must own its transaction. Start it outside any transaction. " +
                         "To share an existing unit of work, pass its resolver to the code that needs it.");
      _resolver = resolver;
   }

   ///<summary>The run's unit of work, inside its transaction scope: its scope paired with the ambient transaction.</summary>
   internal IUnitOfWorkResolver UnitOfWorkInItsTransaction()
   {
      var unitOfWork = UnitOfWorkResolver.From(_resolver);
      _registration = AmbientUnitOfWork.Began(unitOfWork);
      return unitOfWork;
   }

   public void Dispose() => _registration?.Dispose();
}
