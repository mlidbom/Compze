using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.Hosting;
using Compze.Hosting.Testing;
using Compze.Hosting.Testing.Wiring;
using Compze.Internals.Testing;
using Compze.Must;
using Compze.Tessaging.Endpoints;
using Compze.Tessaging.Endpoints.ExactlyOnce;
using Compze.Tessaging.Sqlite.Wiring;
using Compze.Tessaging.TessageBus;
using Compze.Tessaging.TessageTypes;
using Compze.Tests.Infrastructure;
using Compze.Tests.Infrastructure.XUnit;
using Compze.Threading;
using Compze.Threading.Testing;

#pragma warning disable IDE1006 //Reviewed OK: Test Naming Styles

namespace Compze.Tests.Integration.Sql.Sqlite;

///<summary>An exactly-once endpoint whose environment declares its domain database by its file, in a fresh folder of its own, and<br/>
/// nothing that gives a connection string a name, which has sent itself a tommand for a deferred handler: one its inbox handles,<br/>
/// once the send has committed, so that the tommand goes through the endpoint's outbox and inbox.</summary>
public class Given_an_exactly_once_endpoint_on_a_SQLite_domain_database_declared_by_its_file : UniversalTestBase
{
   static readonly WaitTimeout HandlingTimeout = WaitTimeout.Seconds(30);

   readonly DirectoryInfo _folder = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), "compze-sqlite-domain-database-file", Guid.NewGuid().ToString("N")));
   readonly IThreadGate _handledGate = IThreadGate.NewOpen(HandlingTimeout, nameof(_handledGate));
   readonly IEndpointHost _host;
   readonly ExactlyOnceEndpoint _endpoint;

   FileInfo DatabaseFile => new(Path.Combine(_folder.FullName, "Accounts.sqlite"));

   IReadOnlyList<string> NamesOfTheFilesInTheFolder => [.._folder.GetFiles().Select(it => it.Name)];

   public Given_an_exactly_once_endpoint_on_a_SQLite_domain_database_declared_by_its_file()
   {
      _host = EndpointHost.Production.Create(() => TestEnv.DIContainer.CreateTestingContainerBuilder()
                                                          ._mutate(it => it.Registrar.CurrentTestsSerializersIfNotClonedContainer()),
                                             new EnvironmentDeclaringTheDomainDatabaseByItsFile(DatabaseFile));

      _endpoint = _host.RegisterEndpoint(new AccountsEndpointDeclaration(this));
   }

   protected override async Task InitializeAsyncInternal()
   {
      await _host.StartAsync();
      await _endpoint.ServiceLocator.Resolve<IIndependentTommandSender>().SendAsync(new RegisterAccount());
      await _handledGate.AwaitPassedThroughCountEqualToAsync(1, HandlingTimeout);
   }

   protected override async Task DisposeAsyncInternal()
   {
      await _host.DisposeAsync();
      if(_folder.Exists) _folder.Delete(recursive: true);
   }

   [PCT] public void the_endpoints_inbox_handled_the_tommand() => _handledGate.Passed.Must().Be(1);

   [PCT] public void the_domain_database_is_its_file() => NamesOfTheFilesInTheFolder.Must().Contain("Accounts.sqlite");

   [PCT] public void the_peer_registrys_database_is_a_file_beside_the_domain_databases_file() =>
      NamesOfTheFilesInTheFolder.Must().Contain("Accounts.PeerRegistry.sqlite");

   [PCT] public void the_type_id_interners_database_is_a_file_beside_the_domain_databases_file() =>
      NamesOfTheFilesInTheFolder.Must().Contain("Accounts.TypeIdInterner.sqlite");

   ///<summary>The environment whose database binding is this specification's point: the domain database declared by its file, as the<br/>
   /// endpoints' documentation declares it, plus the current test's transport.</summary>
   class EnvironmentDeclaringTheDomainDatabaseByItsFile : IEndpointEnvironment
   {
      readonly FileInfo _databaseFile;

      internal EnvironmentDeclaringTheDomainDatabaseByItsFile(FileInfo databaseFile) => _databaseFile = databaseFile;

      public void Configure(EndpointBuilder endpointBuilder) =>
         endpointBuilder.TransportProtocol(registrar => registrar.CurrentTestsEndpointTransport());

      public void ConfigureDomainDatabase(ExactlyOnceEndpointBuilder endpointBuilder) =>
         endpointBuilder.SqliteDomainDatabase(_databaseFile);
   }

   class AccountsEndpointDeclaration : ExactlyOnceEndpointDeclaration<AccountsEndpointDeclaration>, IEndpointIdentity
   {
      public static string Name => "Accounts";
      public static EndpointId Id { get; } = new(Guid.Parse("5E0B2C7A-91D4-4F3B-8A6E-3C1F27D84B90"));

      readonly Given_an_exactly_once_endpoint_on_a_SQLite_domain_database_declared_by_its_file _specification;
      internal AccountsEndpointDeclaration(Given_an_exactly_once_endpoint_on_a_SQLite_domain_database_declared_by_its_file specification) => _specification = specification;

      protected override void RegisterComponents(IComponentRegistrar registrar) => registrar.RequireIntegrationTestTypeMappings();

      protected override void RegisterDeferredTommandHandlers(IDeferredTommandHandlerRegistrar handle) => handle
         .ForTommand((RegisterAccount _, IUnitOfWorkResolver _) => _specification._handledGate.AwaitPassThroughAsync());
   }

   protected internal class RegisterAccount : Remotable.ExactlyOnce.Tommand;
}
