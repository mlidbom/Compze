using Compze.DependencyInjection._private;
using Compze.DependencyInjection.Abstractions;
using Compze.Threading.Tasks;
using JetBrains.Annotations;

namespace Compze.DependencyInjection;

// ReSharper disable once InconsistentNaming extension classes are named {TypeName}CE after the type they extend; here that type is the interface IScopeFactory
public static class IScopeFactoryCE
{
   extension(IScopeFactory @this)
   {
      ///<summary>Runs <paramref name="function"/> in a fresh <see cref="IScope"/> with no transaction of its own — the async<br/>
      /// form of <see cref="ExecuteInIsolatedScope{TResult}"/>: an ambient transaction, when the caller has one, flows across<br/>
      /// the function's awaits and is left as it is.</summary>
      public async Task<TResult> ExecuteInIsolatedScopeAsync<TResult>([InstantHandle]Func<IScopeResolver, Task<TResult>> function)
      {
         var scope = @this.BeginScope();
         await using var _ = scope.caf();
         return await function(scope.Resolver).caf();
      }

      ///<summary>Runs <paramref name="action"/> in a fresh <see cref="IScope"/> with no transaction of its own — see <see cref="ExecuteInIsolatedScopeAsync{TResult}"/>.</summary>
      public async Task ExecuteInIsolatedScopeAsync([InstantHandle]Func<IScopeResolver, Task> action)
      {
         var scope = @this.BeginScope();
         await using var _ = scope.caf();
         await action(scope.Resolver).caf();
      }

      ///<summary>Runs <paramref name="function"/> in a fresh <see cref="IScope"/> with no transaction of its own — the context<br/>
      /// for work that changes nothing, such as executing a tuery. An ambient transaction, when the caller has one, is left as<br/>
      /// it is, so reads join its consistency.</summary>
      ///<remarks>Use <see cref="ExecuteInIsolatedScopeAsync{TResult}"/> if the scope can own an async-only component. Otherwise<br/>
      /// the runner throws after the work returns. A failure of the work takes precedence. Work that must be refused earlier,<br/>
      /// such as before it commits a transaction of its own, requires that of its scope itself, with<br/>
      /// <see cref="IScopeResolverCE.RequireSynchronousDisposeMethodOfAllResolvedComponents"/>.</remarks>
      public TResult ExecuteInIsolatedScope<TResult>([InstantHandle]Func<IScopeResolver, TResult> function)
      {
         var scope = @this.BeginScope();
         try
         {
            var result = function(scope.Resolver);
            scope.Resolver.RequireSynchronousDisposeMethodOfAllResolvedComponents();
            return result;
         }
         finally { EndSynchronousRun(scope); }
      }

      ///<summary>Runs <paramref name="action"/> in a fresh <see cref="IScope"/> with no transaction of its own — see <see cref="ExecuteInIsolatedScope{TResult}"/>.</summary>
      public void ExecuteInIsolatedScope([InstantHandle]Action<IScopeResolver> action) =>
         @this.ExecuteInIsolatedScope(action.ToFunc());
   }

   static void EndSynchronousRun(IScope scope)
   {
      if(scope is IScopeOfASynchronousRun run) run.EndSynchronousRun();
      else scope.Dispose();
   }
}
