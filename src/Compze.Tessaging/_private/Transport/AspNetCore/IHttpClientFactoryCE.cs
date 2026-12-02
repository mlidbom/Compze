using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;

namespace Compze.Tessaging._private.Transport.AspNetCore;

interface IHttpClientFactoryCE
{
   HttpClient CreateClient();
}

static class HttpClientFactoryCERegistrar
{
   ///<summary>Registers the endpoint's one <see cref="IHttpClientFactoryCE"/>. Guarded so that every HTTP transport registration<br/>
   /// demands it itself — a composing layer never registers it.</summary>
   public static IComponentRegistrar HttpClientFactoryCEIfNotRegistered(this IComponentRegistrar registrar)
      => registrar.IsRegistered<IHttpClientFactoryCE>()
            ? registrar
            : registrar.Register(HttpClientFactoryCE.RegisterWith);
}

class HttpClientFactoryCE : IHttpClientFactoryCE
{
   public static void RegisterWith(IComponentRegistrar registrar)
      => registrar.Register(
         Singleton.For<IHttpClientFactoryCE>().CreatedBy(() => new HttpClientFactoryCE()));

   HttpClientFactoryCE() {}

   public HttpClient CreateClient() => new(Handler, disposeHandler: false);

   static readonly SocketsHttpHandler Handler = new()
                                                {
                                                   //todo: Give HTTP the time limits the TCP transport has (Magnus, 2026-11-14: record it, not done now;
                                                   //   HTTP most likely stays as a transport). A call to a machine that vanished is noticed only when the
                                                   //   call's deadline runs out, five minutes by default, where TCP notices in 5 to 10 seconds.
                                                   //   Two changes, which belong together:
                                                   //   - ConnectTimeout of 5 seconds here, as TcpConnectionOpener's patience for a connect.
                                                   //   - A ConnectCallback here that turns TCP keepalive on for each connection, as TcpConnection does:
                                                   //     the operating system then ends a connection to a machine that vanished within about ten
                                                   //     seconds, also while a request awaits its response.
                                                   //   Verify it by holding the across-machines lab's conversation over HTTP while the lab machine is made
                                                   //   to vanish (C-VM-ConverseWhileTheLabMachineVanishes). The lab cannot do that yet: its program
                                                   //   serves over TCP only, and its machine has no ASP.NET Core runtime, by design.
                                                   AllowAutoRedirect = false,
                                                   PooledConnectionLifetime = TimeSpan.FromMinutes(2)
                                                };
}
