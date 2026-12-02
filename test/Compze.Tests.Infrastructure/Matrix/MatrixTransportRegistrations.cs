using System.Net;
using Compze.DependencyInjection.Abstractions;
using Compze.Internals.Testing;
using Compze.Tessaging.Transport.AspNetCore;
using Compze.Tessaging.Transport.NamedPipes;
using Compze.Tessaging.Transport.Tcp;

namespace Compze.Tests.Infrastructure.Matrix;

///<summary>Selects the server or client registration of the matrix row's transport.</summary>
public static class MatrixTransportRegistrations
{
   //review-naming: MatrixTransportRegistrations in the suite's matrix composition.
   extension(IComponentRegistrar @this)
   {
      ///<summary>Composes the active row's endpoint client and server.</summary>
      public IComponentRegistrar CurrentTestsEndpointTransport() =>
         TestEnv.Transport.RegisterEndpointTransport(@this);

      ///<summary>Composes only the active row's client transport.</summary>
      public IComponentRegistrar CurrentTestsEndpointTransportClient() =>
         TestEnv.Transport.RegisterClientTransport(@this);
   }

   extension(Transport @this)
   {
      internal IComponentRegistrar RegisterEndpointTransport(IComponentRegistrar registrar) => @this switch
      {
         Transport.AspNetCore => registrar.AspNetCoreEndpointTransport(),
         Transport.NamedPipes => registrar.NamedPipeEndpointTransport(),
         Transport.Tcp => registrar.TcpEndpointTransport(listenOn: IPAddress.Loopback),
         _ => throw new ArgumentOutOfRangeException(nameof(@this))
      };

      internal IComponentRegistrar RegisterClientTransport(IComponentRegistrar registrar) => @this switch
      {
         Transport.AspNetCore => registrar.AspNetCoreEndpointTransportClient(),
         Transport.NamedPipes => registrar.NamedPipeEndpointTransportClient(),
         Transport.Tcp => registrar.TcpEndpointTransportClient(),
         _ => throw new ArgumentOutOfRangeException(nameof(@this))
      };
   }
}
