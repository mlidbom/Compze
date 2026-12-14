using Compze.Internals.Testing;
using Compze.Must;
using Compze.Tessaging.Typermedia;
using Compze.Tessaging.Typermedia.Client;
using Compze.Tests.Infrastructure;
using Compze.Tests.Infrastructure.Matrix;
using Compze.Tests.Infrastructure.XUnit;
using static Compze.Must.MustActions;

// ReSharper disable InconsistentNaming for testing
#pragma warning disable IDE1006 //Reviewed OK: Test Naming Styles

namespace Compze.Tessaging.Specifications.ProtocolVersions;

///<summary>A pure client (<see cref="TypermediaClient"/>), which speaks the transport protocol's current version, connects to<br/>
/// an endpoint that speaks the next: a version that no Compze speaks yet, so the endpoint is simulated<br/>
/// (<see cref="SimulatedEndpointOfALaterProtocolVersion"/>).</summary>
///<remarks>It is what happens when the two were deployed with Compze packages of different versions. No exchange between<br/>
/// them can work, so the connect is to fail as soon as the client can tell, and to say what to do about it: in its message, to<br/>
/// whoever deploys the two, and in its inner exception, to code that launches the endpoint and can replace it.</remarks>
public class When_a_pure_client_connects_to_an_endpoint_that_speaks_a_later_version_of_the_transport_protocol : UniversalTestBase
{
   static readonly TimeSpan Patience = TimeSpan.FromSeconds(15);

   readonly TypermediaClient _client;
   SimulatedEndpointOfALaterProtocolVersion _endpoint = null!;
   TessageNotExecutedException _failureOfTheConnect = null!;

   public When_a_pure_client_connects_to_an_endpoint_that_speaks_a_later_version_of_the_transport_protocol() =>
      _client = TypermediaClient.Build(TestEnv.DIContainer.CreateTestingContainerBuilder(),
                                       builder =>
                                       {
                                          builder.ConfigureTransport(registrar => registrar.CurrentTestsEndpointTransportClient())
                                                 .ConfigureSerializer(registrar => registrar.CurrentTestsSerializersIfNotClonedContainer());
                                       });

   protected override async Task InitializeAsyncInternal()
   {
      _endpoint = SimulatedEndpointOfALaterProtocolVersion.OnTheCurrentTestsTransport();
      _failureOfTheConnect = (await InvokingAsync(() => _client.ConnectAsync(_endpoint.Address).WaitAsync(Patience))
                                   .Must().ThrowAsync<TessageNotExecutedException>()).Which;
   }

   EndpointSpeaksAnotherProtocolVersionException TheInnerException => _failureOfTheConnect.InnerException.Must().BeAssignableTo<EndpointSpeaksAnotherProtocolVersionException>().Actual;

   protected override async Task DisposeAsyncInternal()
   {
      await _client.DisposeAsync();
      if(_endpoint != null) await _endpoint.DisposeAsync();
   }

   [PCT] public void the_connect_fails_with_a_TessageNotExecutedException_that_says_which_version_each_of_the_two_speaks() =>
      _failureOfTheConnect.Message.Must().Contain($"The endpoint speaks version {SimulatedEndpointOfALaterProtocolVersion.VersionItSpeaks} of Compze's transport protocol and this process speaks version {TheTransportProtocol.Version}");

   [PCT] public void the_failure_says_to_upgrade_the_clients_process_which_speaks_the_older_version() =>
      _failureOfTheConnect.Message.Must().Contain("Upgrade the Compze packages of this process, which speaks the older version.");

   [PCT] public void the_failures_inner_exception_is_an_EndpointSpeaksAnotherProtocolVersionException_that_says_the_clients_process_speaks_the_current_version() =>
      TheInnerException.ThisProcessSpeaks.Must().Be((int)TheTransportProtocol.Version);

   [PCT] public void the_failures_inner_exception_is_an_EndpointSpeaksAnotherProtocolVersionException_that_says_the_endpoint_speaks_the_later_version() =>
      TheInnerException.TheEndpointSpeaks.Must().Be((int)SimulatedEndpointOfALaterProtocolVersion.VersionItSpeaks);

   [PCT] public void the_client_connected_to_the_endpoint_no_more_than_once() => _endpoint.TimesAClientConnected.Must().BeLessThanOrEqualTo(1);

   [PCT] public void over_named_pipes_the_client_never_connected_to_the_endpoint_whose_pipe_name_says_its_version()
   {
      Xunit.Assert.SkipUnless(TestEnv.Transport == Compze.Tests.Infrastructure.Matrix.Transport.NamedPipes, "Only the address of a named pipe says which version its endpoint speaks.");
      _endpoint.TimesAClientConnected.Must().Be(0);
   }
}
