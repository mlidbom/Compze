using System.Transactions;
using Compze.DependencyInjection._internal;
using Compze.DependencyInjection.Abstractions;

namespace Compze.DependencyInjection._private;

///<summary>Pairs a runner's resolver with the ambient transaction. Only the run that began that transaction registers it<br/>
/// with <see cref="AmbientUnitOfWork"/>. The registration ends after commit or rollback, before scope disposal.</summary>
sealed class RunOfAUnitOfWork : IDisposable
{
   readonly IScopeResolver _resolver;
   readonly bool _beginsTheTransaction;
   IDisposable? _registrationAsTheUnitOfWorkThatBeganIt;

   ///<summary>Begun outside the run's transaction scope, the run begins the transaction when there is no<br/>
   /// ambient one to join.</summary>
   internal RunOfAUnitOfWork(IScopeResolver resolver)
   {
      _resolver = resolver;
      _beginsTheTransaction = Transaction.Current == null;
   }

   ///<summary>The run's unit of work, inside its transaction scope: its scope paired with the ambient transaction.</summary>
   internal IUnitOfWorkResolver UnitOfWorkInItsTransaction()
   {
      var unitOfWork = UnitOfWorkResolver.From(_resolver);
      if(_beginsTheTransaction) _registrationAsTheUnitOfWorkThatBeganIt = AmbientUnitOfWork.Began(unitOfWork);
      return unitOfWork;
   }

   public void Dispose() => _registrationAsTheUnitOfWorkThatBeganIt?.Dispose();
}
