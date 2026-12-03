using Compze.Tessaging._internal.Transport;
using Compze.DependencyInjection.Abstractions;

using Compze.DependencyInjection;
using Compze.Tessaging._private.Transport.FramedConnections;
using Compze.Tessaging._private.Transport.NamedPipes;
using Compze.Tessaging._private.Transport;

using Compze.Tessaging._internal.Transport.Advertisement;

namespace Compze.Tessaging.Transport.NamedPipes;

public static class NamedPipeEndpointTransportRegistrar
{
   ///<summary>Declares the endpoint's transport protocol: named pipes. Registers the named-pipe endpoint transport client<br/>
   /// (<see cref="IEndpointTransportClient"/>), the endpoint-discovery query transport that runs on it, and the endpoint's one<br/>
   /// transport server (<see cref="IEndpointTransportServer"/>) serving every remotable capability's contributed request handlers —<br/>
   /// the same-machine protocol, with no web stack.</summary>
   public static IComponentRegistrar NamedPipeEndpointTransport(this IComponentRegistrar registrar)
      => registrar.NamedPipeEndpointTransportClient()
                  .EndpointInformationQueryTransportIfNotRegistered()
                  .NamedPipeEndpointTransportServerIfNotRegistered();

   extension(IComponentRegistrar @this)
   {
      ///<summary>Registers the client side of the named-pipe transport for a pure Typermedia client that connects to endpoints.</summary>
      public IComponentRegistrar NamedPipeEndpointTransportClient()
      {
         //review-naming: NamedPipeEndpointTransportClient parallels AspNetCoreEndpointTransportClient.
         return @this.IsRegistered<IEndpointTransportClient>()
                   ? @this
                   : @this.Register(Singleton.For<IEndpointTransportClient>().CreatedBy(() => new FramedConnectionEndpointTransportClient(new NamedPipeConnectionOpener())));
      }
   }

   extension(Endpoints.EndpointBuilder @this)
   {
      ///<summary>Declares the endpoint's transport protocol: named pipes — the same-machine protocol, with no web stack.<br/>
      /// See <see cref="NamedPipeEndpointTransport(IComponentRegistrar)"/>, to which this delegates.</summary>
      public Endpoints.EndpointBuilder NamedPipeEndpointTransport() => @this.TransportProtocol(registrar => registrar.NamedPipeEndpointTransport());
   }
}
