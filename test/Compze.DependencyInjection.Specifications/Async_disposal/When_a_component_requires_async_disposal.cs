using Compze.DependencyInjection.Specifications.Infrastructure;
using Compze.Must;
using static Compze.Must.MustActions;

namespace Compze.DependencyInjection.Specifications.Async_disposal;

public class When_a_component_requires_async_disposal
{
   [DependencyInjectionContainerMatrix]
   public async Task a_singleton_created_for_a_scoped_dependency_belongs_to_the_root_alone()
   {
      var builder = DependencyInjectionContainerFactory.CreateContainerBuilder();
      builder.Registrar.Register(Singleton.For<AsyncOnly>().CreatedBy(() => new AsyncOnly()),
                                 Scoped.For<Dependent>().CreatedBy((AsyncOnly singleton) => new Dependent(singleton)));
      var container = builder.Build();
      var scope = container.BeginScope();
      var singleton = scope.Resolve<Dependent>().Singleton;
      scope.Dispose();
      Invoking(container.Dispose).Must().Throw<InvalidOperationException>().Which.Message.Must().Contain(nameof(AsyncOnly));
      singleton.Disposals.Must().Be(0);
      await container.DisposeAsync();
      singleton.Disposals.Must().Be(1);
   }

   [DependencyInjectionContainerMatrix]
   public async Task async_units_of_work_and_isolated_scopes_await_their_own_components_and_leave_the_root_synchronously_disposable()
   {
      var builder = DependencyInjectionContainerFactory.CreateContainerBuilder();
      builder.Registrar.Register(Scoped.For<AsyncOnly>().CreatedBy(() => new AsyncOnly()));
      using var container = builder.Build();
      var first = await container.ScopeFactory.ExecuteUnitOfWorkAsync(it => Task.FromResult(it.Resolve<AsyncOnly>()));
      first.Disposals.Must().Be(1);
      var second = await container.ScopeFactory.ExecuteInIsolatedScopeAsync(it => Task.FromResult(it.Resolve<AsyncOnly>()));
      second.Disposals.Must().Be(1);
   }

   [DependencyInjectionContainerMatrix]
   public void synchronous_disposal_calls_only_the_synchronous_method_on_the_calling_thread_in_reverse_creation_order()
   {
      var log = new List<int>();
      var builder = DependencyInjectionContainerFactory.CreateContainerBuilder();
      builder.Registrar.Register(TrackedTransient.For<Dual>().CreatedBy(() => new Dual(log)));
      var container = builder.Build();
      var first = container.Resolve<Dual>();
      var last = container.Resolve<Dual>();
      var caller = Environment.CurrentManagedThreadId;
      container.Dispose();
      log.Must().SequenceEqual([last.Id, first.Id]);
      first.DisposingThread.Must().Be(caller);
      last.DisposingThread.Must().Be(caller);
   }

   [DependencyInjectionContainerMatrix]
   public void synchronous_runners_keep_the_original_failure_when_the_scope_requires_async_disposal()
   {
      var builder = DependencyInjectionContainerFactory.CreateContainerBuilder();
      builder.Registrar.Register(Scoped.For<AsyncOnly>().CreatedBy(() => new AsyncOnly()));
      using var container = builder.Build();
      var failure = new ApplicationException("The work failed.");
      Invoking(() => container.ExecuteUnitOfWork(it =>
      {
         it.Resolve<AsyncOnly>();
         throw failure;
      })).Must().Throw<ApplicationException>().Which.Must().Be(failure);
      Invoking(() => container.ExecuteInIsolatedScope(it =>
      {
         it.Resolve<AsyncOnly>();
         throw failure;
      })).Must().Throw<ApplicationException>().Which.Must().Be(failure);
   }

   [DependencyInjectionContainerMatrix]
   public void a_refusal_after_successful_work_identifies_the_asynchronous_runner_to_use()
   {
      var builder = DependencyInjectionContainerFactory.CreateContainerBuilder();
      builder.Registrar.Register(Scoped.For<AsyncOnly>().CreatedBy(() => new AsyncOnly()));
      using var container = builder.Build();
      Invoking(() => container.ExecuteUnitOfWork(it => it.Resolve<AsyncOnly>())).Must().Throw<InvalidOperationException>()
         .Which.Message.Must().Contain("ExecuteUnitOfWorkAsync");
      Invoking(() => container.ExecuteInIsolatedScope(it => it.Resolve<AsyncOnly>())).Must().Throw<InvalidOperationException>()
         .Which.Message.Must().Contain("ExecuteInIsolatedScopeAsync");
   }

   sealed class AsyncOnly : IAsyncDisposable
   {
      internal int Disposals { get; private set; }

      public async ValueTask DisposeAsync()
      {
         await Task.Yield();
         Disposals++;
      }
   }

   sealed class Dependent(AsyncOnly singleton)
   {
      internal AsyncOnly Singleton { get; } = singleton;
   }

   sealed class Dual(List<int> log) : IDisposable, IAsyncDisposable
   {
      static int _nextId;
      readonly List<int> _log = log;
      internal int Id { get; } = Interlocked.Increment(ref _nextId);
      internal int DisposingThread { get; private set; }

      public void Dispose()
      {
         DisposingThread = Environment.CurrentManagedThreadId;
         _log.Add(Id);
      }

      public ValueTask DisposeAsync() => throw new InvalidOperationException("Unexpected asynchronous disposal.");
   }
}
