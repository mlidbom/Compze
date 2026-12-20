using Compze.Tessaging.Typermedia.Client;
using System.Collections.Concurrent;
using Compze.DependencyInjection;
using Compze.Tests.Infrastructure.Matrix;
using Compze.Internals.Testing;
using Compze.Tessaging.Hosting.Testing;
using Compze.DependencyInjection.Abstractions;
using Compze.Internals.SystemBX.LinqBX;
using Compze.Tessaging.TessageBus;
using Compze.Tessaging.Endpoints.ExactlyOnce;
using Compze.Tests.Infrastructure;
using Compze.Underscore;
using Compze.Threading;
using Compze.Threading.Testing;
using Compze.Tessaging.Typermedia;
using Compze.UnitOfWork;

// ReSharper disable ClassNeverInstantiated.Global

#pragma warning disable IDE1006 //Reviewed OK: Test Naming Styles
#pragma warning disable CA1724  // Type names should not match namespaces

namespace Compze.Tests.Common.Tessaging.Given_a_backend_endpoint_with_a_tommand_tevent_and_tuery_handler;

public abstract partial class EndpointHostTestBase : UniversalTestBase
{
   static readonly WaitTimeout _timeout = WaitTimeout.Seconds(30);

   protected TestingEndpointHost Host { get; private set; } = null!;
   public IThreadGate BackendExactlyOnceTommandHandlerThreadGate { get; }
   public IThreadGate RemoteExactlyOnceTommandHandlerThreadGate { get; }
   public IThreadGate RemoteSuccessorTommandHandlerThreadGate { get; }
   public IThreadGate TommandHandlerWithResultThreadGate { get; }
   public IThreadGate MyCreateTaggregateTommandHandlerThreadGate { get; }
   public IThreadGate MyUpdateTaggregateTommandHandlerThreadGate { get; }
   public IThreadGate MyRemoteTaggregateTeventHandlerThreadGate { get; }
   public IThreadGate MyRemotePublisherConsciousTeventHandlerThreadGate { get; }
   public IThreadGate MyLocalTaggregateTeventHandlerThreadGate { get; }
   public IThreadGate MyBestEffortTeventLocalHandlerThreadGate { get; }
   public IThreadGate MyBestEffortTeventRemoteHandlerThreadGate { get; }
   public IThreadGate MyTaggregateTeventBackendObserverThreadGate { get; }
   public IThreadGate MyTaggregateTeventRemoteObserverThreadGate { get; }
   public IThreadGate MyBestEffortTeventRemoteObserverThreadGate { get; }
   public IThreadGate MyExactlyOnceTeventLocalHandlerThreadGate { get; }
   public IThreadGate MyExactlyOnceTeventRemoteHandlerThreadGate { get; }
   public IThreadGate MyExactlyOnceTeventBackendObserverThreadGate { get; }
   public IThreadGate TueryHandlerThreadGate { get; }

   ///<summary>Every <see cref="IMyPriceTevent.Quoted"/> the Remote endpoint's handler has received, in handling order — best-effort delivery promises in-order arrival within a connected session.</summary>
   protected ConcurrentQueue<IMyPriceTevent.Quoted> RemotelyReceivedBestEffortTevents { get; } = new();

   IReadOnlyList<IThreadGate> AllGates  { get; }

   protected ExactlyOnceEndpoint BackendEndpoint { get; private set; } = null!;
   TypermediaClient Client { get; set; } = null!;
   protected IRemotableTypermediaNavigator Navigator => Client.Navigator;
   protected ExactlyOnceEndpoint RemoteEndpoint { get; private set; } = null!;
   IDependencyInjectionContainer? _rootContainer;

   protected EndpointHostTestBase()
   {

      AllGates =
      [
         BackendExactlyOnceTommandHandlerThreadGate = IThreadGate.NewOpen(_timeout, nameof(BackendExactlyOnceTommandHandlerThreadGate)),
         RemoteExactlyOnceTommandHandlerThreadGate = IThreadGate.NewOpen(_timeout, nameof(RemoteExactlyOnceTommandHandlerThreadGate)),
         RemoteSuccessorTommandHandlerThreadGate = IThreadGate.NewOpen(_timeout, nameof(RemoteSuccessorTommandHandlerThreadGate)),
         TommandHandlerWithResultThreadGate = IThreadGate.NewOpen(_timeout, nameof(TommandHandlerWithResultThreadGate)),
         MyCreateTaggregateTommandHandlerThreadGate = IThreadGate.NewOpen(_timeout, nameof(MyCreateTaggregateTommandHandlerThreadGate)),
         MyUpdateTaggregateTommandHandlerThreadGate = IThreadGate.NewOpen(_timeout, nameof(MyUpdateTaggregateTommandHandlerThreadGate)),
         MyRemoteTaggregateTeventHandlerThreadGate = IThreadGate.NewOpen(_timeout, nameof(MyRemoteTaggregateTeventHandlerThreadGate)),
         MyRemotePublisherConsciousTeventHandlerThreadGate = IThreadGate.NewOpen(_timeout, nameof(MyRemotePublisherConsciousTeventHandlerThreadGate)),
         MyLocalTaggregateTeventHandlerThreadGate = IThreadGate.NewOpen(_timeout, nameof(MyLocalTaggregateTeventHandlerThreadGate)),
         MyBestEffortTeventLocalHandlerThreadGate = IThreadGate.NewOpen(_timeout, nameof(MyBestEffortTeventLocalHandlerThreadGate)),
         MyBestEffortTeventRemoteHandlerThreadGate = IThreadGate.NewOpen(_timeout, nameof(MyBestEffortTeventRemoteHandlerThreadGate)),
         MyTaggregateTeventBackendObserverThreadGate = IThreadGate.NewOpen(_timeout, nameof(MyTaggregateTeventBackendObserverThreadGate)),
         MyTaggregateTeventRemoteObserverThreadGate = IThreadGate.NewOpen(_timeout, nameof(MyTaggregateTeventRemoteObserverThreadGate)),
         MyBestEffortTeventRemoteObserverThreadGate = IThreadGate.NewOpen(_timeout, nameof(MyBestEffortTeventRemoteObserverThreadGate)),
         MyExactlyOnceTeventLocalHandlerThreadGate = IThreadGate.NewOpen(_timeout, nameof(MyExactlyOnceTeventLocalHandlerThreadGate)),
         MyExactlyOnceTeventRemoteHandlerThreadGate = IThreadGate.NewOpen(_timeout, nameof(MyExactlyOnceTeventRemoteHandlerThreadGate)),
         MyExactlyOnceTeventBackendObserverThreadGate = IThreadGate.NewOpen(_timeout, nameof(MyExactlyOnceTeventBackendObserverThreadGate)),
         TueryHandlerThreadGate = IThreadGate.NewOpen(_timeout, nameof(TueryHandlerThreadGate))
      ];
   }

   protected override async Task InitializeAsyncInternal() => await StartHostAsync();

   protected override async Task DisposeAsyncInternal()
   {
      OpenGates();
      await Client.DisposeAsync();
      await Host.DisposeAsync();
      if(_rootContainer != null)
      {
         await _rootContainer.DisposeAsync();
         _rootContainer = null;
      }
   }

   static IContainerBuilder CreateRootBuilder() =>
      TestEnv.DIContainer.CreateTestingContainerBuilder()
             ._mutate(it => it.Registrar.CurrentTestsDbPoolIfNotCloneContainer());

   void CreateHostAndRegisterBackendEndpoint()
   {
      _rootContainer ??= CreateRootBuilder().Build();
      Host = CurrentTestsEndpointHost.Create(_rootContainer);
      BackendEndpoint = Host.RegisterEndpoint(new BackendEndpointDeclaration(this));
   }

   void RegisterRemoteEndpoint(bool registerTommandHandler = true, bool subscribeToTevents = true) =>
      RemoteEndpoint = Host.RegisterEndpoint(new RemoteEndpointDeclaration(this, registerTommandHandler, subscribeToTevents));

   protected async Task StartHostAsync()
   {
      CreateHostAndRegisterBackendEndpoint();
      RegisterRemoteEndpoint();
      await StartHostAndConnectClientAsync();
   }

   ///<summary>Starts a host containing only the Backend endpoint — the Remote endpoint is down. An endpoint retains its identity<br/>
   /// and database across host rebuilds (see <see cref="BackendEndpointDeclaration"/>), so pairing this with <see cref="StartHostAsync"/><br/>
   /// scripts the Remote endpoint's downtime: rebuild the host without it, later rebuild it back in.</summary>
   protected async Task StartBackendOnlyHostAsync()
   {
      CreateHostAndRegisterBackendEndpoint();
      RemoteEndpoint = null!; //There is no Remote endpoint in this host: access must fail immediately so it cannot return the previous host's disposed instance.
      await StartHostAndConnectClientAsync();
   }

   ///<summary>Starts a host in which the Remote endpoint returns with a reduced advertisement: it no longer handles<br/>
   /// <see cref="RemoteExactlyOnceTommand"/>, while every tevent subscription remains — the deployment<br/>
   /// where a handler was removed from an endpoint that retains its identity (see the advertisement lifecycle in<br/>
   /// <c>src/Compze.Tessaging/dev_docs/peers.md</c>).</summary>
   protected async Task StartHostWithoutRemoteTommandHandlerAsync()
   {
      CreateHostAndRegisterBackendEndpoint();
      RegisterRemoteEndpoint(registerTommandHandler: false);
      await StartHostAndConnectClientAsync();
   }

   ///<summary>The mirror of <see cref="StartHostWithoutRemoteTommandHandlerAsync"/>: the Remote<br/>
   /// endpoint returns without tevent subscriptions. Its advertisement lists only the tommand handler — the<br/>
   /// deployment where an endpoint retaining its identity stopped subscribing.</summary>
   protected async Task StartHostWithoutRemoteTeventSubscriptionsAsync()
   {
      CreateHostAndRegisterBackendEndpoint();
      RegisterRemoteEndpoint(subscribeToTevents: false);
      await StartHostAndConnectClientAsync();
   }

   ///<summary>Starts a host containing the Backend endpoint and a successor to the Remote endpoint: a NEW endpoint identity<br/>
   /// (<see cref="RemoteSuccessorEndpointDeclaration"/>) whose advertisement handles <see cref="RemoteExactlyOnceTommand"/> —<br/>
   /// the blue/green replacement shape: the predecessor retired, and a different endpoint advertises the same tommand type.</summary>
   protected async Task StartHostWithBackendAndRemoteSuccessorAsync()
   {
      CreateHostAndRegisterBackendEndpoint();
      RemoteEndpoint = null!; //There is no Remote endpoint in this host either: the successor replaces it under its own, new identity.
      Host.RegisterEndpoint(new RemoteSuccessorEndpointDeclaration(this));
      await StartHostAndConnectClientAsync();
   }

   async Task StartHostAndConnectClientAsync()
   {
      await Host.StartAsync();
      //Wait for mutual discovery before checking subscriptions and known peers or sending a tommand
      //with the deliberately short handler availability timeout.
      await Host.AwaitEndpointsHaveDiscoveredEachOtherAsync();
      Client = await CurrentTestsTypermediaClient.ConnectToAsync(BackendEndpoint.Address!, registrar => registrar.RequireCommonTestTypeMappings());
   }

   protected void CloseGates() => AllGates.ForEach(gate => gate.Close());

   protected void OpenGates() => AllGates.ForEach(gate => gate.Open());

   protected void PublishBackendBestEffortTeventInTransaction(int sequenceNumber) =>
      BackendEndpoint.ServiceLocator.Resolve<IScopeFactory>().ExecuteUnitOfWork(unitOfWork =>
         unitOfWork.Resolve<IUnitOfWorkTeventPublisher>().Publish(new MyBestEffortTevent { SequenceNumber = sequenceNumber }));
}
