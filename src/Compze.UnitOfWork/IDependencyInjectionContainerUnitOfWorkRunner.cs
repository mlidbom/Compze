using Compze.DependencyInjection.Abstractions;
using JetBrains.Annotations;

namespace Compze.UnitOfWork;

///<summary>Runs work as a unit of work, in a fresh scope of an <see cref="IDependencyInjectionContainer"/>.</summary>
// ReSharper disable once InconsistentNaming extension classes are named {TypeName}CE after the type they extend; here that type is the interface IDependencyInjectionContainer
public static class IDependencyInjectionContainerUnitOfWorkRunner
{
   //review-naming: named after IScopeFactoryUnitOfWorkRunner, whose runners it forwards to. By the {TypeName}CE convention it would be
   //   IDependencyInjectionContainerCE, which Compze.DependencyInjection already has.
   extension(IDependencyInjectionContainer @this)
   {
      ///<summary>Runs <paramref name="function"/> in a fresh scope of this container. Start it outside any transaction.<br/>
      /// See <see cref="IScopeFactoryUnitOfWorkRunner.ExecuteUnitOfWork{TResult}(IScopeFactory,Func{IUnitOfWorkResolver,TResult})"/>.</summary>
      public TResult ExecuteUnitOfWork<TResult>([InstantHandle] Func<IUnitOfWorkResolver, TResult> function) =>
         @this.ScopeFactory.ExecuteUnitOfWork(function);

      ///<summary>Runs <paramref name="action"/> in a fresh scope of this container. Start it outside any transaction.<br/>
      /// See <see cref="IScopeFactoryUnitOfWorkRunner.ExecuteUnitOfWork(IScopeFactory,Action{IUnitOfWorkResolver})"/>.</summary>
      public void ExecuteUnitOfWork([InstantHandle] Action<IUnitOfWorkResolver> action) =>
         @this.ScopeFactory.ExecuteUnitOfWork(action);
   }
}
