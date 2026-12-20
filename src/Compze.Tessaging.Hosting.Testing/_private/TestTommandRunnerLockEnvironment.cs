using Compze.Tessaging.Endpoints;
using Compze.Tessaging.Endpoints.ExactlyOnce;

namespace Compze.Tessaging.Hosting.Testing._private;

///<summary>Decorates the registered environment to store tommand runner locks in the shared test folder,<br/>
/// separate from the account's production endpoints.</summary>
///<remarks>Only the exactly-once tier runs tommands outside a transaction, and so takes tommand runner locks, and<br/>
/// <see cref="IEndpointEnvironment.ConfigureDomainDatabase"/> is the call an environment gets for that tier alone. The folder is set<br/>
/// as the folder of tests, which an endpoint's own declaration, <see cref="ExactlyOnceEndpointBuilder.StoreTommandRunnerLocksIn"/>,<br/>
/// overrides, wherever it declares it.</remarks>
sealed class TestTommandRunnerLockEnvironment : IEndpointEnvironment
{
   ///<summary>The folder of the tommand runner locks of every testing host's endpoints, which every test process on the machine shares,<br/>
   /// outside its <see cref="TestProcessDirectory"/>. A test process that is killed while an endpoint runs, as when<br/>
   /// a developer stops the debugger, leaves the endpoint's tommand runner open in its database, and only a process in the same lock<br/>
   /// domain takes it over. A lock's files are deleted as it is released, and those of a process that died, at another process's first take.</summary>
   static DirectoryInfo TestTommandRunnerLockFolder => new(Path.Combine(Path.GetTempPath(), "Compze", "Tests", "TommandRunners"));

   readonly IEndpointEnvironment _registeredEnvironment;

   internal TestTommandRunnerLockEnvironment(IEndpointEnvironment registeredEnvironment) =>
      _registeredEnvironment = registeredEnvironment;

   public void Configure(EndpointBuilder endpointBuilder) => _registeredEnvironment.Configure(endpointBuilder);

   public void ConfigureDomainDatabase(ExactlyOnceEndpointBuilder endpointBuilder)
   {
      endpointBuilder.StoreTestTommandRunnerLocksIn(TestTommandRunnerLockFolder);
      _registeredEnvironment.ConfigureDomainDatabase(endpointBuilder);
   }
}
