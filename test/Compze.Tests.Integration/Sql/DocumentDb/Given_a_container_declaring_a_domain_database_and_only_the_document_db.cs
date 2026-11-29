using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.DocumentDb.MicrosoftSql.Wiring;
using Compze.DocumentDb.MySql.Wiring;
using Compze.DocumentDb.PostgreSql.Wiring;
using Compze.DocumentDb.Sqlite.Wiring;
using Compze.DocumentDb.Wiring;
using Compze.Hosting.Testing;
using Compze.Hosting.Testing.Wiring;
using Compze.Internals.Testing;
using Compze.Must;
using Compze.Sql.MicrosoftSql.Wiring;
using Compze.Sql.MySql.Wiring;
using Compze.Sql.PostgreSql.Wiring;
using Compze.Sql.Sqlite;
using Compze.Sql.Sqlite.Wiring;
using Compze.Tests.Common;
using Compze.Tests.Common.Sql.DocumentDb;
using Compze.Tests.Infrastructure;
using Compze.Tests.Infrastructure.XUnit;
using Compze.TypeIdentifiers.Interning.Sqlite.Wiring;

#pragma warning disable IDE1006 //Reviewed OK: Test Naming Styles

namespace Compze.Tests.Integration.Sql.DocumentDb;

///<summary>A container that declares a domain database of the current test's persistence layer, and the document db's sql layer for it, the<br/>
/// way a consumer declares them: the database's public registrar extension, then the sql layer. It has no tevent store and no Tessaging, whose<br/>
/// sql layers would register the type-id interner the document db uses too.</summary>
public class Given_a_container_declaring_a_domain_database_and_only_the_document_db : UniversalTestBase
{
   const string DomainDatabase = "document-db-alone";

   readonly IDependencyInjectionContainer _container = BuildTheContainer();
   readonly User _user = new() { Email = "saved.in.a.document.db.alone@nodomain.not" };

   static IDependencyInjectionContainer BuildTheContainer()
   {
      var builder = TestEnv.DIContainer.CreateTestingContainerBuilder();
      DeclareTheDomainDatabaseAndTheDocumentDbsSqlLayer(builder.Registrar)
         .RequireCommonTestTypeMappings()
         .DocumentDb();
      return builder.Build();
   }

   static IComponentRegistrar DeclareTheDomainDatabaseAndTheDocumentDbsSqlLayer(IComponentRegistrar registrar) =>
      TestEnv.SqlLayer switch
      {
         SqlLayer.MsSql        => registrar.MsSqlDomainDatabase(DomainDatabase).MsSqlDocumentDbSqlLayer(),
         SqlLayer.MySql        => registrar.MySqlDomainDatabase(DomainDatabase).MySqlDocumentDbSqlLayer(),
         SqlLayer.PgSql        => registrar.PgSqlDomainDatabase(DomainDatabase).PgSqlDocumentDbSqlLayer(),
         //On sqlite the type-id interner keeps a database of its own, which a consumer declares beside the domain database.
         SqlLayer.Sqlite       => registrar.SqliteDomainDatabase(DomainDatabase).SqliteTypeIdInterner(new SqliteDomainDatabase(DomainDatabase)).SqliteDocumentDbSqlLayer(),
         SqlLayer.SqliteMemory => registrar.SqliteMemoryDomainDatabase(DomainDatabase).SqliteTypeIdInterner(new SqliteDomainDatabase(DomainDatabase)).SqliteDocumentDbSqlLayer(),
         _                     => throw new ArgumentOutOfRangeException(nameof(SqlLayer), TestEnv.SqlLayer, null)
      };

   protected override async Task DisposeAsyncInternal() => await _container.DisposeAsync();

   public class after_a_unit_of_work_saves_a_user : Given_a_container_declaring_a_domain_database_and_only_the_document_db
   {
      public after_a_unit_of_work_saves_a_user() => _container.ExecuteUnitOfWork(unitOfWork => unitOfWork.DocumentDbUpdater().Save(_user));

      [PCT] public void a_scope_after_it_gets_the_user_with_its_email() =>
         _container.ExecuteInIsolatedScope(scope => scope.DocumentDbReader().Get<User>(_user.Id)).Email.Must().Be(_user.Email);
   }
}
