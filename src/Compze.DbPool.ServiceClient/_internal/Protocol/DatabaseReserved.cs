namespace Compze.DbPool.ServiceClient._internal.Protocol;

///<summary>The answer to <see cref="ReserveDatabase"/>: the database reserved, or why the service reserved none.</summary>
sealed class DatabaseReserved : AnswerOfTheDbPoolService
{
   internal DatabaseReserved(string databaseName, string connectionString)
   {
      DatabaseName = databaseName;
      ConnectionString = connectionString;
   }

   internal static DatabaseReserved Refused(string whyRefused) => new() { WhyRefused = whyRefused };

   public string DatabaseName { get; private set; } = string.Empty;
   public string ConnectionString { get; private set; } = string.Empty;

   DatabaseReserved() {}
}
