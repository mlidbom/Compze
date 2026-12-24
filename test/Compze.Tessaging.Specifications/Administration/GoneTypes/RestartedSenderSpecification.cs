using Compze.Internals.Contracts;
using Compze.DbPool;
using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.Tessaging.Endpoints;
using Compze.Tessaging.Endpoints.ExactlyOnce;
using Compze.Tessaging.Hosting.Testing;
using Compze.Tessaging.Specifications.ExactlyOnce;
using Compze.Tessaging.TessageBus;
using Compze.Tessaging.TessageTypes;
using Compze.Tests.AbstractionsOnlyTapi;
using Compze.Tests.Infrastructure.Clock;
using Compze.Tests.Infrastructure.Matrix;
using Compze.UnitOfWork;

namespace Compze.Tessaging.Specifications.Administration.GoneTypes;

using ArchiveBookTommand = Library.ArchiveTommand<Library.Book>;

///<summary>A Sender that a specification starts, stops and starts again on the same database, with the tessage types its code has at each<br/>
/// start: a type it doesn't map is gone from its code. Two other endpoints receive what it publishes: <see cref="Receiver"/>, which has<br/>
/// joined the same domain database, and <see cref="OtherReceiver"/>, which hasn't. The first also receives what it sends. The<br/>
/// specification stops them to have tessages wait for them. The Sender also schedules tevents, on a clock that the specification<br/>
/// advances, and sends itself a tommand whose handling fails until the specification ends.</summary>
public abstract partial class RestartedSenderSpecification : RestartedHostSpecification
{
   const string SendersDatabase = nameof(SendersDatabase);
   static readonly TimeSpan Timeout = TimeSpan.FromSeconds(30);

   readonly RunningFakeTimeProvider _sendersClock = new();
   ExactlyOnceEndpoint? _sender;

   protected ExactlyOnceEndpoint Sender => _sender._assert().NotNull();
   protected ReceivingEndpoint Receiver { get; } = new(ReceiverDeclaration.Id, (host, receiver) => host.RegisterEndpoint(new ReceiverDeclaration(receiver), JoinSendersDatabaseIn(host)));
   protected ReceivingEndpoint OtherReceiver { get; } = new(OtherReceiverDeclaration.Id, (host, receiver) => host.RegisterEndpoint(new OtherReceiverDeclaration(receiver)));

   static NamedDomainDatabaseEnvironment JoinSendersDatabaseIn(TestingEndpointHost host) => new(host.Environment, SendersDatabase);

   ///<summary>Starts the Sender, with <paramref name="sendersTypes"/>, and both receivers in the next host, and awaits them discovering each other.</summary>
   protected async Task StartAsync(AvailableTypes sendersTypes)
   {
      var host = await BuildNextHostAsync();
      _sender = host.RegisterEndpoint(new SenderDeclaration(sendersTypes, _sendersClock), JoinSendersDatabaseIn(host));
      Receiver.RegisterIn(host);
      OtherReceiver.RegisterIn(host);
      await host.StartAsync();
      await host.AwaitEndpointsHaveDiscoveredEachOtherAsync();
   }

   ///<summary>As <see cref="StartAsync"/>, for a start that the Sender must reject.</summary>
   protected Task<RejectedStart> StartRejectedAsync(AvailableTypes sendersTypes) => RejectedStart.CatchAsync(() => StartAsync(sendersTypes));

   ///<summary>The database that the Sender and the <see cref="Receiver"/> have joined.</summary>
   protected IReservedDatabase Database => RootContainer.RootResolver.Resolve<IDbPool>().GetDatabase(SendersDatabase);

   ///<summary>Awaits the Sender's outbox being cleaned up until it stores <paramref name="expected"/> for <paramref name="receiver"/>:<br/>
   /// see <see cref="StoredDeliveries"/>.</summary>
   protected Task AwaitOutboxCleanupLeavingAsync(ReceivingEndpoint receiver, params IReadOnlyList<string> expected) => Database.AwaitCleanupLeavingAsync(receiver.Id, _sendersClock, expected);

   ///<summary>Awaits everything published and sent so far being received, acknowledged and handled.</summary>
   protected Task AwaitNoTessagesInFlightAsync() => Host.AwaitNoTessagesInFlightAsync(Timeout);

   protected async Task PublishAsync(params ITevent[] tevents)
   {
      foreach(var tevent in tevents) await Sender.ServiceLocator.Resolve<IIndependentTeventPublisher>().PublishAsync(tevent);
   }

   protected async Task SendAsync(IExactlyOnceTommand tommand) => await Sender.ServiceLocator.Resolve<IIndependentTommandSender>().SendAsync(tommand);

   ///<summary>Has the Sender send itself a tommand that its handler fails to handle, however often it is retried.</summary>
   protected Task SendUnhandleableTommandToSenderAsync() => SendAsync(new ArchiveBookTommand { Contents = new Library.Book() });

   ///<summary>Has the Sender schedule <paramref name="tevent"/> for publication <paramref name="days"/> days from now, by its clock.</summary>
   protected async Task ScheduleAsync(IExactlyOnceTevent tevent, int days) =>
      await Sender.ServiceLocator.Resolve<IScopeFactory>().ExecuteUnitOfWorkAsync(unitOfWork => unitOfWork.Resolve<IUnitOfWorkTeventPublisher>().PublishAtAsync(tevent, _sendersClock.GetUtcNow().AddDays(days)));

   protected void AdvanceSendersClock(int days) => _sendersClock.Advance(TimeSpan.FromDays(days));

   protected static NumberedExactlyOnceTevent Number(int number) => new(number);
   protected static GuestArrived Guest(string name) => new() { Name = name };

   protected override async Task DisposeAsyncInternal()
   {
      try
      {
         await base.DisposeAsyncInternal();
      }
      finally
      {
         _sendersClock.Dispose();
      }
   }

   sealed class SenderDeclaration(AvailableTypes types, TimeProvider clock) : ExactlyOnceEndpointDeclaration<SenderDeclaration>, IEndpointIdentity
   {
      public static string Name => "RestartedSender";
      public static EndpointId Id { get; } = new(Guid.Parse("c1f7a0e2-83d5-4b0e-9d57-6a4b1f2c8e30"));

      readonly AvailableTypes _types = types;
      readonly TimeProvider _clock = clock;

      protected override RetryPolicy RetryPolicy => RetryPolicy.RetryForever;

      protected override void Declare(ExactlyOnceEndpointBuilder endpoint)
      {
         endpoint.Registrar.Register(Singleton.For<TimeProvider>().Instance(_clock));
         base.Declare(endpoint);
      }

      protected override void RegisterComponents(IComponentRegistrar registrar) => registrar.RequireMappingsOf(_types);

      protected override void RegisterDeferredTommandHandlers(IDeferredTommandHandlerRegistrar handle)
      {
         if(_types.HasFlag(AvailableTypes.Specifications)) handle.ForTommand<ArchiveBookTommand>((_, _) => throw new IntentionalHandlerFailureException(1, 1));
      }
   }
}
