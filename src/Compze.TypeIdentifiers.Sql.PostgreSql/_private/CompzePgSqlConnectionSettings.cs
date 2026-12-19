using Npgsql;

namespace Compze.TypeIdentifiers.Sql.PostgreSql._private;

///<summary>The settings every Compze connection to PostgreSQL opens with, besides those of its database's connection source.</summary>
static class CompzePgSqlConnectionSettings
{
   internal static void ApplyTo(NpgsqlConnectionStringBuilder settings) =>
      //Compze's connection takes part in an ambient transaction itself, as the transaction's decision: see PgSqlTransactionAsTheDecision.
      //Npgsql's own enlistment commits as the decision only while it is the transaction's one volatile participant: with another, it
      //prepares a two-phase commit, PREPARE TRANSACTION, which a server refuses unless its max_prepared_transactions allows it.
      settings.Enlist = false;
}
