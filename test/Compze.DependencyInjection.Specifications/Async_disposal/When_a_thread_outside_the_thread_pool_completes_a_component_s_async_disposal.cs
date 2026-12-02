using Compze.DependencyInjection.Specifications.Infrastructure;
using Compze.Must;

namespace Compze.DependencyInjection.Specifications.Async_disposal;

///<summary>A container disposed asynchronously disposes a component whose <see cref="IAsyncDisposable.DisposeAsync"/> returns a task<br/>
/// that a thread outside the thread pool completes, after the container's disposal has suspended. The task's<br/>
/// <see cref="TaskCompletionSource"/> runs continuations synchronously, as it does by default, so the container's disposal would go on<br/>
/// on that thread, and with it the code of whoever awaits it through <c>ConfigureAwait(false)</c>, unless it hops to the thread pool.</summary>
public class When_a_thread_outside_the_thread_pool_completes_a_component_s_async_disposal
{
   readonly TaskCompletionSource _componentsDisposal = new();

   [DependencyInjectionContainerMatrix]
   public async Task the_code_after_awaiting_the_container_s_DisposeAsync_through_ConfigureAwait_false_runs_on_a_thread_pool_thread()
   {
      var builder = DependencyInjectionContainerFactory.CreateContainerBuilder();
      builder.Registrar.Register(TrackedTransient.For<IComponentWithAnAsyncDisposal>().CreatedBy(() => new ComponentWhoseDisposalIsTheTask(_componentsDisposal.Task)));
      var container = builder.Build();
      container.Resolve<IComponentWithAnAsyncDisposal>();

      var awaitingTheContainersDisposal = IsOnAThreadPoolThreadAfterAwaitingAsync(container.DisposeAsync());
      CompleteTheComponentsDisposalOnAThreadOutsideThePool();

      (await awaitingTheContainersDisposal).Must().BeTrue();
   }

   void CompleteTheComponentsDisposalOnAThreadOutsideThePool()
   {
      var threadOutsideThePool = new Thread(_componentsDisposal.SetResult) { IsBackground = true, Name = nameof(CompleteTheComponentsDisposalOnAThreadOutsideThePool) };
      threadOutsideThePool.Start();
      threadOutsideThePool.Join();
   }

   static async Task<bool> IsOnAThreadPoolThreadAfterAwaitingAsync(ValueTask disposal)
   {
      await disposal.ConfigureAwait(false);
      return Thread.CurrentThread.IsThreadPoolThread;
   }

   public interface IComponentWithAnAsyncDisposal : IAsyncDisposable;

   sealed class ComponentWhoseDisposalIsTheTask : IComponentWithAnAsyncDisposal
   {
      readonly Task _disposal;
      internal ComponentWhoseDisposalIsTheTask(Task disposal) => _disposal = disposal;
      public ValueTask DisposeAsync() => new(_disposal);
   }
}
