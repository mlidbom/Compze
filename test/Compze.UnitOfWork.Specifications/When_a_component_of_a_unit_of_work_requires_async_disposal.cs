using Compze.DependencyInjection;
using Compze.Must;
using Compze.UnitOfWork.Specifications.Infrastructure;
using static Compze.Must.MustActions;

namespace Compze.UnitOfWork.Specifications;

public class When_a_component_of_a_unit_of_work_requires_async_disposal
{
   [DependencyInjectionContainerMatrix]
   public async Task an_async_unit_of_work_awaits_its_own_components_and_leaves_the_root_synchronously_disposable()
   {
      var builder = DependencyInjectionContainerFactory.CreateContainerBuilder();
      builder.Registrar.Register(Scoped.For<AsyncOnly>().CreatedBy(() => new AsyncOnly()));
      using var container = builder.Build();
      var component = await container.ScopeFactory.ExecuteUnitOfWorkAsync(it => Task.FromResult(it.Resolve<AsyncOnly>()));
      component.Disposals.Must().Be(1);
   }

   [DependencyInjectionContainerMatrix]
   public async Task a_synchronous_unit_of_work_keeps_the_original_failure()
   {
      var builder = DependencyInjectionContainerFactory.CreateContainerBuilder();
      builder.Registrar.Register(Scoped.For<AsyncOnly>().CreatedBy(() => new AsyncOnly()));
      await using var container = builder.Build();
      var failure = new ApplicationException("The work failed.");
      Invoking(() => container.ExecuteUnitOfWork(it =>
      {
         it.Resolve<AsyncOnly>();
         throw failure;
      })).Must().Throw<ApplicationException>().Which.Must().Be(failure);
   }

   [DependencyInjectionContainerMatrix]
   public async Task a_synchronous_unit_of_work_whose_work_succeeds_is_refused_naming_ExecuteUnitOfWorkAsync()
   {
      var builder = DependencyInjectionContainerFactory.CreateContainerBuilder();
      builder.Registrar.Register(Scoped.For<AsyncOnly>().CreatedBy(() => new AsyncOnly()));
      await using var container = builder.Build();
      Invoking(() => container.ExecuteUnitOfWork(it => it.Resolve<AsyncOnly>())).Must().Throw<InvalidOperationException>()
         .Which.Message.Must().Contain(nameof(IScopeFactoryUnitOfWorkRunner.ExecuteUnitOfWorkAsync));
   }

   [DependencyInjectionContainerMatrix]
   public async Task a_synchronous_unit_of_work_refused_after_its_work_succeeds_rolls_back()
   {
      var builder = DependencyInjectionContainerFactory.CreateContainerBuilder();
      builder.Registrar.Register(Scoped.For<AsyncOnly>().CreatedBy(() => new AsyncOnly()));
      await using var container = builder.Build();
      var committed = false;
      Invoking(() => container.ExecuteUnitOfWork(it =>
      {
         it.OnCommittedSuccessfully(() => committed = true);
         it.Resolve<AsyncOnly>();
      })).Must().Throw<InvalidOperationException>();
      committed.Must().BeFalse();
   }

   [DependencyInjectionContainerMatrix]
   public void a_known_async_only_component_is_refused_before_construction_in_a_commit_callback()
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
      container.ExecuteUnitOfWork(it => it.OnCommittedSuccessfully(() =>
         refusal = Invoking(it.Resolve<AsyncOnly>).Must().Throw<Exception>().Which));

      calls.Must().Be(0);
      refusal.Must().NotBeNull().Actual.GetBaseException().Message.Must().Contain(nameof(AsyncOnly)).Contain(nameof(IScopeFactoryUnitOfWorkRunner.ExecuteUnitOfWorkAsync));
   }

   [DependencyInjectionContainerMatrix]
   public async Task an_opaque_factory_result_refused_during_completion_is_released_once_and_the_root_awaits_it()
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
      container.ExecuteUnitOfWork(it => it.OnCompleted(() =>
         refusal = Invoking(it.Resolve<IComponent>).Must().Throw<Exception>().Which));

      refusal.Must().NotBeNull().Actual.GetBaseException().Message.Must().Contain(nameof(OpaqueComponent)).Contain(nameof(IScopeFactoryUnitOfWorkRunner.ExecuteUnitOfWorkAsync));
      calls.Must().Be(1);
      Invoking(container.Dispose).Must().Throw<InvalidOperationException>().Which.Message.Must().Contain("DisposeAsync");
      var finishing = container.DisposeAsync().AsTask();
      finishing.IsCompleted.Must().BeFalse();
      disposal.SetResult();
      await finishing;
      calls.Must().Be(1);
   }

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
}
