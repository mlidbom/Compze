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
      ///<summary>Runs <paramref name="function"/> as its own unit of work, in a scope of this container: see
      /// <see cref="IScopeFactoryUnitOfWorkRunner"/>'s <c>ExecuteUnitOfWork</c>.</summary>
      public TResult ExecuteUnitOfWork<TResult>([InstantHandle] Func<IUnitOfWorkResolver, TResult> function) =>
         @this.ScopeFactory.ExecuteUnitOfWork(function);

      ///<summary>Runs <paramref name="action"/> as its own unit of work, in a scope of this container: see
      /// <see cref="IScopeFactoryUnitOfWorkRunner"/>'s <c>ExecuteUnitOfWork</c>.</summary>
      public void ExecuteUnitOfWork([InstantHandle] Action<IUnitOfWorkResolver> action) =>
         @this.ScopeFactory.ExecuteUnitOfWork(action);
   }
}
