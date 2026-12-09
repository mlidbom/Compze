using Compze.Tessaging.Endpoints;
using Compze.Tessaging.Endpoints.ExactlyOnce;

namespace Compze.Tessaging.Hosting.Testing._private;

///<summary>The environment a <see cref="TestingEndpointHost"/> builds each endpoint it hosts in: the one the endpoint is registered in,<br/>
/// whatever that is, with the endpoint's tommand runner locks kept in the folder of the tommand runner locks of tests, never in the<br/>
/// folder of the account running the tests, where the account's production endpoints keep theirs.</summary>
///<remarks>Only the exactly-once tier runs tommands outside a transaction, and so takes tommand runner locks, and<br/>
/// <see cref="IEndpointEnvironment.ConfigureDomainDatabase"/> is the call an environment gets for that tier alone. The folder is set<br/>
/// as the folder of tests, which an endpoint's own declaration, <see cref="ExactlyOnceEndpointBuilder.KeepTheTommandRunnerLocksIn"/>,<br/>
/// overrides, wherever it declares it.</remarks>
sealed class EnvironmentWithTheTommandRunnerLocksOfTests : IEndpointEnvironment
{
   ///<summary>The folder of the tommand runner locks of every testing host's endpoints, which every test process on the machine shares,<br/>
   /// rather than keeping them in its <see cref="TestProcessDirectory"/>. A test process that is killed while an endpoint runs, as when<br/>
   /// a developer stops the debugger, leaves the endpoint's tommand runner open in its database, and only a process in the same lock<br/>
   /// domain takes it over. A lock's files are deleted as it is released, and those of a process that died, at another process's first take.</summary>
   static DirectoryInfo TheFolderOfTheTommandRunnerLocks => new(Path.Combine(Path.GetTempPath(), "Compze", "Tests", "TommandRunners"));

   readonly IEndpointEnvironment _environmentTheEndpointIsRegisteredIn;

   internal EnvironmentWithTheTommandRunnerLocksOfTests(IEndpointEnvironment environmentTheEndpointIsRegisteredIn) =>
      _environmentTheEndpointIsRegisteredIn = environmentTheEndpointIsRegisteredIn;

   public void Configure(EndpointBuilder endpointBuilder) => _environmentTheEndpointIsRegisteredIn.Configure(endpointBuilder);

   public void ConfigureDomainDatabase(ExactlyOnceEndpointBuilder endpointBuilder)
   {
      endpointBuilder.KeepTheTommandRunnerLocksOfTestsIn(TheFolderOfTheTommandRunnerLocks);
      _environmentTheEndpointIsRegisteredIn.ConfigureDomainDatabase(endpointBuilder);
   }
}
