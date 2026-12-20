using System.Collections.Concurrent;
using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.Must;
using Compze.Tessaging.Endpoints;
using Compze.Tessaging.Endpoints.ExactlyOnce;
using Compze.Tessaging.Specifications.TessageBus;
using Compze.Tessaging.Specifications.Typermedia;
using Compze.Tessaging.TessageBus;
using Compze.Tessaging.Typermedia;
using Compze.Tessaging.TessageTypes;
using Compze.Tests.Infrastructure;
using Compze.Tests.Infrastructure.Matrix;
using Compze.Tests.Infrastructure.XUnit;

namespace Compze.Tessaging.Specifications.HandlerRegistration;

public class When_handlers_declare_their_dependencies : UniversalTestBase
{
   readonly ConcurrentQueue<(Type Tessage, bool Asynchronous, Type[] Dependencies)> _invocations = new();

   [PCT] public Task handlers_that_take_only_the_tessage_are_invoked()
   {
      return VerifyHandlersAsync(0, new HandlerEndpoint
      {
         RegisterOnBuilder = endpoint =>
         {
            endpoint.RegisterTypermediaHandlers(handle =>
            {
               handle.Tueries.ForTuery(Answer<TheAnswerTuery>());
               handle.Tommands.ForTommand(Answer<RememberNumberTommand>())
                  .ForTommand(Handle<RememberNumberWithoutAnsweringTommand>());
            });
            endpoint.RegisterTessageBusHandlers(handle =>
            {
               handle.BestEffortTevents.ForTevent(Handle<ICancellationTevent.WithCancellationWaitingHandler>());
               handle.ExactlyOnceTevents.ForTevent(HandleAsync<IHandlingOrderTevent.Unordered>());
               handle.ExactlyOnceTommands.ForTommand(HandleAsync<UnorderedTommand>());
            });
            endpoint.RegisterDeferredTessageBusHandlers(handle => handle.ForTommand(HandleAsync<DeferredStep>()));
         },
         Tueries = handle => handle.ForTuery(AnswerAsync<AddTuery>()),
         TypermediaTommands = handle => handle
            .ForTommand(AnswerAsync<TommandTheNavigatingEndpointServes>())
            .ForTommand(HandleAsync<ThrowingTommandTheNavigatingEndpointServes>()),
         BestEffortTevents = handle => handle.ForTevent(HandleAsync<ICancellationTevent.WithCancellationWaitingHandler>()),
         ExactlyOnceTevents = handle => handle.ForTevent(HandleAsync<IHandlingOrderTevent.WithOrderedHandler>()),
         ExactlyOnceTommands = handle => handle.ForTommand(HandleAsync<UnhandledTommand>()),
         DeferredTommands = handle => handle.ForTommand(HandleAsync<OrderedStep>())
      });

      Action<TTessage> Handle<TTessage>() where TTessage : ITessage
         => tessage => Record(tessage);
      Func<TTessage, NumberResource> Answer<TTessage>() where TTessage : ITessage
         => tessage => Record(tessage);
      Func<TTessage, Task> HandleAsync<TTessage>() where TTessage : ITessage
         => tessage => RecordAsync(tessage);
      Func<TTessage, Task<NumberResource>> AnswerAsync<TTessage>() where TTessage : ITessage
         => tessage => RecordAsync(tessage);
   }

   [PCT] public Task handlers_that_take_one_dependency_receive_it()
   {
      return VerifyHandlersAsync(1, new HandlerEndpoint
      {
         RegisterOnBuilder = endpoint =>
         {
            endpoint.RegisterTypermediaHandlers(handle =>
            {
               handle.Tueries.ForTuery(AnswerAsync<AddTuery>());
               handle.Tommands.ForTommand(AnswerAsync<TommandTheNavigatingEndpointServes>())
                  .ForTommand(HandleAsync<ThrowingTommandTheNavigatingEndpointServes>());
            });
            endpoint.RegisterTessageBusHandlers(handle =>
            {
               handle.BestEffortTevents.ForTevent(HandleAsync<ICancellationTevent.WithCancellationWaitingHandler>());
               handle.ExactlyOnceTevents.ForTevent(HandleAsync<IHandlingOrderTevent.Unordered>());
               handle.ExactlyOnceTommands.ForTommand(HandleAsync<UnorderedTommand>());
            });
            endpoint.RegisterDeferredTessageBusHandlers(handle => handle.ForTommand(HandleAsync<DeferredStep>()));
         },
         Tueries = handle => handle.ForTuery(Answer<TheAnswerTuery>()),
         TypermediaTommands = handle => handle
            .ForTommand(Answer<RememberNumberTommand>())
            .ForTommand(Handle<RememberNumberWithoutAnsweringTommand>()),
         BestEffortTevents = handle => handle.ForTevent(Handle<ICancellationTevent.WithCancellationWaitingHandler>()),
         ExactlyOnceTevents = handle => handle.ForTevent(HandleAsync<IHandlingOrderTevent.WithOrderedHandler>()),
         ExactlyOnceTommands = handle => handle.ForTommand(HandleAsync<UnhandledTommand>()),
         DeferredTommands = handle => handle.ForTommand(HandleAsync<OrderedStep>())
      });

      Action<TTessage, First> Handle<TTessage>() where TTessage : ITessage
         => (tessage, first) => Record(tessage, first);
      Func<TTessage, First, NumberResource> Answer<TTessage>() where TTessage : ITessage
         => (tessage, first) => Record(tessage, first);
      Func<TTessage, First, Task> HandleAsync<TTessage>() where TTessage : ITessage
         => (tessage, first) => RecordAsync(tessage, first);
      Func<TTessage, First, Task<NumberResource>> AnswerAsync<TTessage>() where TTessage : ITessage
         => (tessage, first) => RecordAsync(tessage, first);
   }

   [PCT] public Task fourteen_dependencies_are_resolved_in_parameter_order()
   {
      return VerifyHandlersAsync(14, new HandlerEndpoint
      {
         RegisterOnBuilder = endpoint =>
         {
            endpoint.RegisterTypermediaHandlers(handle =>
            {
               handle.Tueries.ForTuery(Answer<TheAnswerTuery>());
               handle.Tommands.ForTommand(Answer<RememberNumberTommand>())
                  .ForTommand(Handle<RememberNumberWithoutAnsweringTommand>());
            });
            endpoint.RegisterTessageBusHandlers(handle =>
            {
               handle.BestEffortTevents.ForTevent(Handle<ICancellationTevent.WithCancellationWaitingHandler>());
               handle.ExactlyOnceTevents.ForTevent(HandleAsync<IHandlingOrderTevent.Unordered>());
               handle.ExactlyOnceTommands.ForTommand(HandleAsync<UnorderedTommand>());
            });
            endpoint.RegisterDeferredTessageBusHandlers(handle => handle.ForTommand(HandleAsync<DeferredStep>()));
         },
         Tueries = handle => handle.ForTuery(AnswerAsync<AddTuery>()),
         TypermediaTommands = handle => handle
            .ForTommand(AnswerAsync<TommandTheNavigatingEndpointServes>())
            .ForTommand(HandleAsync<ThrowingTommandTheNavigatingEndpointServes>()),
         BestEffortTevents = handle => handle.ForTevent(HandleAsync<ICancellationTevent.WithCancellationWaitingHandler>()),
         ExactlyOnceTevents = handle => handle.ForTevent(HandleAsync<IHandlingOrderTevent.WithOrderedHandler>()),
         ExactlyOnceTommands = handle => handle.ForTommand(HandleAsync<UnhandledTommand>()),
         DeferredTommands = handle => handle.ForTommand(HandleAsync<OrderedStep>())
      });

      Action<TTessage, First, Second, Third, Fourth, Fifth, Sixth, Seventh, Eighth, Ninth, Tenth, Eleventh, Twelfth, Thirteenth, Fourteenth> Handle<TTessage>() where TTessage : ITessage
         => (tessage, first, second, third, fourth, fifth, sixth, seventh, eighth, ninth, tenth, eleventh, twelfth, thirteenth, fourteenth) => Record(tessage, first, second, third, fourth, fifth, sixth, seventh, eighth, ninth, tenth, eleventh, twelfth, thirteenth, fourteenth);
      Func<TTessage, First, Second, Third, Fourth, Fifth, Sixth, Seventh, Eighth, Ninth, Tenth, Eleventh, Twelfth, Thirteenth, Fourteenth, NumberResource> Answer<TTessage>() where TTessage : ITessage
         => (tessage, first, second, third, fourth, fifth, sixth, seventh, eighth, ninth, tenth, eleventh, twelfth, thirteenth, fourteenth) => Record(tessage, first, second, third, fourth, fifth, sixth, seventh, eighth, ninth, tenth, eleventh, twelfth, thirteenth, fourteenth);
      Func<TTessage, First, Second, Third, Fourth, Fifth, Sixth, Seventh, Eighth, Ninth, Tenth, Eleventh, Twelfth, Thirteenth, Fourteenth, Task> HandleAsync<TTessage>() where TTessage : ITessage
         => (tessage, first, second, third, fourth, fifth, sixth, seventh, eighth, ninth, tenth, eleventh, twelfth, thirteenth, fourteenth) => RecordAsync(tessage, first, second, third, fourth, fifth, sixth, seventh, eighth, ninth, tenth, eleventh, twelfth, thirteenth, fourteenth);
      Func<TTessage, First, Second, Third, Fourth, Fifth, Sixth, Seventh, Eighth, Ninth, Tenth, Eleventh, Twelfth, Thirteenth, Fourteenth, Task<NumberResource>> AnswerAsync<TTessage>() where TTessage : ITessage
         => (tessage, first, second, third, fourth, fifth, sixth, seventh, eighth, ninth, tenth, eleventh, twelfth, thirteenth, fourteenth) => RecordAsync(tessage, first, second, third, fourth, fifth, sixth, seventh, eighth, ninth, tenth, eleventh, twelfth, thirteenth, fourteenth);
   }

   [PCT] public Task fifteen_dependencies_are_resolved_in_parameter_order()
   {
      return VerifyHandlersAsync(15, new HandlerEndpoint
      {
         RegisterOnBuilder = endpoint =>
         {
            endpoint.RegisterTypermediaHandlers(handle =>
            {
               handle.Tueries.ForTuery(AnswerAsync<AddTuery>());
               handle.Tommands.ForTommand(AnswerAsync<TommandTheNavigatingEndpointServes>())
                  .ForTommand(HandleAsync<ThrowingTommandTheNavigatingEndpointServes>());
            });
            endpoint.RegisterTessageBusHandlers(handle =>
            {
               handle.BestEffortTevents.ForTevent(HandleAsync<ICancellationTevent.WithCancellationWaitingHandler>());
               handle.ExactlyOnceTevents.ForTevent(HandleAsync<IHandlingOrderTevent.Unordered>());
               handle.ExactlyOnceTommands.ForTommand(HandleAsync<UnorderedTommand>());
            });
            endpoint.RegisterDeferredTessageBusHandlers(handle => handle.ForTommand(HandleAsync<DeferredStep>()));
         },
         Tueries = handle => handle.ForTuery(Answer<TheAnswerTuery>()),
         TypermediaTommands = handle => handle
            .ForTommand(Answer<RememberNumberTommand>())
            .ForTommand(Handle<RememberNumberWithoutAnsweringTommand>()),
         BestEffortTevents = handle => handle.ForTevent(Handle<ICancellationTevent.WithCancellationWaitingHandler>()),
         ExactlyOnceTevents = handle => handle.ForTevent(HandleAsync<IHandlingOrderTevent.WithOrderedHandler>()),
         ExactlyOnceTommands = handle => handle.ForTommand(HandleAsync<UnhandledTommand>()),
         DeferredTommands = handle => handle.ForTommand(HandleAsync<OrderedStep>())
      });

      Action<TTessage, First, Second, Third, Fourth, Fifth, Sixth, Seventh, Eighth, Ninth, Tenth, Eleventh, Twelfth, Thirteenth, Fourteenth, Fifteenth> Handle<TTessage>() where TTessage : ITessage
         => (tessage, first, second, third, fourth, fifth, sixth, seventh, eighth, ninth, tenth, eleventh, twelfth, thirteenth, fourteenth, fifteenth) => Record(tessage, first, second, third, fourth, fifth, sixth, seventh, eighth, ninth, tenth, eleventh, twelfth, thirteenth, fourteenth, fifteenth);
      Func<TTessage, First, Second, Third, Fourth, Fifth, Sixth, Seventh, Eighth, Ninth, Tenth, Eleventh, Twelfth, Thirteenth, Fourteenth, Fifteenth, NumberResource> Answer<TTessage>() where TTessage : ITessage
         => (tessage, first, second, third, fourth, fifth, sixth, seventh, eighth, ninth, tenth, eleventh, twelfth, thirteenth, fourteenth, fifteenth) => Record(tessage, first, second, third, fourth, fifth, sixth, seventh, eighth, ninth, tenth, eleventh, twelfth, thirteenth, fourteenth, fifteenth);
      Func<TTessage, First, Second, Third, Fourth, Fifth, Sixth, Seventh, Eighth, Ninth, Tenth, Eleventh, Twelfth, Thirteenth, Fourteenth, Fifteenth, Task> HandleAsync<TTessage>() where TTessage : ITessage
         => (tessage, first, second, third, fourth, fifth, sixth, seventh, eighth, ninth, tenth, eleventh, twelfth, thirteenth, fourteenth, fifteenth) => RecordAsync(tessage, first, second, third, fourth, fifth, sixth, seventh, eighth, ninth, tenth, eleventh, twelfth, thirteenth, fourteenth, fifteenth);
      Func<TTessage, First, Second, Third, Fourth, Fifth, Sixth, Seventh, Eighth, Ninth, Tenth, Eleventh, Twelfth, Thirteenth, Fourteenth, Fifteenth, Task<NumberResource>> AnswerAsync<TTessage>() where TTessage : ITessage
         => (tessage, first, second, third, fourth, fifth, sixth, seventh, eighth, ninth, tenth, eleventh, twelfth, thirteenth, fourteenth, fifteenth) => RecordAsync(tessage, first, second, third, fourth, fifth, sixth, seventh, eighth, ninth, tenth, eleventh, twelfth, thirteenth, fourteenth, fifteenth);
   }

   NumberResource Record(ITessage tessage, params object[] dependencies) => Record(tessage, false, dependencies);

   async Task<NumberResource> RecordAsync(ITessage tessage, params object[] dependencies)
   {
      await Task.Yield();
      return Record(tessage, true, dependencies);
   }

   NumberResource Record(ITessage tessage, bool asynchronous, object[] dependencies)
   {
      _invocations.Enqueue((tessage.GetType(), asynchronous, dependencies.Select(it => it.GetType()).ToArray()));
      return new NumberResource { Value = dependencies.Length + 1 };
   }

   async Task VerifyHandlersAsync(int dependencyCount, HandlerEndpoint declaration)
   {
      await using(var host = CurrentTestsEndpointHost.Create())
      {
         var endpoint = host.RegisterEndpoint(declaration);
         await host.StartAsync();

         var navigator = endpoint.ServiceLocator.Resolve<IRemotableTypermediaNavigator>();
         (await navigator.GetAsync(new TheAnswerTuery())).Value.Must().Be(dependencyCount + 1);
         (await navigator.GetAsync(new AddTuery())).Value.Must().Be(dependencyCount + 1);
         (await navigator.PostAsync(RememberNumberTommand.Create(1))).Value.Must().Be(dependencyCount + 1);
         (await navigator.PostAsync(TommandTheNavigatingEndpointServes.Create(1))).Value.Must().Be(dependencyCount + 1);
         await navigator.PostAsync(RememberNumberWithoutAnsweringTommand.Create(1));
         await navigator.PostAsync(new ThrowingTommandTheNavigatingEndpointServes());

         var publisher = endpoint.ServiceLocator.Resolve<IIndependentTeventPublisher>();
         await publisher.PublishAsync(new CancellationWaitingTevent());
         await publisher.PublishAsync(new UnorderedTevent());
         await publisher.PublishAsync(new TeventWithOrderedHandler());
         var sender = endpoint.ServiceLocator.Resolve<IIndependentTommandSender>();
         await sender.SendAsync(new UnorderedTommand());
         await sender.SendAsync(new UnhandledTommand());
         await sender.SendAsync(new DeferredStep());
         await sender.SendAsync(new OrderedStep());
      }

      _invocations.Count.Must().Be(14);
      Expect<TheAnswerTuery>(false);
      Expect<AddTuery>(true);
      Expect<RememberNumberTommand>(false);
      Expect<TommandTheNavigatingEndpointServes>(true);
      Expect<RememberNumberWithoutAnsweringTommand>(false);
      Expect<ThrowingTommandTheNavigatingEndpointServes>(true);
      Expect<CancellationWaitingTevent>(false);
      Expect<CancellationWaitingTevent>(true);
      Expect<UnorderedTevent>(true);
      Expect<TeventWithOrderedHandler>(true);
      Expect<UnorderedTommand>(true);
      Expect<UnhandledTommand>(true);
      Expect<DeferredStep>(true);
      Expect<OrderedStep>(true);

      void Expect<TTessage>(bool asynchronous) =>
         _invocations.Single(it => it.Tessage == typeof(TTessage) && it.Asynchronous == asynchronous)
                     .Dependencies.Must().SequenceEqual(DependencyTypes.Take(dependencyCount));
   }

   sealed class HandlerEndpoint : ExactlyOnceEndpointDeclaration<HandlerEndpoint>, IEndpointIdentity
   {
      public static string Name => "HandlerDependencies";
      public static EndpointId Id => new(Guid.Parse("adccc7d6-5846-415b-8543-f2b4d993bb2f"));

      public required Action<ExactlyOnceEndpointBuilder> RegisterOnBuilder { get; init; }
      public required Action<ITueryHandlerRegistrar> Tueries { get; init; }
      public required Action<ITypermediaTommandHandlerRegistrar> TypermediaTommands { get; init; }
      public required Action<IBestEffortTeventHandlerRegistrar> BestEffortTevents { get; init; }
      public required Action<IExactlyOnceTeventHandlerRegistrar> ExactlyOnceTevents { get; init; }
      public required Action<IExactlyOnceTommandHandlerRegistrar> ExactlyOnceTommands { get; init; }
      public required Action<IDeferredTommandHandlerRegistrar> DeferredTommands { get; init; }

      protected override void Declare(ExactlyOnceEndpointBuilder endpoint) => RegisterOnBuilder(endpoint);
      protected override void RegisterTueryHandlers(ITueryHandlerRegistrar handle) => Tueries(handle);
      protected override void RegisterTypermediaTommandHandlers(ITypermediaTommandHandlerRegistrar handle) => TypermediaTommands(handle);
      protected override void RegisterBestEffortTeventHandlers(IBestEffortTeventHandlerRegistrar handle) => BestEffortTevents(handle);
      protected override void RegisterExactlyOnceTeventHandlers(IExactlyOnceTeventHandlerRegistrar handle) => ExactlyOnceTevents(handle);
      protected override void RegisterExactlyOnceTommandHandlers(IExactlyOnceTommandHandlerRegistrar handle) => ExactlyOnceTommands(handle);
      protected override void RegisterDeferredTommandHandlers(IDeferredTommandHandlerRegistrar handle) => DeferredTommands(handle);

      protected override void RegisterComponents(IComponentRegistrar registrar)
      {
         registrar.RequireTessagingSpecificationTypeMappings();
         RegisterScoped<First>();
         RegisterScoped<Second>();
         RegisterScoped<Third>();
         RegisterScoped<Fourth>();
         RegisterScoped<Fifth>();
         RegisterScoped<Sixth>();
         RegisterScoped<Seventh>();
         RegisterScoped<Eighth>();
         RegisterScoped<Ninth>();
         RegisterScoped<Tenth>();
         RegisterScoped<Eleventh>();
         RegisterScoped<Twelfth>();
         RegisterScoped<Thirteenth>();
         RegisterScoped<Fourteenth>();
         RegisterScoped<Fifteenth>();

         void RegisterScoped<TDependency>() where TDependency : class, new() =>
            registrar.Register(Scoped.For<TDependency>().CreatedBy(() => new TDependency()));
      }
   }

   static readonly Type[] DependencyTypes = [typeof(First), typeof(Second), typeof(Third), typeof(Fourth), typeof(Fifth), typeof(Sixth), typeof(Seventh), typeof(Eighth), typeof(Ninth), typeof(Tenth), typeof(Eleventh), typeof(Twelfth), typeof(Thirteenth), typeof(Fourteenth), typeof(Fifteenth)];

   sealed class First;
   sealed class Second;
   sealed class Third;
   sealed class Fourth;
   sealed class Fifth;
   sealed class Sixth;
   sealed class Seventh;
   sealed class Eighth;
   sealed class Ninth;
   sealed class Tenth;
   sealed class Eleventh;
   sealed class Twelfth;
   sealed class Thirteenth;
   sealed class Fourteenth;
   sealed class Fifteenth;
}
