namespace Compze.TypeIdentifiers.Sql.Common._internal;

///<summary>The <see cref="ConnectionSource"/> of a database that the application hosting the type-id interner opens the connections to, with<br/>
/// the settings the interner adds: what the host gives the interner as its database, such as an <c>IMsSqlTypeIdInternerDatabase</c>.</summary>
///<remarks>The host keeps whatever it keeps for the connections it opens, such as the driver's pools of their connection strings, and lets<br/>
/// go of them itself: see <see cref="LetGoOfIdleConnections"/>.</remarks>
sealed class HostOpenedConnectionSource<TConnection, TSettings> : ConnectionSource<TConnection, TSettings>
   where TConnection : DbConnection
   where TSettings : DbConnectionStringBuilder, new()
{
   readonly Func<Action<TSettings>, TConnection> _openWithSettings;
   readonly Action<TConnection> _clearTheDriversPoolOf;

   ///<summary>The settings the interner set on its connections.</summary>
   readonly ConnectionSettings<TSettings> _settings;

   ///<summary>The source of the connections that <paramref name="openWithSettings"/> opens, with the settings its argument sets, and whose<br/>
   /// driver's pool of a connection's connection string <paramref name="clearTheDriversPoolOf"/> clears, such as <c>SqlConnection.ClearPool</c>.</summary>
   internal HostOpenedConnectionSource(Func<Action<TSettings>, TConnection> openWithSettings, Action<TConnection> clearTheDriversPoolOf)
      : this(openWithSettings, clearTheDriversPoolOf, ConnectionSettings<TSettings>.None) {}

   HostOpenedConnectionSource(Func<Action<TSettings>, TConnection> openWithSettings, Action<TConnection> clearTheDriversPoolOf, ConnectionSettings<TSettings> settings)
      : base(clearTheDriversPoolOf)
   {
      _openWithSettings = openWithSettings;
      _clearTheDriversPoolOf = clearTheDriversPoolOf;
      _settings = settings;
   }

   protected override TConnection OpenCore() => _openWithSettings(_settings.ApplyTo);

   ///<summary>The interner opens its connections synchronously, and its host offers it no asynchronous opening.</summary>
   protected override Task<TConnection> OpenCoreAsync(CancellationToken cancellationToken) =>
      throw new NotSupportedException("The type-id interner's host opens its connections synchronously only.");

   internal override ConnectionSettings<TSettings> KnownSettings => _settings;

   protected override ConnectionSource<TConnection, TSettings> NewSourceWith(ConnectionSettings<TSettings> more) =>
      new HostOpenedConnectionSource<TConnection, TSettings>(_openWithSettings, _clearTheDriversPoolOf, _settings.Then(more));

   ///<summary>Leaves them to the host, which opened them.</summary>
   internal override void LetGoOfIdleConnections() {}
}
