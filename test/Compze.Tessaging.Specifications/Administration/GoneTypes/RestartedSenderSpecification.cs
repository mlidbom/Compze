using System.Threading.Channels;
using Compze.Contracts;
using Compze.DbPool;
using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.Internals.Testing;
using Compze.Must;
using Compze.Tessaging.Endpoints;
using Compze.Tessaging.Endpoints.ExactlyOnce;
using Compze.Tessaging.Hosting.Testing;
using Compze.Tessaging.Specifications.ExactlyOnce;
using Compze.Tessaging.TessageBus;
using Compze.Tessaging.TessageTypes;
using Compze.Tests.AbstractionsOnlyTapi;
using Compze.Tests.Infrastructure;
using Compze.Tests.Infrastructure.Clock;
using Compze.Tests.Infrastructure.Matrix;
using Compze.Underscore;
using Compze.UnitOfWork;
using static Compze.Must.MustActions;

namespace Compze.Tessaging.Specifications.Administration.GoneTypes;

using ArchiveBookTommand = Library.ArchiveTommand<Library.Book>;

///<summary>A Sender that a specification starts, stops and starts again on the same database, with the tessage types its code has at each<br/>
/// start: a type it doesn't map is gone from its code. Two other endpoints receive what it publishes: <see cref="Receiver"/>, which has<br/>
/// joined the same domain database, and <see cref="OtherReceiver"/>, which hasn't. The first also receives what it sends. The<br/>
/// specification stops them to have tessages wait for them. The Sender also schedules tevents, on a clock that the specification<br/>
/// advances, and sends itself a tommand whose handling fails until the specification ends.</summary>
public abstract class RestartedSenderSpecification : UniversalTestBase
{
   const string SendersDatabase = nameof(SendersDatabase);
   static readonly TimeSpan Timeout = TimeSpan.FromSeconds(30);

   readonly IDependencyInjectionContainer _rootContainer = TestEnv.DIContainer.CreateTestingContainerBuilder()
                                                                 ._mutate(it => it.Registrar.RegisterMatrixDbPoolIfNeeded())
                                                                 .Build();
   readonly RunningFakeTimeProvider _sendersClock = new();
   TestingEndpointHost? _host;
   ExactlyOnceEndpoint? _sender;

   protected ExactlyOnceEndpoint Sender => _sender._assert().NotNull();
   protected ReceivingEndpoint Receiver { get; } = new(ReceiverDeclaration.Id, (host, receiver) => host.RegisterEndpoint(new ReceiverDeclaration(receiver), JoinSendersDatabaseIn(host)));
   protected ReceivingEndpoint OtherReceiver { get; } = new(OtherReceiverDeclaration.Id, (host, receiver) => host.RegisterEndpoint(new OtherReceiverDeclaration(receiver)));

   static NamedDomainDatabaseEnvironment JoinSendersDatabaseIn(TestingEndpointHost host) => new(host.Environment, SendersDatabase);

   ///<summary>Builds a host of the Sender, with <paramref name="sendersTypes"/>, and both receivers, over the endpoints' databases, starts it, and<br/>
   /// awaits the endpoints discovering each other. Stops the host before, if one runs.</summary>
   protected async Task StartAsync(AvailableTypes sendersTypes)
   {
      await StopAsync();
      var host = _host = MatrixEndpointHost.Create(_rootContainer);
      _sender = host.RegisterEndpoint(new SenderDeclaration(sendersTypes, _sendersClock), JoinSendersDatabaseIn(host));
      Receiver.RegisterIn(host);
      OtherReceiver.RegisterIn(host);
      await host.StartAsync();
      await host.AwaitEndpointsHaveDiscoveredEachOtherAsync();
   }

   ///<summary>As <see cref="StartAsync"/>, for a start that the Sender must refuse. Returns the refusal's message.</summary>
   protected async Task<string> StartRefusedAsync(AvailableTypes sendersTypes)
   {
      var failure = (await InvokingAsync(() => StartAsync(sendersTypes)).Must().ThrowAsync<Exception>()).Which;
      while(failure.InnerException is {} cause) failure = cause;
      return failure.Message;
   }

   ///<summary>Stops the endpoints that run, whatever they still have to deliver and handle.</summary>
   protected async Task StopAsync()
   {
      if(_host is not {} host) return;
      _host = null;
      await host.DisposeWithoutAwaitingTessagesInFlightAsync();
   }

   ///<summary>Awaits everything published and sent so far being received, acknowledged and handled.</summary>
   protected Task AwaitNoTessagesInFlightAsync() => _host!.AwaitNoTessagesInFlightAsync(Timeout);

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

   ///<summary>Executes the SQL that ends <paramref name="refusal"/>, a refused start's message, in the Sender's database, and returns how many<br/>
   /// rows each of its statements deleted.</summary>
   protected IReadOnlyList<int> ExecuteSqlOf(string refusal) =>
      [..refusal[refusal.IndexOf("DELETE", StringComparison.Ordinal)..].Split(Environment.NewLine).Select(ExecuteInSendersDatabase)];

   ///<summary>Executes <paramref name="statement"/> in the Sender's database, and returns how many rows it changed.</summary>
   protected int ExecuteInSendersDatabase(string statement)
   {
      using var connection = _rootContainer.RootResolver.Resolve<IDbPool>().GetDatabase(SendersDatabase).OpenConnection();
      using var command = connection.CreateCommand();
#pragma warning disable CA2100 // Statements of the specifications' own, and those Compze gives its users to execute.
      command.CommandText = statement;
#pragma warning restore CA2100
      return command.ExecuteNonQuery();
   }

   protected override async Task DisposeAsyncInternal()
   {
      try
      {
         await StopAsync();
      }
      finally
      {
         _sendersClock.Dispose();
         await _rootContainer.DisposeAsync();
      }
   }

   ///<summary>An endpoint that receives from the Sender, across its restarts.</summary>
   protected sealed class ReceivingEndpoint
   {
      readonly Func<TestingEndpointHost, ReceivingEndpoint, ExactlyOnceEndpoint> _register;
      readonly Channel<string> _handled = Channel.CreateUnbounded<string>();
      ExactlyOnceEndpoint? _endpoint;

      internal ReceivingEndpoint(EndpointId id, Func<TestingEndpointHost, ReceivingEndpoint, ExactlyOnceEndpoint> register)
      {
         Id = id;
         _register = register;
      }

      internal EndpointId Id { get; }

      ///<summary>Whether its code handles the tessages of this specification assembly, from its next start on.</summary>
      internal bool HandlesSpecificationTypes { get; set; } = true;

      internal void RegisterIn(TestingEndpointHost host) => _endpoint = _register(host, this);
      internal Task StopAsync() => _endpoint!.StopAsync();

      ///<summary>The next <paramref name="count"/> tessages it handles, in the order it handles them.</summary>
      internal async Task<IReadOnlyList<string>> NextHandledAsync(int count)
      {
         using var timeout = new CancellationTokenSource(Timeout);
         var handled = new List<string>();
         while(handled.Count < count) handled.Add(await _handled.Reader.ReadAsync(timeout.Token));
         return handled;
      }

      internal void RegisterTeventHandlers(IExactlyOnceTeventHandlerRegistrar handle)
      {
         handle.ForTevent((IGuestTevent.Arrived it, IUnitOfWorkResolver _) => RecordAsync(it.Name));
         if(HandlesSpecificationTypes) handle.ForTevent((INumberTevent.Published it, IUnitOfWorkResolver _) => RecordAsync($"tevent {it.Number}"));
      }

      internal void RegisterTommandHandlers(IExactlyOnceTommandHandlerRegistrar handle)
      {
         if(HandlesSpecificationTypes) handle.ForTommand((NumberedExactlyOnceTommand it, IUnitOfWorkResolver _) => RecordAsync($"tommand {it.Number}"));
      }

      Task RecordAsync(string tessage)
      {
         _handled.Writer.TryWrite(tessage);
         return Task.CompletedTask;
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

   sealed class ReceiverDeclaration(ReceivingEndpoint receiver) : ExactlyOnceEndpointDeclaration<ReceiverDeclaration>, IEndpointIdentity
   {
      public static string Name => "Receiver";
      public static EndpointId Id { get; } = new(Guid.Parse("7be1d3f4-02c6-4e19-8f0a-5d9c3a7e6b21"));

      readonly ReceivingEndpoint _receiver = receiver;
      protected override void RegisterComponents(IComponentRegistrar registrar) => registrar.RequireMappingsOf(AvailableTypes.All);
      protected override void RegisterExactlyOnceTeventHandlers(IExactlyOnceTeventHandlerRegistrar handle) => _receiver.RegisterTeventHandlers(handle);
      protected override void RegisterExactlyOnceTommandHandlers(IExactlyOnceTommandHandlerRegistrar handle) => _receiver.RegisterTommandHandlers(handle);
   }

   sealed class OtherReceiverDeclaration(ReceivingEndpoint receiver) : ExactlyOnceEndpointDeclaration<OtherReceiverDeclaration>, IEndpointIdentity
   {
      public static string Name => "OtherReceiver";
      public static EndpointId Id { get; } = new(Guid.Parse("e85c2b96-4a1d-4d73-b6c8-1f0e9d7a3c54"));

      readonly ReceivingEndpoint _receiver = receiver;
      protected override void RegisterComponents(IComponentRegistrar registrar) => registrar.RequireMappingsOf(AvailableTypes.All);
      protected override void RegisterExactlyOnceTeventHandlers(IExactlyOnceTeventHandlerRegistrar handle) => _receiver.RegisterTeventHandlers(handle);
   }
}
