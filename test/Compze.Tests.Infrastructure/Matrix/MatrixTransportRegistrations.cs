using Compze.DependencyInjection.Abstractions;
using Compze.Internals.Testing;
using Compze.Tessaging.Transport.AspNetCore;
using Compze.Tessaging.Transport.NamedPipes;

namespace Compze.Tests.Infrastructure.Matrix;

///<summary>Selects the server or client registration of the matrix row's transport.</summary>
public static class MatrixTransportRegistrations
{
   //review-naming: MatrixTransportRegistrations in the suite's matrix composition.
   public static IComponentRegistrar CurrentTestsEndpointTransport(this IComponentRegistrar registrar) =>
      TestEnv.Transport.RegisterEndpointTransport(registrar);

   public static IComponentRegistrar CurrentTestsEndpointTransportClient(this IComponentRegistrar registrar) =>
      TestEnv.Transport.RegisterClientTransport(registrar);

   internal static IComponentRegistrar RegisterEndpointTransport(this Transport transport, IComponentRegistrar registrar) => transport switch
   {
      Transport.AspNetCore => registrar.AspNetCoreEndpointTransport(),
      Transport.NamedPipes => registrar.NamedPipeEndpointTransport(),
      _ => throw new ArgumentOutOfRangeException(nameof(transport))
   };

   internal static IComponentRegistrar RegisterClientTransport(this Transport transport, IComponentRegistrar registrar) => transport switch
   {
      Transport.AspNetCore => registrar.AspNetCoreEndpointTransportClient(),
      Transport.NamedPipes => registrar.NamedPipeEndpointTransportClient(),
      _ => throw new ArgumentOutOfRangeException(nameof(transport))
   };
}
