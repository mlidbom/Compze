using MySqlConnector;

namespace Compze.Sql.MySql._private;

///<summary>The settings every Compze connection to MySQL opens with, besides those of its database's connection source.</summary>
static class CompzeMySqlConnectionSettings
{
   internal static void ApplyTo(MySqlConnectionStringBuilder settings)
   {
      //Compze's connection takes part in an ambient transaction itself, as the transaction's decision: see MySqlTransactionAsTheDecision.
      //MySqlConnector's own enlistment commits only when it is told the outcome, after the participants told before it, and, by default,
      //as an XA transaction, whose prepared state a process dying before the commit leaves on the server, holding its locks until it is
      //resolved by hand.
      settings.AutoEnlist = false;
      //wip: the counter-lock study's third prototype numbers in one command, with user variables between its statements.
      settings.AllowUserVariables = true;
   }
}
