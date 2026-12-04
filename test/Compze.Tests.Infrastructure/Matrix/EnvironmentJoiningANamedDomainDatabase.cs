using Compze.Tessaging.Endpoints;
using Compze.Tessaging.Endpoints.ExactlyOnce;

namespace Compze.Tests.Infrastructure.Matrix;

///<summary>A host's <see cref="IEndpointEnvironment"/>, except that the exactly-once endpoint joins the domain database named<br/>
/// <paramref name="databaseName"/>, which other endpoints may join too, instead of one of its own: several endpoints storing side by side<br/>
/// in one domain database, with the current test's storage layers.</summary>
public class EnvironmentJoiningANamedDomainDatabase(IEndpointEnvironment environment, string databaseName) : IEndpointEnvironment
{
   readonly IEndpointEnvironment _environment = environment;
   readonly string _databaseName = databaseName;

   public void Configure(EndpointBuilder endpointBuilder) => _environment.Configure(endpointBuilder);

   public void ConfigureDomainDatabase(ExactlyOnceEndpointBuilder endpointBuilder) =>
      endpointBuilder.ConfigurePersistence(registrar => registrar.CurrentTestsEndpointPersistence(connectionStringName: _databaseName));
}
