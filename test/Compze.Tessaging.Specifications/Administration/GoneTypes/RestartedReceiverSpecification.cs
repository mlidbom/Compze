using System.Threading.Channels;
using Compze.Contracts;
using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.Internals.Testing;
using Compze.Tessaging.Administration;
using Compze.Tessaging.Endpoints;
using Compze.Tessaging.Endpoints.ExactlyOnce;
using Compze.Tessaging.Hosting.Testing;
using Compze.Tessaging.Specifications.ExactlyOnce;
using Compze.Tessaging.TessageBus;
using Compze.Tessaging.TessageTypes;
using Compze.Tests.AbstractionsOnlyTapi;
using Compze.Tests.Infrastructure;
using Compze.Tests.Infrastructure.Matrix;
using Compze.TypeIdentifiers;
using Compze.TypeIdentifiers.DependencyInjection;
using Compze.Underscore;
using Compze.UnitOfWork;

namespace Compze.Tessaging.Specifications.Administration.GoneTypes;

using BookArchive = Library.ArchiveTommand<Dictionary<string, Dictionary<string, Dictionary<string, Dictionary<string, Dictionary<string, List<Library.Book>[]>>>>>>;

///<summary>A Receiver that a specification starts, stops and starts again on the same database, with the tessage types its code has at each<br/>
/// start: a type it doesn't map is gone from its code. Its handlers fail until <see cref="HandlingSucceeds"/>, and it marks a<br/>
/// tessage failed at its first failed handling attempt, unless the specification gives it another <see cref="RetryPolicy"/>.</summary>
public abstract class RestartedReceiverSpecification : UniversalTestBase
{
   static readonly TimeSpan Timeout = TimeSpan.FromSeconds(30);

   readonly IDependencyInjectionContainer _rootContainer = TestEnv.DIContainer.CreateTestingContainerBuilder()
                                                                 ._mutate(it => it.Registrar.RegisterMatrixDbPoolIfNeeded())
                                                                 .Build();
   readonly Channel<ITessageMarkedFailed> _marks = Channel.CreateUnbounded<ITessageMarkedFailed>();
   readonly Channel<TessageId> _handled = Channel.CreateUnbounded<TessageId>();
   readonly Channel<TessageId> _failedHandlingAttempts = Channel.CreateUnbounded<TessageId>();
   IDependencyInjectionContainer? _remappedRootContainer;
   TestingEndpointHost? _host;
   ExactlyOnceEndpoint? _sender;
   ExactlyOnceEndpoint? _receiver;

   ///<summary>The assemblies whose tessage types the Receiver's code has.</summary>
   [Flags]
   protected enum AvailableTypes
   {
      ///<summary>The tessage types of this specification assembly.</summary>
      Specifications = 1,

      ///<summary>The tessage types of Compze.Tests.AbstractionsOnlyTapi.</summary>
      Tapi = 2,
      All = Specifications | Tapi
   }

   protected ExactlyOnceEndpoint Receiver => _receiver._assert().NotNull();
   protected IAdministrationNavigator Administration => Receiver.ServiceLocator.Resolve<ITessagingAdministration>().Navigator;

   ///<summary>Whether the Receiver's handlers succeed, rather than throw.</summary>
   protected bool HandlingSucceeds { get; set; }

   protected virtual RetryPolicy ReceiversRetryPolicy => RetryPolicy.GiveUpAfter(TimeSpan.Zero);

   ///<summary>Starts the Receiver with every type, beside a Sender that has discovered it.</summary>
   protected async Task StartWithSenderAsync()
   {
      _host = MatrixEndpointHost.Create(_rootContainer);
      _receiver = _host.RegisterEndpoint(new ReceiverDeclaration(this, AvailableTypes.All));
      _sender = _host.RegisterEndpoint(new SenderDeclaration());
      await _host.StartAsync();
      await _host.AwaitEndpointsHaveDiscoveredEachOtherAsync();
   }

   ///<summary>Stops the Receiver, if it runs, and starts it again with <paramref name="types"/>.</summary>
   protected Task RestartReceiverAsync(AvailableTypes types) => RestartReceiverAsync(types, _rootContainer);

   ///<summary>Stops the Receiver, if it runs, and starts it again with every type, mapped by <paramref name="typeMap"/>.</summary>
   protected async Task RestartReceiverAsync(ITypeMap typeMap)
   {
      var builder = _rootContainer.CreateCloneContainerBuilder();
      builder.Registrar.Register(Singleton.For<ITypeMap>().Instance(typeMap));
      _remappedRootContainer = builder.Build();
      await RestartReceiverAsync(AvailableTypes.All, _remappedRootContainer);
   }

   async Task RestartReceiverAsync(AvailableTypes types, IDependencyInjectionContainer rootContainer)
   {
      await DisposeHostAsync();
      _host = MatrixEndpointHost.Create(rootContainer);
      _receiver = _host.RegisterEndpoint(new ReceiverDeclaration(this, types));
      await _host.StartAsync();
   }

   protected async Task SendAsync(IExactlyOnceTommand tommand) => await _sender!.ServiceLocator.Resolve<IIndependentTommandSender>().SendAsync(tommand);
   protected async Task PublishAsync(ITevent tevent) => await _sender!.ServiceLocator.Resolve<IIndependentTeventPublisher>().PublishAsync(tevent);

   ///<summary>Awaits the Receiver observing its next mark of a tessage that a handler has just failed, and declares the failure expected to the host.</summary>
   protected async Task<ITessageMarkedFailed> NextNewMarkAsync()
   {
      await _host!.AwaitHandlingFailureAsync<ITessage>(Timeout);
      return await NextMarkAsync();
   }

   ///<summary>The next mark the Receiver observes. Throws what the Receiver stopped on, if it stops instead.</summary>
   protected Task<ITessageMarkedFailed> NextMarkAsync() => NextAsync(_marks);

   ///<summary>The next tessage the Receiver handles. Throws what the Receiver stopped on, if it stops instead.</summary>
   protected Task<TessageId> NextHandledAsync() => NextAsync(_handled);

   ///<summary>The tessage of the Receiver's next failed handling attempt. Throws what the Receiver stopped on, if it stops instead.</summary>
   protected Task<TessageId> NextFailedHandlingAttemptAsync() => NextAsync(_failedHandlingAttempts);

   async Task<T> NextAsync<T>(Channel<T> channel)
   {
      var next = channel.Reader.ReadAsync().AsTask();
      await await Task.WhenAny(next, Receiver.Stopped).WaitAsync(Timeout);
      return await next;
   }

   protected async Task<IReadOnlyList<FailedTessageResource>> ListFailedTessagesAsync() => (await Administration.GetAsync(EndpointAdministration.FailedTessages)).FailedTessages;

   protected async Task DisposeHostAsync()
   {
      if(_host is not {} host) return;
      _host = null;
      await host.DisposeWithoutAwaitingTessagesInFlightAsync();
   }

   protected override async Task DisposeAsyncInternal()
   {
      try
      {
         await DisposeHostAsync();
      }
      finally
      {
         if(_remappedRootContainer != null) await _remappedRootContainer.DisposeAsync();
         await _rootContainer.DisposeAsync();
      }
   }

   Task HandleAsync(TessageId tessageId)
   {
      if(!HandlingSucceeds) throw new IntentionalHandlerFailureException(1, 1);
      _handled.Writer.TryWrite(tessageId);
      return Task.CompletedTask;
   }

   sealed class SenderDeclaration : ExactlyOnceEndpointDeclaration<SenderDeclaration>, IEndpointIdentity
   {
      public static string Name => "Sender";
      public static EndpointId Id { get; } = new(Guid.Parse("a35b3c5e-9a05-4cc4-b2f5-2f1d9f0be2a7"));

      protected override void RegisterComponents(IComponentRegistrar registrar) => registrar.RequireTessagingSpecificationTypeMappings()
                                                                                            .RequireMappedTypesFromAssemblyContaining<GuestArrived>();
   }

   sealed class ReceiverDeclaration : ExactlyOnceEndpointDeclaration<ReceiverDeclaration>, IEndpointIdentity
   {
      public static string Name => "Receiver";
      public static EndpointId Id { get; } = new(Guid.Parse("cf0c1a83-5c0f-4c0e-8a51-6d2f0c5b7e94"));

      readonly RestartedReceiverSpecification _specification;
      readonly AvailableTypes _types;

      internal ReceiverDeclaration(RestartedReceiverSpecification specification, AvailableTypes types)
      {
         _specification = specification;
         _types = types;
      }

      protected override RetryPolicy RetryPolicy => _specification.ReceiversRetryPolicy;

      protected override void RegisterComponents(IComponentRegistrar registrar)
      {
         if(_types.HasFlag(AvailableTypes.Specifications)) registrar.RequireTessagingSpecificationTypeMappings();
         if(_types.HasFlag(AvailableTypes.Tapi)) registrar.RequireMappedTypesFromAssemblyContaining<GuestArrived>();
      }

      protected override void RegisterExactlyOnceTommandHandlers(IExactlyOnceTommandHandlerRegistrar handle)
      {
         if(!_types.HasFlag(AvailableTypes.Specifications)) return;
         handle.ForTommand((NumberedExactlyOnceTommand it, IUnitOfWorkResolver _) => _specification.HandleAsync(it.Id))
               .ForTommand((BookArchive it, IUnitOfWorkResolver _) => _specification.HandleAsync(it.Id));
      }

      protected override void RegisterExactlyOnceTeventHandlers(IExactlyOnceTeventHandlerRegistrar handle) =>
         handle.ForTevent((IExactlyOnceTevent it, IUnitOfWorkResolver _) => _specification.HandleAsync(it.Id));

      protected override void ObserveAdministrationTevents(IAdministrationTeventObservationRegistrar observe) => observe
         .ForTevent((ITessageMarkedFailed marked, IScopeResolver _) =>
          {
             _specification._marks.Writer.TryWrite(marked);
             return Task.CompletedTask;
          })
         .ForTevent((ITessageHandlingAttemptFailed attempt, IScopeResolver _) =>
          {
             _specification._failedHandlingAttempts.Writer.TryWrite(attempt.TessageId);
             return Task.CompletedTask;
          });
   }
}
