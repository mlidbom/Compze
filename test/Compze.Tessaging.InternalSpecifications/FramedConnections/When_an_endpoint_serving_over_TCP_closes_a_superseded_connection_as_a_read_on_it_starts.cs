using System.Net;
using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.Must;
using Compze.Tessaging.Endpoints;
using Compze.Tessaging.Endpoints.BestEffort;
using Compze.Tessaging.Hosting.Testing;
using Compze.Tessaging._private.SystemBX.ThreadingBX;
using Compze.Tessaging._private.Transport;
using Compze.Tessaging._private.Transport.Advertisement;
using Compze.Tessaging._private.Transport.FramedConnections;
using Compze.Tessaging._private.Transport.Tcp;
using Compze.Tests.Infrastructure;
using Compze.Tests.Infrastructure.Matrix;
using Compze.Tests.Infrastructure.XUnit;
using Compze.TypeIdentifiers;

#pragma warning disable IDE1006 //Reviewed OK: Test Naming Styles

namespace Compze.Tessaging.InternalSpecifications.FramedConnections;

///<summary>An endpoint closes a client instance's connection when the instance introduces a newer one, and over TCP that close<br/>
/// can come just as the endpoint begins its next read on the older connection: <see cref="CloseOnReadTcpConnection"/><br/>
/// makes it come then every time. The read fails because of the close, which ends the endpoint's serving of the older<br/>
/// connection and nothing else: the endpoint serves the newer one, and goes on running.</summary>
///<remarks>Whatever transport the test's combination of pluggable components names, the endpoint serves over TCP here, and the<br/>
/// client instance connects over TCP: the moment is that of <see cref="System.Net.Sockets.NetworkStream"/>'s close.</remarks>
public class When_an_endpoint_serving_over_TCP_closes_a_superseded_connection_as_a_read_on_it_starts : UniversalTestBase
{
   static readonly TimeSpan TestTimeout = TimeSpan.FromSeconds(15);

   readonly TestingEndpointHost _host = CurrentTestsEndpointHost.Create();
   readonly Server _server = new();
   readonly Guid _clientInstance = Guid.NewGuid();
   BestEffortEndpoint _endpoint = null!;
   FatalFailures _fatalFailures = null!;
   ClientConnection? _olderConnection;
   ClientConnection? _newerConnection;
   TransportResponse? _newerConnectionResponse;
   AggregateException? _hostDisposalException;

   protected override async Task InitializeAsyncInternal()
   {
      await base.InitializeAsyncInternal();
      _endpoint = _host.RegisterEndpoint(_server);
      await _host.StartAsync();
      _fatalFailures = _endpoint.ServiceLocator.Resolve<FatalFailures>();

      _olderConnection = CreateClientConnection(number: 1);
      var serverSideOlderConnection = await _server.Listener.FirstConnection.WaitAsync(TestTimeout);
      await serverSideOlderConnection.ReadAwaitingClose.WaitAsync(TestTimeout);

      _newerConnection = CreateClientConnection(number: 2);
      _newerConnectionResponse = await _newerConnection.ExchangeAsync(EndpointDiscoveryQuery(), CancellationToken.None).WaitAsync(TestTimeout);

      //The host's disposal waits until the endpoint has stopped serving every connection, and reports what failed meanwhile.
      _hostDisposalException = await DisposeConnectionsAndHostAsync();
   }

   protected override async Task DisposeAsyncInternal()
   {
      await DisposeConnectionsAndHostAsync();
      await base.DisposeAsyncInternal();
   }

   [PCT] public void the_endpoint_responds_to_a_request_on_the_newer_connection() => _newerConnectionResponse!.Outcome.Must().Be(TransportOutcome.Success);
   [PCT] public void no_fatal_failure_stops_the_endpoint() => _fatalFailures.Reported.Select(failure => failure.ToString()).ToList().Must().BeEmpty();
   [PCT] public void disposing_the_host_reports_no_failure() => _hostDisposalException.Must().BeNull();

   ClientConnection CreateClientConnection(ulong number)
   {
      var connection = new ClientConnection(new TcpConnectionOpener(), _endpoint.Address!, new ExchangeFraming.ClientIntroduction(_clientInstance, number), retired: _ => {});
      connection.Start();
      return connection;
   }

   TransportRequest EndpointDiscoveryQuery()
   {
      var query = new EndpointInformationQuery();
      return new TransportRequest(TransportRequestKind.EndpointDiscoveryQuery, TessageId.New(), _endpoint.ServiceLocator.Resolve<ITypeMap>().GetId(query.GetType()), EndpointInformationQuerySerializer.SerializeQuery(query));
   }

   async Task<AggregateException?> DisposeConnectionsAndHostAsync()
   {
      if(_newerConnection != null) await _newerConnection.DisposeAsync();
      if(_olderConnection != null) await _olderConnection.DisposeAsync();
      try
      {
         await _host.DisposeAsync();
         return null;
      }
      catch(AggregateException exception)
      {
         return exception;
      }
   }

   ///<summary>An endpoint that serves over TCP through a <see cref="FirstConnectionCloseOnReadListener"/>, and responds to<br/>
   /// only what every endpoint handles, such as an endpoint discovery query.</summary>
   sealed class Server : BestEffortEndpointDeclaration<Server>, IEndpointIdentity
   {
      public static string Name => nameof(Server);
      public static EndpointId Id { get; } = new(Guid.Parse("a96c7180-33d9-4df8-b91b-a9bcadc80983"));

      ///<summary>The endpoint's listener, from when the endpoint's transport server is created, as the endpoint starts.</summary>
      internal FirstConnectionCloseOnReadListener Listener { get; private set; } = null!;

      protected override void RegisterComponents(IComponentRegistrar registrar) =>
         registrar.RequireTessagingInternalSpecificationTypeMappings()
                  .Register(TransportRequestHandlerMap.RegisterWith)
                  .Register(Singleton.For<IEndpointTransportServer>()
                                     .CreatedBy((TransportRequestHandlerMap handlers, ITaskRunner taskRunner) =>
                                                   new FramedConnectionEndpointTransportServer(Listener = new FirstConnectionCloseOnReadListener(new TcpConnectionListener(IPAddress.Loopback, taskRunner)), handlers, taskRunner)));
   }
}
