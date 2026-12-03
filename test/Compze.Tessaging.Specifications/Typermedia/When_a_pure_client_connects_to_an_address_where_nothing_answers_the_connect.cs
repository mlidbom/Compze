using Compze.Internals.Testing;
using Compze.Must;
using Compze.Tessaging.Endpoints.Discovery;
using Compze.Tessaging.Typermedia;
using Compze.Tessaging.Typermedia.Client;
using Compze.Tests.Infrastructure;
using Compze.Tests.Infrastructure.Matrix;
using Compze.Tests.Infrastructure.XUnit;
using static Compze.Must.MustActions;

namespace Compze.Tessaging.Specifications.Typermedia;

///<summary>A pure client (<see cref="TypermediaClient"/>) connecting to an address where nothing answers the connect, as<br/>
/// when the machine there has vanished: it was paused, turned off or cut off from the network.</summary>
///<remarks>The address is 192.0.2.1, in TEST-NET-1 (RFC 5737), for each transport that connects over TCP: it is reserved<br/>
/// for documentation and never assigned, so nothing anywhere answers a connect to it. This machine's network and CI's runners drop such a connect silently, which<br/>
/// is what has the connect timeout end it. A network that reports the address unreachable fails the connect sooner, as<br/>
/// not executed too, so the specification holds there as well, without exercising the connect timeout.<br/>
/// A local listener that never accepts would not do: the operating system completes the connect for it, and on Windows<br/>
/// refuses a connect once its queue of connects is full.</remarks>
public class When_a_pure_client_connects_to_an_address_where_nothing_answers_the_connect : UniversalTestBase
{
   static EndpointAddress AddressNothingAnswersAt => new(new Uri($"{SchemeOfTheCurrentTestsTransport}://192.0.2.1:8080/"));
   static string SchemeOfTheCurrentTestsTransport => TestEnv.Transport == Compze.Tests.Infrastructure.Matrix.Transport.Tcp ? "compze.tcp" : "http";
   static readonly TimeSpan ConnectTimeout = TimeSpan.FromSeconds(5);
   ///<summary>For a timer that fires late on a loaded machine. Without the connect timeout, Windows gives up the connect<br/>
   /// after 21 seconds, and Linux after over two minutes.</summary>
   static readonly TimeSpan Margin = TimeSpan.FromSeconds(5);

   readonly TypermediaClient _client;

   public When_a_pure_client_connects_to_an_address_where_nothing_answers_the_connect() =>
      _client = TypermediaClient.Build(TestEnv.DIContainer.CreateTestingContainerBuilder(),
                                       builder =>
                                       {
                                          builder.ConfigureTransport(registrar => registrar.CurrentTestsEndpointTransportClient())
                                                 .ConfigureSerializer(registrar => registrar.CurrentTestsSerializersIfNotClonedContainer());
                                       });

   protected override async Task DisposeAsyncInternal() => await _client.DisposeAsync();

   [PCT] public async Task the_connect_fails_with_TessageNotExecutedException_once_the_five_second_connect_timeout_runs_out()
   {
      Xunit.Assert.SkipWhen(TestEnv.Transport == Compze.Tests.Infrastructure.Matrix.Transport.NamedPipes, "A named pipe's address is on this machine, which can't vanish from itself.");
      await InvokingAsync(() => _client.ConnectAsync(AddressNothingAnswersAt).WaitAsync(ConnectTimeout + Margin))
           .Must().ThrowAsync<TessageNotExecutedException>();
   }
}
