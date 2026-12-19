using System.Data.Common;
using Compze.DbPool;
using Compze.Internals.Sql.Common._internal;

namespace Compze.Sql.Testing._private;

///<summary>The <see cref="ConnectionSource"/> of a database a DbPool holds for a reservation, which opens the connections to it, and never tells<br/>
/// its connection string: an <see cref="IReservedDatabase{TConnection}"/>.</summary>
sealed class ReservedDatabaseConnectionSource<TConnection, TSettings> : ConnectionSource<TConnection, TSettings>
   where TConnection : DbConnection
   where TSettings : DbConnectionStringBuilder, new()
{
   readonly IReservedDatabase<TConnection> _database;
   readonly Func<IReservedDatabase<TConnection>, Action<TSettings>, IReservedDatabase<TConnection>> _withConnectionSettings;

   ///<summary>The settings Compze set on its connections.</summary>
   readonly ConnectionSettings<TSettings> _settings;

   readonly Action<TConnection> _clearTheDriversPoolOf;

   ///<summary>The source of <paramref name="database"/>'s connections, whose database's package gives it settings with<br/>
   /// <paramref name="withConnectionSettings"/>, its <c>WithConnectionSettings</c>, and whose driver's pool of a connection's connection string<br/>
   /// <paramref name="clearTheDriversPoolOf"/> clears, such as <c>SqlConnection.ClearPool</c>.</summary>
   internal ReservedDatabaseConnectionSource(IReservedDatabase<TConnection> database, Func<IReservedDatabase<TConnection>, Action<TSettings>, IReservedDatabase<TConnection>> withConnectionSettings, Action<TConnection> clearTheDriversPoolOf)
      : this(database, withConnectionSettings, clearTheDriversPoolOf, ConnectionSettings<TSettings>.None) {}

   ReservedDatabaseConnectionSource(IReservedDatabase<TConnection> database, Func<IReservedDatabase<TConnection>, Action<TSettings>, IReservedDatabase<TConnection>> withConnectionSettings, Action<TConnection> clearTheDriversPoolOf, ConnectionSettings<TSettings> settings)
      : base(clearTheDriversPoolOf)
   {
      _database = database;
      _withConnectionSettings = withConnectionSettings;
      _clearTheDriversPoolOf = clearTheDriversPoolOf;
      _settings = settings;
   }

   protected override TConnection OpenCore() => _database.OpenConnection();

   protected override Task<TConnection> OpenCoreAsync(CancellationToken cancellationToken) => _database.OpenConnectionAsync(cancellationToken);

   internal override ConnectionSettings<TSettings> KnownSettings => _settings;

   protected override ConnectionSource<TConnection, TSettings> NewSourceWith(ConnectionSettings<TSettings> more) =>
      new ReservedDatabaseConnectionSource<TConnection, TSettings>(_withConnectionSettings(_database, more.ApplyTo), _withConnectionSettings, _clearTheDriversPoolOf, _settings.Then(more));

   ///<summary>Leaves them to the pool, which decides when this process lets go of them.</summary>
   internal override void LetGoOfIdleConnections() {}

   public override string ToString() => _database.ToString() ?? "";
}
