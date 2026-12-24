using Compze.Internals.Contracts;
using Compze.DbPool;
using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.Internals.Testing;
using Compze.Internals.Testing.Utilities.Awaiting;
using Compze.Must;
using Compze.Tessaging.Endpoints;
using Compze.Tessaging.Endpoints.ExactlyOnce;
using Compze.Tessaging.Specifications.Administration.GoneTypes;
using Compze.Tessaging.Specifications.BestEffort;
using Compze.Tessaging.Specifications.Typermedia;
using Compze.Tessaging.TessageBus;
using Compze.Tessaging.TessageTypes;
using Compze.Tests.AbstractionsOnlyTapi;
using Compze.Tests.Infrastructure;
using Compze.Tests.Infrastructure.Clock;
using Compze.Tests.Infrastructure.Matrix;
using Compze.Tests.Infrastructure.Sql;
using Compze.TypeIdentifiers;
using Compze.Underscore;
using Compze.UnitOfWork;
using GreetingTuery = Compze.Tests.AbstractionsOnlyTapi.GreetingTuery;

namespace Compze.Tessaging.Specifications.ExactlyOnce.RequiredPeers;

///<summary>A Shop that publishes exactly-once tevents, and two peers, <see cref="Billing"/> and <see cref="Shipping"/>, that it may require.<br/>
/// The specification starts each of the three when it wants to, stops and starts them again on the databases they had, and decides when the<br/>
/// Shop discovers a peer: at each start, the Shop has discovered none.</summary>
public abstract partial class RequiredPeerSpecification : UniversalTestBase
{
   static readonly TimeSpan Timeout = TimeSpan.FromSeconds(30);

   ///<summary>Holds the DbPool, so that an endpoint started again reserves the database it had.</summary>
   readonly IDependencyInjectionContainer _rootContainer = TestEnv.DIContainer.CreateTestingContainerBuilder()
                                                                  ._mutate(it => it.Registrar.RegisterMatrixDbPoolIfNeeded())
                                                                  .Build();

   readonly RunningFakeTimeProvider _shopsClock = new();
   ControlledEndpointDiscovery? _discovery;
   ExactlyOnceEndpoint? _shop;

   protected RequiredPeerSpecification()
   {
      Billing = new Peer(BillingDeclaration.Id, typeof(GreetingTuery), peer => new BillingDeclaration(peer), _rootContainer);
      Shipping = new Peer(ShippingDeclaration.Id, typeof(AddTuery), peer => new ShippingDeclaration(peer), _rootContainer);
   }

   protected Peer Billing { get; }
   protected Peer Shipping { get; }

   ///<summary>What each build of the Shop declares beside what it requires.</summary>
   protected virtual void DeclareShop(ExactlyOnceEndpointBuilder shop) {}

   protected ExactlyOnceEndpoint Shop => _shop._assert().NotNull();
   protected IReservedDatabase ShopsDatabase => _rootContainer.RootResolver.Resolve<IDbPool>().GetDatabase(ShopDeclaration.Id.ToString());

   ///<summary>Stops the Shop, if it runs, and starts a build of it that requires <paramref name="requiredPeers"/>.</summary>
   protected Task StartShopAsync(params IReadOnlyList<Peer> requiredPeers) => StartShopAsync(AvailableTypes.All, requiredPeers);

   ///<summary>As <see cref="StartShopAsync(IReadOnlyList{Peer})"/>, of a build that has only <paramref name="types"/>.</summary>
   protected Task StartShopAsync(AvailableTypes types, params IReadOnlyList<Peer> requiredPeers) => StartShopAsync(types, _rootContainer.CreateCloneContainerBuilder(), requiredPeers);

   ///<summary>As <see cref="StartShopAsync(IReadOnlyList{Peer})"/>, of a build that maps its types with <paramref name="typeMap"/>.</summary>
   protected Task StartShopAsync(ITypeMap typeMap, params IReadOnlyList<Peer> requiredPeers) =>
      StartShopAsync(AvailableTypes.All, _rootContainer.CreateCloneContainerBuilder()._mutate(it => it.Registrar.Register(Singleton.For<ITypeMap>().Instance(typeMap))), requiredPeers);

   async Task StartShopAsync(AvailableTypes types, IContainerBuilder containerBuilder, IReadOnlyList<Peer> requiredPeers)
   {
      await StopShopAsync();
      _discovery = new ControlledEndpointDiscovery();
      _shop = new ShopDeclaration(types, _shopsClock, [..requiredPeers.Select(it => it.Id)], DeclareShop).Build(containerBuilder, new DiscoveryEnvironment(_discovery));
      await _shop.StartAsync();
   }

   protected async Task StopShopAsync()
   {
      if(_shop != null) await _shop.DisposeAsync();
      _shop = null;
      _discovery?.Dispose();
      _discovery = null;
   }

   ///<summary>Has the Shop discover <paramref name="peers"/>, and lose any other that it had discovered. Completes once the Shop has connected<br/>
   /// to each.</summary>
   protected Task DiscoverAsync(params Peer[] peers) => _discovery._assert().NotNull().DiscoverAsync(Shop, [..peers.Select(it => it.AsDiscovered())]);

   ///<summary>Has the Shop come upon <paramref name="peer"/>, without awaiting what becomes of that.</summary>
   protected void Announce(Peer peer)
   {
      var discovered = peer.AsDiscovered();
      _discovery._assert().NotNull().Registry.AnnounceEndpointAddress(discovered.Id, discovered.Address);
   }

   ///<summary>Has the Shop <paramref name="act"/> while its database fails the first command whose SQL text <paramref name="matches"/>, and awaits the<br/>
   /// Shop stopping on that. What the database then stores is what it would store had the Shop's process crashed there.</summary>
   protected async Task StopOnDatabaseFailureAsync(Func<string, bool> matches, Func<Task> act)
   {
      using var failure = InjectedDatabaseCommandFailure.FailNextCommand(ShopsDatabase, matches);
      await act();
      await failure.Injected.WaitAsync(Timeout);
      await Shop.Stopped.WaitAsync(Timeout).ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
      Shop.Stopped.IsFaulted.Must().BeTrue();
   }

   ///<summary>Has the Shop publish <paramref name="tevents"/>, each in a unit of work of its own.</summary>
   protected async Task PublishAsync(params ITevent[] tevents)
   {
      foreach(var tevent in tevents) await Shop.ServiceLocator.Resolve<IIndependentTeventPublisher>().PublishAsync(tevent);
   }

   ///<summary>Has the Shop publish <paramref name="tevents"/>, all in one unit of work.</summary>
   protected async Task PublishInOneUnitOfWorkAsync(params IReadOnlyList<ITevent> tevents) =>
      await Shop.ServiceLocator.Resolve<IScopeFactory>().ExecuteUnitOfWorkAsync(async unitOfWork =>
      {
         foreach(var tevent in tevents) await unitOfWork.Resolve<IUnitOfWorkTeventPublisher>().PublishAsync(tevent);
      });

   protected async Task SendAsync(IExactlyOnceTommand tommand) => await Shop.ServiceLocator.Resolve<IIndependentTommandSender>().SendAsync(tommand);

   ///<summary>Awaits the Shop's outbox having given everything that is stored for <paramref name="peer"/> its number in the delivery stream to it. A held<br/>
   /// tevent that is deleted before that takes no number, so a specification that names numbers awaits it first.</summary>
   protected Task AwaitNumberedAsync(Peer peer) => ShopsDatabase.PollAwaitAsync(it => it.ReadDeliveriesTo(peer.Id).All(delivery => char.IsAsciiDigit(delivery[0])));

   ///<summary>Awaits the Shop's outbox being cleaned up until it stores <paramref name="expected"/> for <paramref name="peer"/>: see<br/>
   /// <see cref="StoredDeliveries"/>.</summary>
   protected Task AwaitCleanupLeavingAsync(Peer peer, params IReadOnlyList<string> expected) => ShopsDatabase.AwaitCleanupLeavingAsync(peer.Id, _shopsClock, expected);

   protected static NumberedExactlyOnceTevent Number(int number) => new(number);

   ///<summary>A best-effort tevent. The others here are exactly-once.</summary>
   protected static CountedPublication Count(int number) => new() { Number = number };

   protected static GuestArrived Arrival(string name) => new() { Name = name };
   protected static GuestLeft Departure(string name) => new() { Name = name };

   protected override async Task DisposeAsyncInternal()
   {
      try
      {
         await StopShopAsync();
         await Billing.StopAsync();
         await Shipping.StopAsync();
      }
      finally
      {
         await _rootContainer.DisposeAsync();
         _shopsClock.Dispose();
      }
   }

   sealed class ShopDeclaration(AvailableTypes types, TimeProvider clock, IReadOnlyList<EndpointId> requiredPeers, Action<ExactlyOnceEndpointBuilder> declareTheRest) : ExactlyOnceEndpointDeclaration<ShopDeclaration>, IEndpointIdentity
   {
      public static string Name => "Shop";
      public static EndpointId Id { get; } = new(Guid.Parse("0f3b7a9d-5c42-4e1b-8d76-2a9c4f1e6b03"));

      readonly AvailableTypes _types = types;
      readonly TimeProvider _clock = clock;
      readonly Action<ExactlyOnceEndpointBuilder> _declareTheRest = declareTheRest;

      protected override IReadOnlyList<EndpointId> RequiredPeers { get; } = requiredPeers;
      protected override void Declare(ExactlyOnceEndpointBuilder endpoint) => _declareTheRest(endpoint);

      protected override void RegisterComponents(IComponentRegistrar registrar)
      {
         registrar.RequireMappingsOf(_types);
         registrar.Register(Singleton.For<TimeProvider>().Instance(_clock));
      }
   }
}
