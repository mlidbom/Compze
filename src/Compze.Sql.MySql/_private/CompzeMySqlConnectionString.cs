using MySqlConnector;

namespace Compze.Sql.MySql._private;

///<summary>The connection string every Compze connection to MySQL opens with: the configured one, with the settings Compze<br/>
/// relies on applied.</summary>
///<remarks>MySqlConnector keys its connection pools by connection string, so whatever clears the pool Compze's connections<br/>
/// use, as the MySQL test database pool's registration does with <see cref="MySqlConnection.ClearPool"/> once the <c>DbPool</c> lets<br/>
/// go of a database it lent, must name the pool by this string too.</remarks>
static class CompzeMySqlConnectionString
{
   internal static string From(string configuredConnectionString) =>
      new MySqlConnectionStringBuilder(configuredConnectionString)
      {
         //Compze's connection takes part in an ambient transaction itself, as the transaction's decision: see MySqlTransactionAsTheDecision.
         //MySqlConnector's own enlistment commits only when it is told the outcome, after the participants told before it, and, by default,
         //as an XA transaction, whose prepared state a process dying before the commit leaves on the server, holding its locks until it is
         //resolved by hand.
         AutoEnlist = false
      }.ConnectionString;
}
