using System.Data.Common;
using System.Globalization;
using System.Threading.Channels;
using Compze.DbPool;
using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.Internals.Sql.Common.Commands;
using Compze.Internals.Testing;
using Compze.Must;
using Compze.Sql.Testing;
using Compze.Tessaging.Endpoints;
using Compze.Tessaging.Endpoints.ExactlyOnce;
using Compze.Tessaging.Hosting.Testing;
using Compze.Tessaging.TessageBus;
using Compze.Tessaging.TessageTypes;
using Compze.Tessaging.Tests.Infrastructure.Matrix;
using Compze.Tests.Infrastructure;
using Compze.Tests.Infrastructure.Matrix;
using Compze.Tests.Infrastructure.XUnit;
using Compze.UnitOfWork;

#pragma warning disable IDE1006 //Reviewed OK: Test Naming Styles

namespace Compze.Tessaging.IntegrationSpecifications.ProductionSchemaCreation;

///<summary>A Sender has sent parcels 2 and 3, by tevent and by tommand, to a Receiver that is down. Its domain database is left with the tables that<br/>
/// Compze 0.111.0-alpha creates, which don't include those that the tevents held for required peers are stored in. Then both are started<br/>
/// again, the Sender in a build that requires a peer that doesn't exist, and the Sender sends parcel 4 by tevent.</summary>
public class Given_an_exactly_once_endpoint_restarted_on_a_domain_database_with_the_tables_of_0_111_0_alpha : UniversalTestBase
{
   static readonly TimeSpan Timeout = TimeSpan.FromSeconds(30);

   ///<summary>Holds the DbPool, so that the host started again reserves each endpoint the database it had.</summary>
   readonly IDependencyInjectionContainer _rootContainer = TestEnv.DIContainer.CreateTestingContainerBuilder()
                                                                   ._mutate(it => it.Registrar.RegisterMatrixDbPoolIfNeeded(TestDatabaseSchemas.CreatedByUsers))
                                                                   .Build();

   readonly Channel<int> _receivedParcels = Channel.CreateUnbounded<int>();
   TestingEndpointHost _host = null!;
   ExactlyOnceEndpoint _sender = null!;
   ExactlyOnceEndpoint _receiver = null!;

   protected override async Task InitializeAsyncInternal()
   {
      await StartHostAsync();
      await _host.AwaitEndpointsHaveDiscoveredEachOtherAsync();
      await SendByTeventAsync(1);
      (await NextReceivedAsync(1)).Must().SequenceEqual([1]);
      await _receiver.StopAsync();
      await SendByTeventAsync(2);
      await _sender.ServiceLocator.Resolve<IIndependentTommandSender>().SendAsync(new ReceiveParcelTommand { Number = 3 });
      await _host.DisposeWithoutAwaitingTessagesInFlightAsync();

      foreach(var laterTable in (string[])["OutboxHeldTevents", "OutboxHeldTeventTypeClosures"]) ExecuteInSendersDatabase($"DROP TABLE {SenderDeclaration.Name}_{laterTable}", it => it.ExecuteNonQuery());

      await StartHostAsync(new EndpointId(Guid.Parse("8c4f0d72-3ab9-4e65-91d7-5f2e6b8a0c13")));
      await SendByTeventAsync(4);
   }

   async Task StartHostAsync(params EndpointId[] peersTheSenderRequires)
   {
      _host = MatrixEndpointHost.Create(_rootContainer);
      _sender = _host.RegisterEndpoint(new SenderDeclaration(peersTheSenderRequires));
      _receiver = _host.RegisterEndpoint(new ReceiverDeclaration(_receivedParcels.Writer));
      await _host.StartAsync();
   }

   async Task SendByTeventAsync(int number) => await _sender.ServiceLocator.Resolve<IIndependentTeventPublisher>().PublishAsync(new ParcelSent { Number = number });

   async Task<IReadOnlyList<int>> NextReceivedAsync(int count)
   {
      using var timeout = new CancellationTokenSource(Timeout);
      var received = new List<int>();
      while(received.Count < count) received.Add(await _receivedParcels.Reader.ReadAsync(timeout.Token));
      return received;
   }

   TResult ExecuteInSendersDatabase<TResult>(string sql, Func<DbCommand, TResult> execute)
   {
      using var connection = _rootContainer.RootResolver.Resolve<IDbPool>().GetDatabase(SenderDeclaration.Id.ToString()).OpenConnection();
      using var command = connection.CreateCommand();
      return execute(command.SetCommandText(sql));
   }

   protected override async Task DisposeAsyncInternal()
   {
      await _host.DisposeAsync();
      await _rootContainer.DisposeAsync();
   }

   [PCT] public async Task the_receiver_receives_what_waited_for_it_and_what_is_sent_since_in_order() => (await NextReceivedAsync(3)).Must().SequenceEqual([2, 3, 4]);

   [PCT] public void the_sender_holds_what_it_publishes_for_the_peer_it_requires() =>
      ExecuteInSendersDatabase($"SELECT COUNT(*) FROM {SenderDeclaration.Name}_OutboxHeldTevents", it => Convert.ToInt32(it.ExecuteScalar(), CultureInfo.InvariantCulture)).Must().Be(1);

   sealed class SenderDeclaration(IReadOnlyList<EndpointId> requiredPeers) : ExactlyOnceEndpointDeclaration<SenderDeclaration>, IEndpointIdentity
   {
      public static string Name => "ParcelSender";
      public static EndpointId Id { get; } = new(Guid.Parse("4b9e7d16-c052-4f8a-b3e1-d06a5c7f2948"));

      protected override IReadOnlyList<EndpointId> RequiredPeers { get; } = requiredPeers;
      protected override void RegisterComponents(IComponentRegistrar registrar) => registrar.RequireIntegrationSpecificationTypeMappings();
   }

   sealed class ReceiverDeclaration(ChannelWriter<int> receivedParcels) : ExactlyOnceEndpointDeclaration<ReceiverDeclaration>, IEndpointIdentity
   {
      public static string Name => "ParcelReceiver";
      public static EndpointId Id { get; } = new(Guid.Parse("a1d63c85-7f2b-4e09-8c4d-e93b0f5a6172"));

      readonly ChannelWriter<int> _receivedParcels = receivedParcels;

      protected override void RegisterComponents(IComponentRegistrar registrar) => registrar.RequireIntegrationSpecificationTypeMappings();

      protected override void RegisterExactlyOnceTeventHandlers(IExactlyOnceTeventHandlerRegistrar handle) => handle
         .ForTevent((IParcelTevent.Sent it, IUnitOfWorkResolver unitOfWork) => unitOfWork.OnCommittedSuccessfully(() => _receivedParcels.TryWrite(it.Number)));

      protected override void RegisterExactlyOnceTommandHandlers(IExactlyOnceTommandHandlerRegistrar handle) => handle
         .ForTommand((ReceiveParcelTommand it, IUnitOfWorkResolver unitOfWork) => unitOfWork.OnCommittedSuccessfully(() => _receivedParcels.TryWrite(it.Number)));
   }

   public interface IParcelTevent : IExactlyOnceTevent
   {
      interface Sent : IParcelTevent
      {
         int Number { get; }
      }
   }

   public class ParcelSent : IParcelTevent.Sent
   {
      public TessageId Id { get; set; } = TessageId.New();
      public int Number { get; set; }
   }

   public class ReceiveParcelTommand : Remotable.ExactlyOnce.Tommand
   {
      public int Number { get; set; }
   }
}
