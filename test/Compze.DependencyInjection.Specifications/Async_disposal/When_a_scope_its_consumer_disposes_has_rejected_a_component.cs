using Compze.DependencyInjection.Abstractions;
using Compze.DependencyInjection.Specifications.Infrastructure;
using Compze.Must;
using static Compze.Must.MustActions;

namespace Compze.DependencyInjection.Specifications.Async_disposal;

///<summary>A consumer begins a scope, requires synchronous dispose methods of it, and resolves a component whose factory's result<br/>
/// turns out to be async-only: the scope rejects it and begins disposing it. Then the consumer disposes the scope itself, with no<br/>
/// runner to end it.</summary>
public class When_a_scope_its_consumer_disposes_has_rejected_a_component
{
   [DependencyInjectionContainerMatrix]
   public async Task its_synchronous_disposal_throws_while_the_rejected_component_is_still_disposing_and_disposes_nothing()
   {
      var rejectedComponentsDisposal = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
      await using var container = AContainerWhoseRejectedComponentDisposesWith(_ => new ValueTask(rejectedComponentsDisposal.Task));
      var (scope, dependency) = AScopeThatRejectedAComponent(container);

      Invoking(scope.Dispose).Must().Throw<InvalidOperationException>()
                             .Which.Message.Must().Contain(nameof(RejectedComponent)).Contain(nameof(IAsyncDisposable.DisposeAsync));
      dependency.IsDisposed.Must().BeFalse();

      rejectedComponentsDisposal.SetResult();
      await scope.DisposeAsync();
      dependency.IsDisposed.Must().BeTrue();
   }

   [DependencyInjectionContainerMatrix]
   public async Task its_asynchronous_disposal_disposes_its_other_components_only_once_the_rejected_component_has_disposed()
   {
      var rejectedComponentsDisposal = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
      var itsDependencyLivedThroughItsDisposal = false;
      await using var container = AContainerWhoseRejectedComponentDisposesWith(async itsDependency =>
      {
         await rejectedComponentsDisposal.Task;
         itsDependencyLivedThroughItsDisposal = !itsDependency.IsDisposed;
      });
      var (scope, dependency) = AScopeThatRejectedAComponent(container);

      var disposing = scope.DisposeAsync().AsTask();
      disposing.IsCompleted.Must().BeFalse();
      dependency.IsDisposed.Must().BeFalse();

      rejectedComponentsDisposal.SetResult();
      await disposing;
      itsDependencyLivedThroughItsDisposal.Must().BeTrue();
      dependency.IsDisposed.Must().BeTrue();
   }

   [DependencyInjectionContainerMatrix]
   public async Task its_asynchronous_disposal_disposes_its_other_components_and_reports_the_failure_of_the_rejected_components_disposal()
   {
      await using var container = AContainerWhoseRejectedComponentDisposesWith(_ => throw new ApplicationException("Cleanup failed"));
      var (scope, dependency) = AScopeThatRejectedAComponent(container);

      (await InvokingAsync(() => scope.DisposeAsync().AsTask()).Must().ThrowAsync<ApplicationException>())
        .Which.Message.Must().Contain("Cleanup failed");
      dependency.IsDisposed.Must().BeTrue();
   }

   [DependencyInjectionContainerMatrix]
   public async Task its_synchronous_disposal_after_the_rejected_component_failed_to_dispose_disposes_its_other_components_and_reports_the_failure()
   {
      await using var container = AContainerWhoseRejectedComponentDisposesWith(_ => throw new ApplicationException("Cleanup failed"));
      var (scope, dependency) = AScopeThatRejectedAComponent(container);

      Invoking(scope.Dispose).Must().Throw<ApplicationException>().Which.Message.Must().Contain("Cleanup failed");
      dependency.IsDisposed.Must().BeTrue();
   }

   static IDependencyInjectionContainer AContainerWhoseRejectedComponentDisposesWith(Func<Dependency, ValueTask> dispose)
   {
      var builder = DependencyInjectionContainerFactory.CreateContainerBuilder();
      builder.Registrar.Register(Scoped.For<Dependency>().CreatedBy(() => new Dependency()),
                                 Scoped.For<IComponent>().CreatedBy(IComponent (Dependency dependency) => new RejectedComponent(() => dispose(dependency))));
      return builder.Build();
   }

   static (IScope Scope, Dependency Dependency) AScopeThatRejectedAComponent(IDependencyInjectionContainer container)
   {
      var scope = container.BeginScope();
      var dependency = scope.Resolve<Dependency>();
      scope.Resolver.RequireSynchronousDisposeMethodOfAllResolvedComponents();
      Invoking(() => scope.Resolve<IComponent>()).Must().Throw<Exception>().Which.GetBaseException().Message.Must().Contain(nameof(RejectedComponent));
      return (scope, dependency);
   }

   interface IComponent;

   ///<summary>Async-only, which its factory's declared type, <see cref="IComponent"/>, doesn't show.</summary>
   sealed class RejectedComponent(Func<ValueTask> dispose) : IComponent, IAsyncDisposable
   {
      readonly Func<ValueTask> _dispose = dispose;
      public ValueTask DisposeAsync() => _dispose();
   }

   sealed class Dependency : IDisposable
   {
      internal bool IsDisposed { get; private set; }
      public void Dispose() => IsDisposed = true;
   }
}
