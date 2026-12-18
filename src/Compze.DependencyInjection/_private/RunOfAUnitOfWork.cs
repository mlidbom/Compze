using System.Transactions;
using Compze.DependencyInjection._internal;
using Compze.DependencyInjection.Abstractions;

namespace Compze.DependencyInjection._private;

///<summary>One run of a unit of work by <see cref="IScopeFactoryUnitOfWorkRunner"/>: the <see cref="IScope"/> it runs in, and, when it<br/>
/// begins the ambient transaction instead of joining one, its registration as the unit of work that began it, which<br/>
/// <see cref="AmbientUnitOfWork"/> keeps. Both end with the run, after its transaction has committed or rolled back.</summary>
sealed class RunOfAUnitOfWork : IDisposable, IAsyncDisposable
{
   readonly IScope _scope;
   readonly bool _beginsTheTransaction;
   IDisposable? _registrationAsTheUnitOfWorkThatBeganIt;

   ///<summary>Begins the run's scope. Begun outside the run's transaction scope, the run begins the transaction when there is no<br/>
   /// ambient one to join.</summary>
   internal RunOfAUnitOfWork(IScopeFactory scopes)
   {
      _scope = scopes.BeginScope();
      _beginsTheTransaction = Transaction.Current == null;
   }

   ///<summary>The run's unit of work, inside its transaction scope: its scope paired with the ambient transaction.</summary>
   internal IUnitOfWorkResolver UnitOfWorkInItsTransaction()
   {
      var unitOfWork = UnitOfWorkResolver.From(_scope.Resolver);
      if(_beginsTheTransaction) _registrationAsTheUnitOfWorkThatBeganIt = AmbientUnitOfWork.Began(unitOfWork);
      return unitOfWork;
   }

   public void Dispose()
   {
      _registrationAsTheUnitOfWorkThatBeganIt?.Dispose();
      _scope.Dispose();
   }

   public ValueTask DisposeAsync()
   {
      _registrationAsTheUnitOfWorkThatBeganIt?.Dispose();
      return _scope.DisposeAsync();
   }
}
