using System.Data.Common;
using Compze.DbPool;
using Compze.Sql.Common._internal;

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
   readonly TSettings _settings;

   ///<summary>The source of <paramref name="database"/>'s connections, whose database's package gives it settings with<br/>
   /// <paramref name="withConnectionSettings"/>, its <c>WithConnectionSettings</c>.</summary>
   internal ReservedDatabaseConnectionSource(IReservedDatabase<TConnection> database, Func<IReservedDatabase<TConnection>, Action<TSettings>, IReservedDatabase<TConnection>> withConnectionSettings)
      : this(database, withConnectionSettings, new TSettings()) {}

   ReservedDatabaseConnectionSource(IReservedDatabase<TConnection> database, Func<IReservedDatabase<TConnection>, Action<TSettings>, IReservedDatabase<TConnection>> withConnectionSettings, TSettings settings)
   {
      _database = database;
      _withConnectionSettings = withConnectionSettings;
      _settings = settings;
   }

   internal override TConnection Open() => _database.OpenConnection();

   internal override Task<TConnection> OpenAsync(CancellationToken cancellationToken) => _database.OpenConnectionAsync(cancellationToken);

   internal override TSettings KnownSettings => new() { ConnectionString = _settings.ConnectionString };

   protected override ConnectionSource<TConnection, TSettings> NewSourceWith(TSettings settings)
   {
      var known = KnownSettings;
      Apply(settings, known);
      return new ReservedDatabaseConnectionSource<TConnection, TSettings>(_withConnectionSettings(_database, it => Apply(settings, it)), _withConnectionSettings, known);
   }

   ///<summary>Leaves them to the pool, which decides when this process lets go of them.</summary>
   internal override void LetGoOfIdleConnections() {}

   public override string ToString() => _database.ToString() ?? "";
}
