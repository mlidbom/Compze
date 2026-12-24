using Compze.Tessaging.Typermedia.Client._private;
using Compze.Tessaging.Endpoints.Discovery;
using Compze.Tessaging._private.Transport;
using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.Threading.Tasks;

namespace Compze.Tessaging.Typermedia.Client;

///<summary>
/// The pure client — the third composed shape beside the two endpoint types: a navigator and a transport client with no
/// server. An external client application navigates one or more endpoints' typermedia at explicitly known addresses
/// (<see cref="ConnectAsync"/>): it serves nothing, is discovered by nobody, and participates in no registry — request/response
/// through <see cref="Navigator"/> is all it does.
///
/// Composed through <see cref="Build"/>, in its own container: the client declares its transport-client protocol, its
/// serializer, and its own type mappings — the mirror of what the endpoints it navigates map — exactly as a production client
/// application deploys.
///</summary>
public class TypermediaClient : IAsyncDisposable
{
   //todo: Make this client's navigator behave as an endpoint's does. Decided by Magnus, 2026-12-24, cloyt:topic?id=442e484e549549c589260954adaea8ff.
   //   Code that gets an IRemotableTypermediaNavigator can't see which of the two it has. An endpoint's waits for a server, finds a server's next
   //   process, sends again a call that certainly wasn't executed, and asks a tuery once more when its connection is lost (WaitingTypermediaSend,
   //   through TypermediaRouting). This one's calls the address it was given, and throws at once (TypermediaClientRouter).
   //   Proposed: the client declares an IEndpointRegistry, as an endpoint does, both send through WaitingTypermediaSend, the client declares its
   //   handler-availability timeout, and ConnectAsync and Connect go away. A server at a fixed address is a registry that lists that address.
   //   Don't optimize a short-lived program's start for it, unless its slowness is proven to be a real problem.
   readonly IDependencyInjectionContainer _container;
   readonly ITypermediaClientRouter _typermediaClientRouter;

   ///<summary>Navigates the connected endpoints' typermedia.</summary>
   public IRemotableTypermediaNavigator Navigator { get; }

   internal TypermediaClient(IDependencyInjectionContainer container)
   {
      _container = container;
      _typermediaClientRouter = container.RootResolver.Resolve<ITypermediaClientRouter>();
      Navigator = container.RootResolver.Resolve<IRemotableTypermediaNavigator>();
      _typermediaClientRouter.Start();
   }

   ///<summary>Composes a pure client: runs <paramref name="build"/> over the client's builder<br/>
   /// (<see cref="TypermediaClientBuilder"/>), builds the client's container, and returns the client, ready to<br/>
   /// <see cref="ConnectAsync"/> to the endpoints it knows.</summary>
   public static TypermediaClient Build(IContainerBuilder containerBuilder, Action<TypermediaClientBuilder> build)
   {
      var builder = new TypermediaClientBuilder(containerBuilder);
      build(builder);
      return builder.Build();
   }

   ///<summary>Connects to the one endpoint listening at <paramref name="endpointAddress"/> and registers routes for the<br/>
   /// typermedia types it advertises. Call once per known endpoint — a client may navigate several.</summary>
   ///<param name="endpointAddress">Where the endpoint listens.</param>
   ///<param name="cancellationToken">Ends the wait for the endpoint's advertisement, such as from an endpoint that accepted the<br/>
   /// connection and never responds. A cancelled connect registers no routes, and the client can connect again.</param>
   ///<exception cref="OperationCanceledException"><paramref name="cancellationToken"/> was cancelled before the endpoint responded.</exception>
   public async Task ConnectAsync(EndpointAddress endpointAddress, CancellationToken cancellationToken = default)
   {
      try
      {
         await _typermediaClientRouter.ConnectAsync(endpointAddress, cancellationToken).caf();
      }
      catch(PeerExchangeFailedException failure)
      {
         throw failure.CallerException;
      }
   }

   ///<summary>Connects as <see cref="ConnectAsync"/> does, waiting on the calling thread for the endpoint's advertisement: for<br/>
   /// synchronous code that must connect before it navigates, such as code that runs within a synchronous call itself.</summary>
   ///<remarks>It needs no thread-pool thread, as the synchronous calls of <see cref="Navigator"/> don't: it<br/>
   /// connects while every thread of the pool is busy, where waiting on <see cref="ConnectAsync"/> would wait for one to be free.</remarks>
   ///<param name="endpointAddress">Where the endpoint listens.</param>
   ///<param name="cancellationToken">Ends the wait for the endpoint's advertisement, as for <see cref="ConnectAsync"/>.</param>
   ///<exception cref="OperationCanceledException"><paramref name="cancellationToken"/> was cancelled before the endpoint responded.</exception>
   public void Connect(EndpointAddress endpointAddress, CancellationToken cancellationToken = default)
   {
      try
      {
         _typermediaClientRouter.Connect(endpointAddress, cancellationToken);
      }
      catch(PeerExchangeFailedException failure)
      {
         throw failure.CallerException;
      }
   }

   public async ValueTask DisposeAsync()
   {
      _typermediaClientRouter.Stop();
      await _container.DisposeAsync().caf();
   }
}
