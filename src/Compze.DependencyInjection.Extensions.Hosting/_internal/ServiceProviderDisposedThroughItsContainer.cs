using Compze.DependencyInjection.Abstractions;
using Microsoft.Extensions.DependencyInjection;

namespace Compze.DependencyInjection.Extensions.Hosting._internal;

///<summary>The service provider that a Compze container's service provider factory hands a host, such as a generic host: it<br/>
/// serves the services of the container's underlying service provider, and disposing it disposes the Compze container.</summary>
///<remarks>A host disposes the service provider it was given when it is disposed. The underlying service provider, disposed directly,<br/>
/// would bypass the Compze container's disposal, and with it what the container does before it disposes its components, such as<br/>
/// finishing the asynchronous disposals of the scopes of synchronous runs, and refusing a synchronous disposal that would leave a<br/>
/// component that requires asynchronous disposal undisposed.</remarks>
sealed class ServiceProviderDisposedThroughItsContainer : IServiceProvider, IKeyedServiceProvider, ISupportRequiredService, IDisposable, IAsyncDisposable
{
   readonly IKeyedServiceProvider _underlyingServiceProvider;
   readonly IDependencyInjectionContainer _container;

   ///<param name="underlyingServiceProvider">The service provider of the container that underlies <paramref name="container"/>, which<br/>
   /// <paramref name="container"/> disposes.</param>
   ///<param name="container">The Compze container whose services <paramref name="underlyingServiceProvider"/> serves.</param>
   internal ServiceProviderDisposedThroughItsContainer(IKeyedServiceProvider underlyingServiceProvider, IDependencyInjectionContainer container)
   {
      _underlyingServiceProvider = underlyingServiceProvider;
      _container = container;
   }

   public object? GetService(Type serviceType) => _underlyingServiceProvider.GetService(serviceType);

   public object GetRequiredService(Type serviceType) => _underlyingServiceProvider.GetRequiredService(serviceType);

   public object? GetKeyedService(Type serviceType, object? serviceKey) => _underlyingServiceProvider.GetKeyedService(serviceType, serviceKey);

   public object GetRequiredKeyedService(Type serviceType, object? serviceKey) => _underlyingServiceProvider.GetRequiredKeyedService(serviceType, serviceKey);

   public void Dispose() => _container.Dispose();

   public ValueTask DisposeAsync() => _container.DisposeAsync();
}
