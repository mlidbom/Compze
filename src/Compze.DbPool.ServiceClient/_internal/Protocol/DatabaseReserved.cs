namespace Compze.DbPool.ServiceClient._internal.Protocol;

///<summary>The answer to <see cref="ReserveDatabase"/>: the database reserved, or why the service reserved none.</summary>
sealed class DatabaseReserved : AnswerOfTheDbPoolService
{
   internal DatabaseReserved(string databaseName, string connectionString)
   {
      DatabaseName = databaseName;
      ConnectionString = connectionString;
      HasTheSchemaAskedFor = true;
   }

   internal static DatabaseReserved Refused(string whyRefused) => new() { WhyRefused = whyRefused };

   public string DatabaseName { get; private set; } = string.Empty;
   public string ConnectionString { get; private set; } = string.Empty;

   ///<summary>Whether the database has the tables of <see cref="ReserveDatabase.SchemaStatements"/>: false from a service of version 0.3.0<br/>
   /// or older, which lends every database empty, leaving its pool to create them.</summary>
   public bool HasTheSchemaAskedFor { get; private set; }

   DatabaseReserved() {}
}
