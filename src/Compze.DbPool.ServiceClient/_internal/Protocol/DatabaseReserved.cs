using System.Text.Json.Serialization;

namespace Compze.DbPool.ServiceClient._internal.Protocol;

///<summary>The answer to <see cref="ReserveDatabase"/>: the database reserved, or why the service reserved none.</summary>
sealed class DatabaseReserved : AnswerOfTheDbPoolService
{
   [JsonConstructor]
   DatabaseReserved(string databaseName = "", string connectionString = "", string? whyRefused = null) : base(whyRefused)
   {
      DatabaseName = databaseName;
      ConnectionString = connectionString;
   }

   internal static DatabaseReserved Reserved(string databaseName, string connectionString) => new(databaseName, connectionString);

   internal static DatabaseReserved Refused(string whyRefused) => new(whyRefused: whyRefused);

   public string DatabaseName { get; }

   public string ConnectionString { get; }
}
