using System.Threading.Channels;
using System.Transactions;
using Compze.Internals.Contracts;
using Compze.DependencyInjection.Abstractions;
using Compze.Internals.TransactionsBX;
using Compze.Tessaging.Endpoints;
using Compze.Tessaging.Endpoints.ExactlyOnce;
using Compze.Tessaging.Specifications.Administration.GoneTypes;
using Compze.Tessaging.Specifications.BestEffort;
using Compze.Tessaging.Specifications.Typermedia;
using Compze.Tessaging.TessageBus;
using Compze.Tessaging.Typermedia;
using Compze.Tests.AbstractionsOnlyTapi;
using Compze.UnitOfWork;
using Greeting = Compze.Tests.AbstractionsOnlyTapi.Greeting;
using GreetingTuery = Compze.Tests.AbstractionsOnlyTapi.GreetingTuery;

namespace Compze.Tessaging.Specifications.ExactlyOnce.RequiredPeers;

public abstract partial class RequiredPeerSpecification
{
   ///<summary>The tevents that a build of a peer subscribes to.</summary>
   [Flags]
   public enum Subscriptions
   {
      ///<summary><see cref="INumberTevent.Published"/>.</summary>
      Numbers = 1,

      ///<summary><see cref="IGuestTevent.Arrived"/>.</summary>
      Arrivals = 2,

      ///<summary><see cref="IGuestTevent.Left"/>.</summary>
      Departures = 4,

      ///<summary><see cref="ICountTevent.Published"/>, a best-effort tevent.</summary>
      Counts = 8
   }

   ///<summary>An endpoint that the Shop may require, across its restarts.</summary>
   protected sealed class Peer
   {
      readonly Type _tueryOnlyItServes;
      readonly Func<Peer, IExactlyOnceEndpointDeclaration> _declareBuild;
      readonly IDependencyInjectionContainer _rootContainer;
      readonly Channel<string> _handled = Channel.CreateUnbounded<string>();
      readonly Channel<string> _handledBestEffort = Channel.CreateUnbounded<string>();
      ExactlyOnceEndpoint? _endpoint;

      internal Peer(EndpointId id, Type tueryOnlyItServes, Func<Peer, IExactlyOnceEndpointDeclaration> declareBuild, IDependencyInjectionContainer rootContainer)
      {
         Id = id;
         _tueryOnlyItServes = tueryOnlyItServes;
         _declareBuild = declareBuild;
         _rootContainer = rootContainer;
      }

      internal EndpointId Id { get; }
      internal Subscriptions Subscriptions { get; private set; }

      ///<summary>Stops the peer, if it runs, and starts a build of it with <paramref name="subscriptions"/>.</summary>
      internal async Task StartAsync(Subscriptions subscriptions)
      {
         await StopAsync();
         Subscriptions = subscriptions;
         _endpoint = _declareBuild(this).Build(_rootContainer.CreateCloneContainerBuilder(), new DiscoveryEnvironment());
         await _endpoint.StartAsync();
      }

      internal async Task StopAsync()
      {
         if(_endpoint != null) await _endpoint.DisposeAsync();
         _endpoint = null;
      }

      internal ControlledEndpointDiscovery.Peer AsDiscovered() => new(_endpoint._assert().NotNull(), _tueryOnlyItServes);

      ///<summary>The next <paramref name="count"/> exactly-once tessages it handles, in the order it handles them: <c>number 1</c>, <c>Ada arrived</c>,<br/>
      /// <c>Ada left</c> or, by Billing, <c>tommand 1</c>.</summary>
      internal Task<IReadOnlyList<string>> NextHandledAsync(int count) => NextAsync(_handled, count);

      ///<summary>The next <paramref name="count"/> best-effort tevents it handles, in the order it handles them: <c>count 1</c>.</summary>
      internal Task<IReadOnlyList<string>> NextHandledBestEffortAsync(int count) => NextAsync(_handledBestEffort, count);

      static async Task<IReadOnlyList<string>> NextAsync(Channel<string> channel, int count)
      {
         using var timeout = new CancellationTokenSource(Timeout);
         var handled = new List<string>();
         while(handled.Count < count) handled.Add(await channel.Reader.ReadAsync(timeout.Token));
         return handled;
      }

      internal void RecordOnCommit(string tessage) => RecordOnCommit(_handled, tessage);
      internal void RecordBestEffortOnCommit(string tevent) => RecordOnCommit(_handledBestEffort, tevent);

      static void RecordOnCommit(Channel<string> channel, string tessage) => Transaction.Current!.OnCommittedSuccessfully(() => channel.Writer.TryWrite(tessage));
   }

   abstract class PeerDeclaration<TIdentity>(Peer peer) : ExactlyOnceEndpointDeclaration<TIdentity> where TIdentity : IEndpointIdentity
   {
      readonly Peer _peer = peer;

      protected override void RegisterComponents(IComponentRegistrar registrar) => registrar.RequireMappingsOf(AvailableTypes.All);

      protected override void RegisterBestEffortTeventHandlers(IBestEffortTeventHandlerRegistrar handle)
      {
         if(_peer.Subscriptions.HasFlag(Subscriptions.Counts)) handle.ForTevent((ICountTevent.Published it) => _peer.RecordBestEffortOnCommit($"count {it.Number}"));
      }

      protected override void RegisterExactlyOnceTeventHandlers(IExactlyOnceTeventHandlerRegistrar handle)
      {
         if(_peer.Subscriptions.HasFlag(Subscriptions.Numbers)) handle.ForTevent((INumberTevent.Published it, IUnitOfWorkResolver _) => _peer.RecordOnCommit($"number {it.Number}"));
         if(_peer.Subscriptions.HasFlag(Subscriptions.Arrivals)) handle.ForTevent((IGuestTevent.Arrived it, IUnitOfWorkResolver _) => _peer.RecordOnCommit($"{it.Name} arrived"));
         if(_peer.Subscriptions.HasFlag(Subscriptions.Departures)) handle.ForTevent((IGuestTevent.Left it, IUnitOfWorkResolver _) => _peer.RecordOnCommit($"{it.Name} left"));
      }
   }
   ///<summary>The one peer that handles <see cref="NumberedExactlyOnceTommand"/>, in each of its builds: a tommand has one handler.</summary>
   sealed class BillingDeclaration(Peer peer) : PeerDeclaration<BillingDeclaration>(peer), IEndpointIdentity
   {
      public static string Name => "Billing";
      public static EndpointId Id { get; } = new(Guid.Parse("6d1e4c8a-93b7-4f25-a0c8-7e5b2d9f3a16"));

      readonly Peer _peer = peer;

      protected override void RegisterExactlyOnceTommandHandlers(IExactlyOnceTommandHandlerRegistrar handle) =>
         handle.ForTommand((NumberedExactlyOnceTommand it, IUnitOfWorkResolver _) => _peer.RecordOnCommit($"tommand {it.Number}"));

      protected override void RegisterTueryHandlers(ITueryHandlerRegistrar handle) => handle.ForTuery((GreetingTuery _) => new Greeting());
   }

   sealed class ShippingDeclaration(Peer peer) : PeerDeclaration<ShippingDeclaration>(peer), IEndpointIdentity
   {
      public static string Name => "Shipping";
      public static EndpointId Id { get; } = new(Guid.Parse("b84a2f57-1e6d-4c90-9f3b-c5d7081e4a29"));

      protected override void RegisterTueryHandlers(ITueryHandlerRegistrar handle) => handle.ForTuery((AddTuery it) => new NumberResource { Value = it.Left + it.Right });
   }
}
