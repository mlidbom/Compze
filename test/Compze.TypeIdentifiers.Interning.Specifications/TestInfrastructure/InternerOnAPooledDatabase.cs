using Compze.DbPool;
using Compze.DbPool.MicrosoftSql;
using Compze.DbPool.MySql;
using Compze.DbPool.PostgreSql;
using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.DependencyInjection.Autofac;
using Compze.DependencyInjection.Microsoft;
using Compze.TypeIdentifiers.Interning.MicrosoftSql;
using Compze.TypeIdentifiers.Interning.MicrosoftSql.Wiring;
using Compze.TypeIdentifiers.Interning.MySql;
using Compze.TypeIdentifiers.Interning.MySql.Wiring;
using Compze.TypeIdentifiers.Interning.PostgreSql;
using Compze.TypeIdentifiers.Interning.PostgreSql.Wiring;
using Microsoft.Data.SqlClient;
using MySqlConnector;
using Npgsql;

namespace Compze.TypeIdentifiers.Interning.Specifications.TestInfrastructure;

///<summary>The type-id interner of the running fact's combination, <see cref="EachDatabaseTheoryAttribute"/>: registered in a container of<br/>
/// the combination's, over a database of the combination's server, which a DbPool of its own lends it for <c>reservationName</c>.</summary>
sealed class InternerOnAPooledDatabase : IDisposable
{
   readonly IDbPool _pool;

   ///<summary>The interner over the database, which <paramref name="typeMap"/> identifies types for, and whose clock is <paramref name="clock"/>,<br/>
   /// or the system's.</summary>
   internal InternerOnAPooledDatabase(string reservationName, ITypeMap typeMap, TimeProvider? clock = null)
   {
      var builder = NewContainerBuilder();
      builder.Registrar.Register(Singleton.For<ITypeMap>().Instance(typeMap),
                                 Singleton.For<TimeProvider>().Instance(clock ?? TimeProvider.System));
      switch(EachDatabaseTheoryAttribute.Database)
      {
         case TestInfrastructure.Database.MsSql:
            var msSql = IDbPool.MsSql();
            _pool = msSql;
            var msSqlDatabase = msSql.DatabaseFor(reservationName);
            Database = msSqlDatabase;
            builder.Registrar.Register(Singleton.For<IMsSqlTypeIdInternerDatabase>().Instance(new PooledMsSqlDatabase(msSqlDatabase))).MsSqlTypeIdInterner();
            break;
         case TestInfrastructure.Database.MySql:
            var mySql = IDbPool.MySql();
            _pool = mySql;
            var mySqlDatabase = mySql.DatabaseFor(reservationName);
            Database = mySqlDatabase;
            builder.Registrar.Register(Singleton.For<IMySqlTypeIdInternerDatabase>().Instance(new PooledMySqlDatabase(mySqlDatabase))).MySqlTypeIdInterner();
            break;
         case TestInfrastructure.Database.PgSql:
            var pgSql = IDbPool.PgSql();
            _pool = pgSql;
            var pgSqlDatabase = pgSql.DatabaseFor(reservationName);
            Database = pgSqlDatabase;
            builder.Registrar.Register(Singleton.For<IPgSqlTypeIdInternerDatabase>().Instance(new PooledPgSqlDatabase(pgSqlDatabase))).PgSqlTypeIdInterner();
            break;
         default:
            throw new InvalidOperationException($"{EachDatabaseTheoryAttribute.Database} is no database the interner keeps its tables in.");
      }

      Container = builder.Build();
   }

   ///<summary>The container the interner is registered in.</summary>
   internal IDependencyInjectionContainer Container { get; }

   ///<summary>The database the DbPool lent the interner.</summary>
   internal IReservedDatabase Database { get; }

   internal ITypeIdInterner Interner => Container.Resolve<ITypeIdInterner>();

   internal ITypeIdInternerPersistence Persistence => Container.Resolve<ITypeIdInternerPersistence>();

   public void Dispose()
   {
      Container.Dispose();
      _pool.Dispose();
   }

   static IContainerBuilder NewContainerBuilder() => EachDatabaseTheoryAttribute.Container switch
   {
      TestInfrastructure.Container.Microsoft => new MicrosoftContainerBuilder(),
      TestInfrastructure.Container.Autofac => new AutofacContainerBuilder(),
      _ => throw new InvalidOperationException($"{EachDatabaseTheoryAttribute.Container} is no container the interner is registered in.")
   };

   sealed class PooledMsSqlDatabase : IMsSqlTypeIdInternerDatabase
   {
      readonly IReservedDatabase<SqlConnection> _database;
      internal PooledMsSqlDatabase(IReservedDatabase<SqlConnection> database) => _database = database;
      public SqlConnection OpenConnection(Action<SqlConnectionStringBuilder> itsSettings) => _database.WithConnectionSettings(itsSettings).OpenConnection();
   }

   sealed class PooledMySqlDatabase : IMySqlTypeIdInternerDatabase
   {
      readonly IReservedDatabase<MySqlConnection> _database;
      internal PooledMySqlDatabase(IReservedDatabase<MySqlConnection> database) => _database = database;
      public MySqlConnection OpenConnection(Action<MySqlConnectionStringBuilder> itsSettings) => _database.WithConnectionSettings(itsSettings).OpenConnection();
   }

   sealed class PooledPgSqlDatabase : IPgSqlTypeIdInternerDatabase
   {
      readonly IReservedDatabase<NpgsqlConnection> _database;
      internal PooledPgSqlDatabase(IReservedDatabase<NpgsqlConnection> database) => _database = database;
      public NpgsqlConnection OpenConnection(Action<NpgsqlConnectionStringBuilder> itsSettings) => _database.WithConnectionSettings(itsSettings).OpenConnection();
   }
}
