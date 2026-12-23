using System.Threading.Channels;
using Compze.DbPool;
using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.Internals.Testing;
using Compze.Must;
using Compze.Tessaging.Endpoints;
using Compze.Tessaging.Endpoints.ExactlyOnce;
using Compze.Tessaging.Specifications.BestEffort;
using Compze.Tessaging.Specifications.ExactlyOnce;
using Compze.Tessaging.TessageBus;
using Compze.Tessaging.TessageTypes;
using Compze.Tessaging.Typermedia;
using Compze.Tests.AbstractionsOnlyTapi;
using Compze.Tests.Infrastructure;
using Compze.Tests.Infrastructure.Matrix;
using Compze.Tests.Infrastructure.XUnit;
using Compze.UnitOfWork;
using static Compze.Must.MustActions;

#pragma warning disable IDE1006 //Reviewed OK: Test Naming Styles

namespace Compze.Tessaging.Specifications.Administration.GoneTypes;

///<summary>The connection breaks while the Sender delivers three tevents to the Receiver in one exchange, so the Sender doesn't know whether the<br/>
/// Receiver has them. The Sender is then started without the type of the first and the last, which it refuses, and the SQL of its refusal<br/>
/// deletes them from its outbox. Once it has started, it publishes two more.</summary>
public abstract class When_the_tevents_of_a_gone_type_that_a_sender_has_yet_to_send_are_deleted_after_a_broken_delivery : UniversalTestBase
{
   static readonly TimeSpan TestTimeout = TimeSpan.FromSeconds(30);

   readonly DeliveryRelay.At _brokenAt;
   readonly ITevent _middleTevent;
   readonly bool _receiverStillHandlesDepartures;
   readonly Channel<string> _handled = Channel.CreateUnbounded<string>();

   IReadOnlyList<string> _handledBeforeTheDeletion = [];
   IReadOnlyList<string> _handledAfterTheDeletion = [];
   bool _senderRunsOn;

   When_the_tevents_of_a_gone_type_that_a_sender_has_yet_to_send_are_deleted_after_a_broken_delivery(DeliveryRelay.At brokenAt, ITevent middleTevent, bool receiverStillHandlesDepartures)
   {
      _brokenAt = brokenAt;
      _middleTevent = middleTevent;
      _receiverStillHandlesDepartures = receiverStillHandlesDepartures;
   }

   protected override async Task InitializeAsyncInternal()
   {
      var builder = TestEnv.DIContainer.CreateTestingContainerBuilder();
      builder.Registrar.RegisterMatrixDbPoolIfNeeded();
      await using var root = builder.Build();

      var receiving = await StartReceiverAsync(root, handlesDepartures: true);
      await using var relay = await DeliveryRelay.StartAsync(receiving.Address!);
      using(var discovery = new ControlledEndpointDiscovery())
      {
         await using var sending = BuildSender(root, AvailableTypes.All, discovery);
         await StartAndDiscoverAsync(sending, discovery, receiving, relay);
         await PublishInUnitOfWorkAsync(sending, new GuestArrived { Name = "Ada" });
         (await NextHandledAsync()).Must().Be("Ada");

         var broken = relay.Interrupt(DeliveryRelay.Exchange.ExactlyOnceTessages, _brokenAt);
         await PublishInUnitOfWorkAsync(sending, new NumberedExactlyOnceTevent(1), _middleTevent, new NumberedExactlyOnceTevent(2));
         await broken.Arrived;
         await sending.StopAsync();
         broken.Drop();
      }
      await receiving.DisposeAsync(); //Handles what it has admitted before it stops.
      _handledBeforeTheDeletion = DrainHandled();

      await using(var refusing = BuildSender(root, AvailableTypes.Tapi)) ExecuteSqlOf(await GetRefusalAsync(refusing), root);

      await using var restartedReceiving = await StartReceiverAsync(root, _receiverStillHandlesDepartures);
      relay.Destination = restartedReceiving.Address!;
      using var restartedDiscovery = new ControlledEndpointDiscovery();
      await using var restarted = BuildSender(root, AvailableTypes.Tapi, restartedDiscovery);
      await StartAndDiscoverAsync(restarted, restartedDiscovery, restartedReceiving, relay);
      await PublishInUnitOfWorkAsync(restarted, new GuestArrived { Name = "Grace" });
      await PublishInUnitOfWorkAsync(restarted, new GuestArrived { Name = "Hedy" });

      _handledAfterTheDeletion = await HandledUntilAsync("Hedy", restarted);
      _senderRunsOn = restarted.IsRunning;
   }

   ///<summary>What the Receiver handles, up to and including <paramref name="last"/>. Throws what <paramref name="sender"/> stopped on, if it stops first.</summary>
   async Task<IReadOnlyList<string>> HandledUntilAsync(string last, ExactlyOnceEndpoint sender)
   {
      var handled = new List<string>();
      while(handled.LastOrDefault() != last)
      {
         var next = NextHandledAsync();
         await await Task.WhenAny(next, sender.Stopped);
         handled.Add(await next);
      }

      return handled;
   }

   Task<string> NextHandledAsync() => _handled.Reader.ReadAsync().AsTask().WaitAsync(TestTimeout);

   IReadOnlyList<string> DrainHandled()
   {
      var handled = new List<string>();
      while(_handled.Reader.TryRead(out var tevent)) handled.Add(tevent);
      return handled;
   }

   async Task<ExactlyOnceEndpoint> StartReceiverAsync(IDependencyInjectionContainer root, bool handlesDepartures)
   {
      var receiver = new Receiver(_handled.Writer, handlesDepartures).Build(root.CreateCloneContainerBuilder(), new DiscoveryEnvironment());
      await receiver.StartAsync();
      return receiver;
   }

   static ExactlyOnceEndpoint BuildSender(IDependencyInjectionContainer root, AvailableTypes types, ControlledEndpointDiscovery? discovery = null) =>
      new Sender(types).Build(root.CreateCloneContainerBuilder(), new DiscoveryEnvironment(discovery));

   static async Task StartAndDiscoverAsync(ExactlyOnceEndpoint sender, ControlledEndpointDiscovery discovery, ExactlyOnceEndpoint receiver, DeliveryRelay relay)
   {
      await sender.StartAsync();
      await discovery.DiscoverAsync(sender, new ControlledEndpointDiscovery.Peer(receiver, typeof(GreetingTuery), relay.Address));
   }

   static async Task PublishInUnitOfWorkAsync(ExactlyOnceEndpoint sender, params ITevent[] tevents) =>
      await sender.ServiceLocator.Resolve<IScopeFactory>().ExecuteUnitOfWorkAsync(async unitOfWork =>
      {
         foreach(var tevent in tevents) await unitOfWork.Resolve<IUnitOfWorkTeventPublisher>().PublishAsync(tevent);
      });

   static async Task<string> GetRefusalAsync(ExactlyOnceEndpoint sender)
   {
      var failure = (await InvokingAsync(() => sender.StartAsync()).Must().ThrowAsync<Exception>()).Which;
      while(failure.InnerException is {} cause) failure = cause;
      return failure.Message;
   }

   static void ExecuteSqlOf(string refusal, IDependencyInjectionContainer root)
   {
      using var connection = root.RootResolver.Resolve<IDbPool>().GetDatabase(Sender.Id.ToString()).OpenConnection();
      using var command = connection.CreateCommand();
#pragma warning disable CA2100 // The SQL is what Compze gives its users to execute.
      command.CommandText = refusal[refusal.IndexOf("DELETE", StringComparison.Ordinal)..];
#pragma warning restore CA2100
      command.ExecuteNonQuery();
   }

   public class and_the_receiver_had_admitted_them()
      : When_the_tevents_of_a_gone_type_that_a_sender_has_yet_to_send_are_deleted_after_a_broken_delivery(DeliveryRelay.At.Reply, new GuestLeft { Name = "Ada left" }, receiverStillHandlesDepartures: true)
   {
      [PCT] public void the_receiver_handled_them_before_the_deletion() => _handledBeforeTheDeletion.Must().SequenceEqual(["tevent 1", "Ada left", "tevent 2"]);
      [PCT] public void the_receiver_handles_what_the_sender_publishes_afterwards_once_and_in_order_and_the_tevent_that_was_left_not_again() => _handledAfterTheDeletion.Must().SequenceEqual(["Grace", "Hedy"]);
      [PCT] public void the_sender_runs_on() => _senderRunsOn.Must().BeTrue();
   }

   public class and_the_receiver_had_not_received_them()
      : When_the_tevents_of_a_gone_type_that_a_sender_has_yet_to_send_are_deleted_after_a_broken_delivery(DeliveryRelay.At.Request, new GuestLeft { Name = "Ada left" }, receiverStillHandlesDepartures: true)
   {
      [PCT] public void the_receiver_handled_none_of_them_before_the_deletion() => _handledBeforeTheDeletion.Must().BeEmpty();
      [PCT] public void the_receiver_handles_the_tevent_that_was_left_and_what_the_sender_publishes_afterwards_once_and_in_order() => _handledAfterTheDeletion.Must().SequenceEqual(["Ada left", "Grace", "Hedy"]);
      [PCT] public void the_sender_runs_on() => _senderRunsOn.Must().BeTrue();
   }

   ///<summary>The Receiver comes back no longer handling the type of the tevent between the two, so the Sender strands it.</summary>
   public class and_the_receiver_had_admitted_them_and_the_sender_then_strands_the_tevent_between_them()
      : When_the_tevents_of_a_gone_type_that_a_sender_has_yet_to_send_are_deleted_after_a_broken_delivery(DeliveryRelay.At.Reply, new GuestLeft { Name = "Ada left" }, receiverStillHandlesDepartures: false)
   {
      [PCT] public void the_receiver_handled_them_before_the_deletion() => _handledBeforeTheDeletion.Must().SequenceEqual(["tevent 1", "Ada left", "tevent 2"]);
      [PCT] public void the_receiver_handles_what_the_sender_publishes_afterwards_once_and_in_order() => _handledAfterTheDeletion.Must().SequenceEqual(["Grace", "Hedy"]);
      [PCT] public void the_sender_runs_on() => _senderRunsOn.Must().BeTrue();
   }

   sealed class Sender(AvailableTypes types) : ExactlyOnceEndpointDeclaration<Sender>, IEndpointIdentity
   {
      public static string Name => "SenderOfDeletedTevents";
      public static EndpointId Id { get; } = new(Guid.Parse("2f6d8b1c-90e4-4a57-8c3b-d17e5a0f9264"));

      readonly AvailableTypes _types = types;
      protected override void RegisterComponents(IComponentRegistrar registrar) => registrar.RequireMappingsOf(_types);
   }

   sealed class Receiver(ChannelWriter<string> handled, bool handlesDepartures) : ExactlyOnceEndpointDeclaration<Receiver>, IEndpointIdentity
   {
      public static string Name => "ReceiverOfDeletedTevents";
      public static EndpointId Id { get; } = new(Guid.Parse("b04e7f3a-1c62-4d98-a5e0-73f9c2d86b15"));

      readonly ChannelWriter<string> _handled = handled;
      readonly bool _handlesDepartures = handlesDepartures;

      protected override void RegisterComponents(IComponentRegistrar registrar) => registrar.RequireMappingsOf(AvailableTypes.All);
      protected override void RegisterTueryHandlers(ITueryHandlerRegistrar handle) => handle.ForTuery((GreetingTuery it) => new Greeting { Text = it.Name });

      protected override void RegisterExactlyOnceTeventHandlers(IExactlyOnceTeventHandlerRegistrar handle)
      {
         handle.ForTevent((IGuestTevent.Arrived it, IUnitOfWorkResolver _) => RecordAsync(it.Name))
               .ForTevent((INumberTevent.Published it, IUnitOfWorkResolver _) => RecordAsync($"tevent {it.Number}"));
         if(_handlesDepartures) handle.ForTevent((IGuestTevent.Left it, IUnitOfWorkResolver _) => RecordAsync(it.Name));
      }

      Task RecordAsync(string tevent)
      {
         _handled.TryWrite(tevent);
         return Task.CompletedTask;
      }
   }
}
