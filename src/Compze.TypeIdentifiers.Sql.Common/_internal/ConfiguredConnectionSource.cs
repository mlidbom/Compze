using Compze.SystemBX.CollectionsBX.GenericBX;
using Compze.Threading.Tasks;
using Compze.Threading.ResourceAccess;

namespace Compze.TypeIdentifiers.Sql.Common._internal;

///<summary>The <see cref="ConnectionSource"/> of a connection string the application configured, for its own database: the one source of each<br/>
/// connection string in this process, <see cref="For"/>.</summary>
sealed class ConfiguredConnectionSource<TConnection, TSettings> : ConnectionSource<TConnection, TSettings>
   where TConnection : DbConnection, new()
   where TSettings : DbConnectionStringBuilder, new()
{
   static readonly IThreadShared<Dictionary<string, ConfiguredConnectionSource<TConnection, TSettings>>> OfEachConnectionString =
      IThreadShared.New(new Dictionary<string, ConfiguredConnectionSource<TConnection, TSettings>>(StringComparer.Ordinal));

   readonly string _connectionString;
   readonly Action<TConnection> _clearTheDriversPool;

   ConfiguredConnectionSource(string connectionString, Action<TConnection> clearTheDriversPool) : base(clearTheDriversPool)
   {
      _connectionString = connectionString;
      _clearTheDriversPool = clearTheDriversPool;
   }

   ///<summary>The source of <paramref name="connectionString"/>, whose idle connections in the driver's pool<br/>
   /// <paramref name="clearTheDriversPool"/> closes, such as <c>SqlConnection.ClearPool</c>.</summary>
   internal static ConfiguredConnectionSource<TConnection, TSettings> For(string connectionString, Action<TConnection> clearTheDriversPool) =>
      OfEachConnectionString.Locked(it => it.GetOrAdd(connectionString, constructor: () => new ConfiguredConnectionSource<TConnection, TSettings>(connectionString, clearTheDriversPool)));

   protected override TConnection OpenCore()
   {
      var connection = new TConnection { ConnectionString = _connectionString };
      try
      {
         connection.Open();
      }
      catch
      {
         //Opening can fail after the connection opened, such as when the ambient transaction refuses the connection's transaction.
         connection.Dispose();
         throw;
      }

      return connection;
   }

   protected override async Task<TConnection> OpenCoreAsync(CancellationToken cancellationToken)
   {
      var connection = new TConnection { ConnectionString = _connectionString };
      try
      {
         await connection.OpenAsync(cancellationToken).caf();
      }
      catch
      {
         //Opening can fail after the connection opened, such as when the ambient transaction refuses the connection's transaction.
         await connection.DisposeAsync().caf();
         throw;
      }

      return connection;
   }

   internal override ConnectionSettings<TSettings> KnownSettings => ConnectionSettings<TSettings>.Of(_connectionString);

   ///<summary>The source of its connection string with <paramref name="more"/> applied: <see cref="For"/> that connection string.</summary>
   protected override ConnectionSource<TConnection, TSettings> NewSourceWith(ConnectionSettings<TSettings> more) =>
      For(KnownSettings.Then(more).AsConnectionString(), _clearTheDriversPool);

   ///<summary>Closes this process's idle connections in the driver's pool of its connection string, and in those of the sources with other<br/>
   /// settings made of it, such as pools of their own.</summary>
   internal override void LetGoOfIdleConnections()
   {
      using(var connection = new TConnection())
      {
         connection.ConnectionString = _connectionString;
         ClearTheDriversPoolOf(connection);
      }
      foreach(var withOtherSettings in SourcesWithOtherSettings) withOtherSettings.LetGoOfIdleConnections();
   }

   ///<summary>Its connection string, without its password.</summary>
   public override string ToString()
   {
      var withoutThePassword = KnownSettings.AsBuilder();
      withoutThePassword.Remove("Password");
      return withoutThePassword.ConnectionString;
   }
}
