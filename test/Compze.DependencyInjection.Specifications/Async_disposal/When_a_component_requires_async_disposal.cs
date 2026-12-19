using Compze.DependencyInjection.Abstractions;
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
   public async Task async_isolated_scopes_await_their_own_components_and_leave_the_root_synchronously_disposable()
   {
      var builder = DependencyInjectionContainerFactory.CreateContainerBuilder();
      builder.Registrar.Register(Scoped.For<AsyncOnly>().CreatedBy(() => new AsyncOnly()));
      using var container = builder.Build();
      var component = await container.ScopeFactory.ExecuteInIsolatedScopeAsync(it => Task.FromResult(it.Resolve<AsyncOnly>()));
      component.Disposals.Must().Be(1);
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
   public async Task a_synchronous_isolated_scope_keeps_the_original_failure_when_the_scope_requires_async_disposal()
   {
      var builder = DependencyInjectionContainerFactory.CreateContainerBuilder();
      builder.Registrar.Register(Scoped.For<AsyncOnly>().CreatedBy(() => new AsyncOnly()));
      await using var container = builder.Build();
      var failure = new ApplicationException("The work failed.");
      Invoking(() => container.ExecuteInIsolatedScope(it =>
      {
         it.Resolve<AsyncOnly>();
         throw failure;
      })).Must().Throw<ApplicationException>().Which.Must().Be(failure);
   }

   [DependencyInjectionContainerMatrix]
   public async Task a_refusal_after_successful_work_identifies_the_asynchronous_runner_to_use()
   {
      var builder = DependencyInjectionContainerFactory.CreateContainerBuilder();
      builder.Registrar.Register(Scoped.For<AsyncOnly>().CreatedBy(() => new AsyncOnly()));
      await using var container = builder.Build();
      Invoking(() => container.ExecuteInIsolatedScope(it => it.Resolve<AsyncOnly>())).Must().Throw<InvalidOperationException>()
         .Which.Message.Must().Contain(nameof(IScopeFactoryCE.ExecuteInIsolatedScopeAsync));
   }

   [DependencyInjectionContainerMatrix]
   public async Task sealing_a_scope_that_owns_an_async_only_component_throws_naming_the_runner_it_was_given()
   {
      var builder = DependencyInjectionContainerFactory.CreateContainerBuilder();
      builder.Registrar.Register(Scoped.For<AsyncOnly>().CreatedBy(() => new AsyncOnly()));
      await using var container = builder.Build();
      Invoking(() => container.ExecuteInIsolatedScope(it =>
      {
         it.Resolve<AsyncOnly>();
         it.SealForSynchronousDisposal(TheAsynchronousRunner);
      })).Must().Throw<InvalidOperationException>().Which.Message.Must().Contain(nameof(AsyncOnly)).Contain(TheAsynchronousRunner);
   }

   [DependencyInjectionContainerMatrix]
   public void a_known_async_only_component_is_refused_before_construction_in_a_sealed_scope()
   {
      var builder = DependencyInjectionContainerFactory.CreateContainerBuilder();
      var calls = 0;
      builder.Registrar.Register(Scoped.For<AsyncOnly>().CreatedBy(() =>
      {
         calls++;
         return new AsyncOnly();
      }));
      using var container = builder.Build();
      Exception? refusal = null;
      container.ExecuteInIsolatedScope(it =>
      {
         it.SealForSynchronousDisposal(TheAsynchronousRunner);
         refusal = Invoking(it.Resolve<AsyncOnly>).Must().Throw<Exception>().Which;
      });

      calls.Must().Be(0);
      refusal.Must().NotBeNull().Actual.GetBaseException().Message.Must().Contain(nameof(AsyncOnly)).Contain(TheAsynchronousRunner);
   }

   [DependencyInjectionContainerMatrix]
   public async Task an_opaque_factory_result_refused_in_a_sealed_scope_is_released_once_and_the_root_awaits_it()
   {
      var builder = DependencyInjectionContainerFactory.CreateContainerBuilder();
      var disposal = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
      var calls = 0;
      builder.Registrar.Register(TrackedTransient.For<IComponent>().CreatedBy(IComponent () => new OpaqueComponent(() =>
      {
         calls++;
         return new ValueTask(disposal.Task);
      })));
      var container = builder.Build();
      Exception? refusal = null;
      container.ExecuteInIsolatedScope(it =>
      {
         it.SealForSynchronousDisposal(TheAsynchronousRunner);
         refusal = Invoking(it.Resolve<IComponent>).Must().Throw<Exception>().Which;
      });

      refusal.Must().NotBeNull().Actual.GetBaseException().Message.Must().Contain(nameof(OpaqueComponent)).Contain(TheAsynchronousRunner);
      calls.Must().Be(1);
      Invoking(container.Dispose).Must().Throw<InvalidOperationException>().Which.Message.Must().Contain("DisposeAsync");
      var finishing = container.DisposeAsync().AsTask();
      finishing.IsCompleted.Must().BeFalse();
      disposal.SetResult();
      await finishing;
      calls.Must().Be(1);
   }

   [DependencyInjectionContainerMatrix]
   public void synchronous_container_disposal_reports_a_completed_scope_cleanup_failure()
   {
      var container = AfterARefusalWhoseCleanupFails();
      Invoking(container.Dispose).Must().Throw<ApplicationException>().Which.Message.Must().Contain("Cleanup failed");
   }

   [DependencyInjectionContainerMatrix]
   public async Task asynchronous_container_disposal_reports_a_completed_scope_cleanup_failure()
   {
      var container = AfterARefusalWhoseCleanupFails();
      (await InvokingAsync(() => container.DisposeAsync().AsTask()).Must().ThrowAsync<ApplicationException>())
        .Which.Message.Must().Contain("Cleanup failed");
   }

   static IDependencyInjectionContainer AfterARefusalWhoseCleanupFails()
   {
      var builder = DependencyInjectionContainerFactory.CreateContainerBuilder();
      builder.Registrar.Register(Scoped.For<IComponent>().CreatedBy(() => new OpaqueComponent(() => throw new ApplicationException("Cleanup failed"))));
      var container = builder.Build();
      Invoking(() => container.ExecuteInIsolatedScope(it => it.Resolve<IComponent>())).Must().Throw<InvalidOperationException>();
      return container;
   }

   const string TheAsynchronousRunner = "TheAsynchronousRunner";

   interface IComponent;

   sealed class OpaqueComponent(Func<ValueTask> dispose) : IComponent, IAsyncDisposable
   {
      readonly Func<ValueTask> _dispose = dispose;
      public ValueTask DisposeAsync() => _dispose();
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
