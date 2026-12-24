using Compze.Tests.Infrastructure.Matrix;
using System.Net;
using Compze.DependencyInjection.Abstractions;
using Compze.Internals.Testing;
using Compze.Tessaging.Transport.NamedPipes;
using Compze.Tessaging.Transport.Tcp;
using System.Diagnostics;

namespace Compze.Tests.Infrastructure.Endpoints;

///<summary>Registers the matrix row's transport.</summary>
public static class MatrixTransportRegistrations
{
   extension(IComponentRegistrar @this)
   {
      ///<summary>Composes the active row's endpoint client and server.</summary>
      public IComponentRegistrar RegisterMatrixEndpointTransport() =>
         TestEnv.Transport.RegisterEndpointTransport(@this);
   }

   extension(Transport @this)
   {
      internal IComponentRegistrar RegisterEndpointTransport(IComponentRegistrar registrar) => @this switch
      {
         Transport.NamedPipes => registrar.NamedPipeEndpointTransport(),
         Transport.Tcp => registrar.TcpEndpointTransport(listenAddress: IPAddress.Loopback),
         _ => throw new UnreachableException($"{@this} is not a {nameof(Transport)}.")
      };

      internal IComponentRegistrar RegisterClientTransport(IComponentRegistrar registrar) => @this switch
      {
         Transport.NamedPipes => registrar.NamedPipeEndpointTransportClient(),
         Transport.Tcp => registrar.TcpEndpointTransportClient(),
         _ => throw new UnreachableException($"{@this} is not a {nameof(Transport)}.")
      };
   }
}
