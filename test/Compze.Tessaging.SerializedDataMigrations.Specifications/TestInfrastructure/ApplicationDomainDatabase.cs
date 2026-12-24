using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.Internals.Testing;
using Compze.SerializedData;
using Compze.Sql.Testing;
using Compze.Tessaging.SerializedDataMigrations.Specifications.TheStoredTypes;
using Compze.Tessaging.Tests.Infrastructure.Matrix;
using Compze.Tests.Infrastructure;
using Compze.Tests.Infrastructure.Matrix;
using Compze.TypeIdentifiers;

namespace Compze.Tessaging.SerializedDataMigrations.Specifications.TestInfrastructure;

///<summary>The domain database of an application, of the current test's persistence layer, which the containers of the application's<br/>
/// builds of version 0 and of version 1 use, one after another, as its deployments do (<see cref="ApplicationBuilds"/>): its endpoints, and<br/>
/// the program that migrates the database's serialized data.</summary>
public abstract class ApplicationDomainDatabase : UniversalTestBase
{
   internal const string DatabaseName = "Office";

   readonly IDependencyInjectionContainer _root;
   readonly List<IDependencyInjectionContainer> _migrationPrograms = [];

   protected ApplicationDomainDatabase()
   {
      var builder = TestEnv.DIContainer.CreateTestingContainerBuilder();
      //The builds compose the database differently, and use it one after another: the pool leaves the schema to them, as production does.
      builder.Registrar.RegisterMatrixDbPoolIfNeeded(TestDatabaseSchemas.CreatedByUsers);
      _root = builder.Build();
   }

   ///<summary>A container builder of the build of <paramref name="version"/>, 0 or 1, cloned from a root whose test database pool every container<br/>
   /// shares: with the build's type map, and as a build of version 0, the version it declares of this assembly's serialized data.</summary>
   protected IContainerBuilder CreateContainerBuilder(int version, ITypeMap? typeMap = null)
   {
      var builder = _root.CreateCloneContainerBuilder();
      builder.Registrar.Register(Singleton.For<ITypeMap>().Instance(typeMap ?? ApplicationBuilds.CreateTypeMap(version)));
      if(version == 0) builder.Registrar.OverrideSerializedDataVersionOfAssemblyContaining<Receipt>(version: 0);
      return builder;
   }

   ///<summary>The migrator of the application's migration program, of the build of version 1: its container declares the domain database, the<br/>
   /// SQL layer of the application's endpoints, and the build's type map, as the program declares them.</summary>
   ///<param name="typeMap">The program's type map: the build's, unless given.</param>
   protected ISerializedDataMigrator CreateMigrator(ITypeMap? typeMap = null)
   {
      var builder = CreateContainerBuilder(ApplicationBuilds.Version1, typeMap);
      builder.Registrar.RegisterMatrixEndpointPersistence(DatabaseName);
      var program = builder.Build();
      _migrationPrograms.Add(program);
      return program.RootResolver.Resolve<ISerializedDataMigrator>();
   }

   ///<summary>The <see cref="InvalidOperationException"/> by which <paramref name="migrate"/> rejects the migration: null if it returns. Any other<br/>
   /// exception it throws fails the specification.</summary>
   protected static async Task<InvalidOperationException?> GetRejectionAsync(Func<Task> migrate)
   {
      try
      {
         await migrate();
         return null;
      }
      catch(InvalidOperationException rejection)
      {
         return rejection;
      }
   }

   protected override async Task DisposeAsyncInternal()
   {
      foreach(var program in _migrationPrograms) await program.DisposeAsync();
      await _root.DisposeAsync();
   }
}
