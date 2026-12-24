using System.Collections.Concurrent;
using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.Must;
using Compze.Tessaging.TessageBus;
using Compze.Tessaging.TessageTypes;
using Compze.Tessaging.Typermedia;
using Compze.Tessaging.IntegrationSpecifications.InProcess;
using Compze.Tests.Infrastructure.XUnit;
using Compze.Threading;
using Compze.Threading.Testing;
using Compze.UnitOfWork;

#pragma warning disable IDE1006 //Reviewed OK: Test Naming Styles

namespace Compze.Tessaging.IntegrationSpecifications.Engine;

///<summary>The registration-overload vocabulary (see the main partial): every <c>ForTommand</c>/<c>ForTuery</c>/<c>ForTevent</c><br/>
/// overload — the core resolver-taking verbs and every convenience form that resolves extra lambda parameters — declares a<br/>
/// handler that actually handles, with its dependencies actually resolved. One handler per overload, one tessage through each.</summary>
public partial class Given_a_container_composing_a_LocalTessagingEngine
{
   static void RegisterHandlerDependencies(IComponentRegistrar registrar) =>
      registrar.Register(
         Scoped.For<FirstHandlerDependency>().CreatedBy(() => new FirstHandlerDependency()),
         Scoped.For<SecondHandlerDependency>().CreatedBy(() => new SecondHandlerDependency()),
         Scoped.For<ThirdHandlerDependency>().CreatedBy(() => new ThirdHandlerDependency()),
         Scoped.For<FourthHandlerDependency>().CreatedBy(() => new FourthHandlerDependency()));

   public class with_typermedia_handlers_declared_through_every_registration_overload : Given_a_container_composing_a_LocalTessagingEngine
   {
      readonly List<string> _handledTommands = [];
      readonly List<object> _voidTommandHandlerDependencies = [];

      public with_typermedia_handlers_declared_through_every_registration_overload() =>
         ComposeContainerWithEngine(RegisterHandlerDependencies, engine => engine.RegisterTypermediaHandlers(handle =>
         {
            handle.Tommands.ForTommand((ActionOverloadTommand _) => _handledTommands.Add(nameof(ActionOverloadTommand)))
               .ForTommand((AsyncOverloadTommand _) =>
             {
                _handledTommands.Add(nameof(AsyncOverloadTommand));
                return Task.CompletedTask;
             })
               .ForTommand((ActionWithDependencyOverloadTommand _, FirstHandlerDependency resolved) =>
             {
                _handledTommands.Add(nameof(ActionWithDependencyOverloadTommand));
                _voidTommandHandlerDependencies.Add(resolved);
             })
               .ForTommand((AsyncWithDependencyOverloadTommand _, SecondHandlerDependency resolved) =>
             {
                _handledTommands.Add(nameof(AsyncWithDependencyOverloadTommand));
                _voidTommandHandlerDependencies.Add(resolved);
                return Task.CompletedTask;
             })
               .ForTommand((UnitOfWorkResolverOverloadTommand _, IUnitOfWorkResolver unitOfWork) =>
             {
                _handledTommands.Add(nameof(UnitOfWorkResolverOverloadTommand));
                _voidTommandHandlerDependencies.Add(unitOfWork.Resolve<ThirdHandlerDependency>());
                return Task.CompletedTask;
             });
            //The endpoint specifications exercise result-bearing overloads with at-most-once typermedia tommands.
            handle.Tueries.ForTuery((PlainOverloadTuery _) => "returned by the plain overload")
               .ForTuery((OneDependencyOverloadTuery _, FirstHandlerDependency first) => $"resolved: {GetServiceNames(first)}")
               .ForTuery((TwoDependencyOverloadTuery _, FirstHandlerDependency first, SecondHandlerDependency second) => $"resolved: {GetServiceNames(first, second)}")
               .ForTuery((ThreeDependencyOverloadTuery _, FirstHandlerDependency first, SecondHandlerDependency second, ThirdHandlerDependency third) => $"resolved: {GetServiceNames(first, second, third)}")
               .ForTuery((FourDependencyOverloadTuery _, FirstHandlerDependency first, SecondHandlerDependency second, ThirdHandlerDependency third, FourthHandlerDependency fourth) => $"resolved: {GetServiceNames(first, second, third, fourth)}")
               .ForTuery((AsyncScopeResolverOverloadTuery _, IScopeResolver scope) => Task.FromResult($"resolved: {GetServiceNames(scope.Resolve<FourthHandlerDependency>())}"));
         }));

      static string GetServiceNames(params object[] resolvedServices) => string.Join(", ", resolvedServices.Select(it => it.GetType().Name));

      void ExecuteInUnitOfWork(IStrictlyLocalTommand tommand) =>
         Container.ScopeFactory.ExecuteUnitOfWork(unitOfWork => unitOfWork.Resolve<ILocalTypermediaNavigatorSession>().Execute(tommand));

      ///<summary>Executes a tommand whose handler was declared through an asynchronous overload: only ExecuteAsync runs one.</summary>
      async Task ExecuteInUnitOfWorkAsync(IStrictlyLocalTommand tommand) =>
         await Container.ScopeFactory.ExecuteUnitOfWorkAsync(async unitOfWork => await unitOfWork.Resolve<ILocalTypermediaNavigatorSession>().ExecuteAsync(tommand));

      TResult Execute<TTuery, TResult>(IStrictlyLocalTuery<TTuery, TResult> tuery) where TTuery : IStrictlyLocalTuery<TTuery, TResult> where TResult : class =>
         Container.ScopeFactory.ExecuteInIsolatedScope(scope => scope.Resolve<ILocalTypermediaNavigatorSession>().Execute(tuery));

      ///<summary>Executes a tuery whose handler was declared through an asynchronous overload: only ExecuteAsync runs one.</summary>
      async Task<TResult> ExecuteAsync<TTuery, TResult>(IStrictlyLocalTuery<TTuery, TResult> tuery) where TTuery : IStrictlyLocalTuery<TTuery, TResult> where TResult : class =>
         await Container.ScopeFactory.ExecuteInIsolatedScopeAsync(async scope => await scope.Resolve<ILocalTypermediaNavigatorSession>().ExecuteAsync(tuery));

      [PCT] public void the_tommand_declared_through_the_plain_action_overload_is_handled()
      {
         ExecuteInUnitOfWork(new ActionOverloadTommand());
         _handledTommands.Single().Must().Be(nameof(ActionOverloadTommand));
      }

      [PCT] public async Task the_tommand_declared_through_the_async_overload_is_handled()
      {
         await ExecuteInUnitOfWorkAsync(new AsyncOverloadTommand());
         _handledTommands.Single().Must().Be(nameof(AsyncOverloadTommand));
      }

      [PCT] public void the_tommand_declared_through_the_action_with_dependency_overload_is_handled_with_its_dependency_resolved()
      {
         ExecuteInUnitOfWork(new ActionWithDependencyOverloadTommand());
         _handledTommands.Single().Must().Be(nameof(ActionWithDependencyOverloadTommand));
         _voidTommandHandlerDependencies.Single().GetType().Must().Be(typeof(FirstHandlerDependency));
      }

      [PCT] public async Task the_tommand_declared_through_the_async_with_dependency_overload_is_handled_with_its_dependency_resolved()
      {
         await ExecuteInUnitOfWorkAsync(new AsyncWithDependencyOverloadTommand());
         _handledTommands.Single().Must().Be(nameof(AsyncWithDependencyOverloadTommand));
         _voidTommandHandlerDependencies.Single().GetType().Must().Be(typeof(SecondHandlerDependency));
      }

      [PCT] public async Task the_tommand_declared_through_the_core_unit_of_work_resolver_overload_is_handled_and_resolves_through_the_received_resolver()
      {
         await ExecuteInUnitOfWorkAsync(new UnitOfWorkResolverOverloadTommand());
         _handledTommands.Single().Must().Be(nameof(UnitOfWorkResolverOverloadTommand));
         _voidTommandHandlerDependencies.Single().GetType().Must().Be(typeof(ThirdHandlerDependency));
      }

      [PCT] public void the_tuery_declared_through_the_plain_overload_returns_a_result() =>
         Execute(new PlainOverloadTuery()).Must().Be("returned by the plain overload");

      [PCT] public void the_tuery_declared_through_the_one_dependency_overload_returns_a_result_with_its_dependency_resolved() =>
         Execute(new OneDependencyOverloadTuery()).Must().Be($"resolved: {nameof(FirstHandlerDependency)}");

      [PCT] public void the_tuery_declared_through_the_two_dependency_overload_returns_a_result_with_both_dependencies_resolved() =>
         Execute(new TwoDependencyOverloadTuery()).Must().Be($"resolved: {nameof(FirstHandlerDependency)}, {nameof(SecondHandlerDependency)}");

      [PCT] public void the_tuery_declared_through_the_three_dependency_overload_returns_a_result_with_all_three_dependencies_resolved() =>
         Execute(new ThreeDependencyOverloadTuery()).Must().Be($"resolved: {nameof(FirstHandlerDependency)}, {nameof(SecondHandlerDependency)}, {nameof(ThirdHandlerDependency)}");

      [PCT] public void the_tuery_declared_through_the_four_dependency_overload_returns_a_result_with_all_four_dependencies_resolved() =>
         Execute(new FourDependencyOverloadTuery()).Must().Be($"resolved: {nameof(FirstHandlerDependency)}, {nameof(SecondHandlerDependency)}, {nameof(ThirdHandlerDependency)}, {nameof(FourthHandlerDependency)}");

      [PCT] public async Task the_tuery_declared_through_the_core_scope_resolver_overload_returns_a_result_and_resolves_through_the_received_resolver() =>
         (await ExecuteAsync(new AsyncScopeResolverOverloadTuery())).Must().Be($"resolved: {nameof(FourthHandlerDependency)}");
   }

   //The exactly-once ForTommand forms need a tommand sender, which is endpoint-tier machinery — they are exercised in the Hosting specs
   //(Given_an_exactly_once_tessaging_endpoint_declaring_no_discovery_registry), as are the result-bearing typermedia forms.
   public class with_tessage_bus_handlers_declared_through_every_ForTevent_overload : Given_a_container_composing_a_LocalTessagingEngine
   {
      readonly List<string> _receivingOverloads = [];
      readonly List<object> _teventHandlerDependencies = [];

      public with_tessage_bus_handlers_declared_through_every_ForTevent_overload() =>
         ComposeContainerWithEngine(RegisterHandlerDependencies, engine => engine.RegisterTessageBusHandlers(handle => handle.BestEffortTevents
            .ForTevent((IMyGreetingTevent.Requested _) => _receivingOverloads.Add("action"))
            .ForTevent((IMyGreetingTevent.Requested _) =>
             {
                _receivingOverloads.Add("async");
                return Task.CompletedTask;
             })
            .ForTevent((IMyGreetingTevent.Requested _, FirstHandlerDependency resolved) =>
             {
                _receivingOverloads.Add("action with one dependency");
                _teventHandlerDependencies.Add(resolved);
             })
            .ForTevent((IMyGreetingTevent.Requested _, SecondHandlerDependency resolved) =>
             {
                _receivingOverloads.Add("async with one dependency");
                _teventHandlerDependencies.Add(resolved);
                return Task.CompletedTask;
             })
            .ForTevent((IMyGreetingTevent.Requested _, FirstHandlerDependency first, SecondHandlerDependency second) =>
             {
                _receivingOverloads.Add("action with two dependencies");
                _teventHandlerDependencies.Add(first);
                _teventHandlerDependencies.Add(second);
             })
            .ForTevent((IMyGreetingTevent.Requested _, ThirdHandlerDependency third, FourthHandlerDependency fourth) =>
             {
                _receivingOverloads.Add("async with two dependencies");
                _teventHandlerDependencies.Add(third);
                _teventHandlerDependencies.Add(fourth);
                return Task.CompletedTask;
             })));

      ///<summary>Uses <see cref="IUnitOfWorkTeventPublisher.PublishAsync"/> because three overloads register asynchronous<br/>
      /// handlers, which <see cref="IUnitOfWorkTeventPublisher.Publish"/> rejects.</summary>
      [PCT] public async Task publishing_one_tevent_reaches_the_handlers_of_all_six_ForTevent_overloads_with_their_dependencies_resolved()
      {
         await Container.ScopeFactory.ExecuteUnitOfWorkAsync(async unitOfWork => await unitOfWork.Resolve<IUnitOfWorkTeventPublisher>().PublishAsync(new MySpecialGreetingRequestedTevent()));

         _receivingOverloads.Must().SequenceEqual(["action", "async", "action with one dependency", "async with one dependency", "action with two dependencies", "async with two dependencies"]);
         _teventHandlerDependencies.Select(it => it.GetType()).Must().SequenceEqual(
            [typeof(FirstHandlerDependency), typeof(SecondHandlerDependency), typeof(FirstHandlerDependency), typeof(SecondHandlerDependency), typeof(ThirdHandlerDependency), typeof(FourthHandlerDependency)]);
      }
   }

   public class with_tevent_observers_declared_through_every_registration_overload : Given_a_container_composing_a_LocalTessagingEngine
   {
      readonly ConcurrentBag<string> _observingOverloads = [];
      readonly ConcurrentBag<object> _observerDependencies = [];
      readonly IThreadGate _observerGate = IThreadGate.NewOpen(WaitTimeout.Seconds(10), nameof(_observerGate));

      public with_tevent_observers_declared_through_every_registration_overload() =>
         ComposeContainerWithEngine(RegisterHandlerDependencies, engine => engine.ObserveTevents(observe => observe
            .ForTevent((IMyGreetingTevent.Requested _) =>
             {
                _observingOverloads.Add("plain");
                _observerGate.AwaitPassThrough();
             })
            .ForTevent((IMyGreetingTevent.Requested _, FirstHandlerDependency resolved) =>
             {
                _observingOverloads.Add("one dependency");
                _observerDependencies.Add(resolved);
                _observerGate.AwaitPassThrough();
             })
            .ForTevent((IMyGreetingTevent.Requested _, SecondHandlerDependency second, ThirdHandlerDependency third) =>
             {
                _observingOverloads.Add("two dependencies");
                _observerDependencies.Add(second);
                _observerDependencies.Add(third);
                _observerGate.AwaitPassThrough();
             })));

      [PCT] public async Task publishing_one_tevent_reaches_the_observers_of_all_three_ForTevent_overloads_with_their_dependencies_resolved()
      {
         Container.ScopeFactory.ExecuteUnitOfWork(unitOfWork => unitOfWork.Resolve<IUnitOfWorkTeventPublisher>().Publish(new MySpecialGreetingRequestedTevent()));
         await _observerGate.AwaitPassedThroughCountEqualToAsync(3);

         _observingOverloads.Must().Contain("plain");
         _observingOverloads.Must().Contain("one dependency");
         _observingOverloads.Must().Contain("two dependencies");
         _observerDependencies.Select(it => it.GetType()).Must().Contain(typeof(FirstHandlerDependency));
         _observerDependencies.Select(it => it.GetType()).Must().Contain(typeof(SecondHandlerDependency));
         _observerDependencies.Select(it => it.GetType()).Must().Contain(typeof(ThirdHandlerDependency));
      }
   }

   public class with_async_tevent_observers_declared_through_every_registration_overload : Given_a_container_composing_a_LocalTessagingEngine
   {
      readonly ConcurrentBag<string> _observingOverloads = [];
      readonly ConcurrentBag<object> _observerDependencies = [];
      readonly IThreadGate _observerGate = IThreadGate.NewOpen(WaitTimeout.Seconds(10), nameof(_observerGate));

      public with_async_tevent_observers_declared_through_every_registration_overload() =>
         ComposeContainerWithEngine(RegisterHandlerDependencies, engine => engine.ObserveTevents(observe => observe
            .ForTevent(async (IMyGreetingTevent.Requested _) =>
             {
                await Task.Yield();
                _observingOverloads.Add("plain");
                await _observerGate.AwaitPassThroughAsync();
             })
            .ForTevent(async (IMyGreetingTevent.Requested _, FirstHandlerDependency resolved) =>
             {
                await Task.Yield();
                _observingOverloads.Add("one dependency");
                _observerDependencies.Add(resolved);
                await _observerGate.AwaitPassThroughAsync();
             })
            .ForTevent(async (IMyGreetingTevent.Requested _, SecondHandlerDependency second, ThirdHandlerDependency third) =>
             {
                await Task.Yield();
                _observingOverloads.Add("two dependencies");
                _observerDependencies.Add(second);
                _observerDependencies.Add(third);
                await _observerGate.AwaitPassThroughAsync();
             })
            .ForTevent(async (IMyGreetingTevent.Requested _, IScopeResolver scope) =>
             {
                await Task.Yield();
                _observingOverloads.Add("scope");
                _observerDependencies.Add(scope.Resolve<FourthHandlerDependency>());
                await _observerGate.AwaitPassThroughAsync();
             })));

      [PCT] public async Task publishing_one_tevent_reaches_the_async_observers_of_all_four_ForTevent_overloads_with_their_dependencies_resolved()
      {
         Container.ScopeFactory.ExecuteUnitOfWork(unitOfWork => unitOfWork.Resolve<IUnitOfWorkTeventPublisher>().Publish(new MySpecialGreetingRequestedTevent()));
         await _observerGate.AwaitPassedThroughCountEqualToAsync(4);

         _observingOverloads.Must().Contain("plain");
         _observingOverloads.Must().Contain("one dependency");
         _observingOverloads.Must().Contain("two dependencies");
         _observingOverloads.Must().Contain("scope");
         _observerDependencies.Select(it => it.GetType()).Must().Contain(typeof(FirstHandlerDependency));
         _observerDependencies.Select(it => it.GetType()).Must().Contain(typeof(SecondHandlerDependency));
         _observerDependencies.Select(it => it.GetType()).Must().Contain(typeof(ThirdHandlerDependency));
         _observerDependencies.Select(it => it.GetType()).Must().Contain(typeof(FourthHandlerDependency));
      }
   }
}

class FirstHandlerDependency;
class SecondHandlerDependency;
class ThirdHandlerDependency;
class FourthHandlerDependency;

class ActionOverloadTommand : StrictlyLocal.Tommands.StrictlyLocalTommand;
class AsyncOverloadTommand : StrictlyLocal.Tommands.StrictlyLocalTommand;
class ActionWithDependencyOverloadTommand : StrictlyLocal.Tommands.StrictlyLocalTommand;
class AsyncWithDependencyOverloadTommand : StrictlyLocal.Tommands.StrictlyLocalTommand;
class UnitOfWorkResolverOverloadTommand : StrictlyLocal.Tommands.StrictlyLocalTommand;

class PlainOverloadTuery : StrictlyLocal.Tueries.StrictlyLocalTuery<PlainOverloadTuery, string>;
class OneDependencyOverloadTuery : StrictlyLocal.Tueries.StrictlyLocalTuery<OneDependencyOverloadTuery, string>;
class TwoDependencyOverloadTuery : StrictlyLocal.Tueries.StrictlyLocalTuery<TwoDependencyOverloadTuery, string>;
class ThreeDependencyOverloadTuery : StrictlyLocal.Tueries.StrictlyLocalTuery<ThreeDependencyOverloadTuery, string>;
class FourDependencyOverloadTuery : StrictlyLocal.Tueries.StrictlyLocalTuery<FourDependencyOverloadTuery, string>;
class AsyncScopeResolverOverloadTuery : StrictlyLocal.Tueries.StrictlyLocalTuery<AsyncScopeResolverOverloadTuery, string>;
