using Compze.DependencyInjection.Abstractions;
using Compze.Tessaging.Endpoints;
using Compze.Tessaging.Endpoints.ExactlyOnce;

namespace Compze.Tessaging.Tests.Infrastructure.Matrix;

///<summary>A host's <see cref="IEndpointEnvironment"/>, except that the exactly-once endpoint joins the domain database named<br/>
/// <paramref name="databaseName"/>, which other endpoints may join too, instead of one of its own: several endpoints storing side by side<br/>
/// in one domain database.</summary>
///<param name="environment">The host's own.</param>
///<param name="databaseName">The domain database's name.</param>
///<param name="registerFurtherSqlLayers">Registers the sql layers of what else the endpoint uses its domain database for, such as stores.</param>
public class NamedDomainDatabaseEnvironment(IEndpointEnvironment environment, string databaseName, Action<IComponentRegistrar>? registerFurtherSqlLayers = null) : IEndpointEnvironment
{
   readonly IEndpointEnvironment _environment = environment;
   readonly string _databaseName = databaseName;
   readonly Action<IComponentRegistrar>? _registerFurtherSqlLayers = registerFurtherSqlLayers;

   public void Configure(EndpointBuilder endpointBuilder) => _environment.Configure(endpointBuilder);

   public void ConfigureDomainDatabase(ExactlyOnceEndpointBuilder endpointBuilder) =>
      endpointBuilder.ConfigurePersistence(registrar =>
      {
         registrar.RegisterMatrixEndpointPersistence(connectionStringName: _databaseName);
         _registerFurtherSqlLayers?.Invoke(registrar);
      });
}
