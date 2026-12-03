namespace Compze.DbPool.ServiceClient._internal;

///<summary>The kinds of SQL server a DbPool service lends databases on: it owns at most one instance of each.</summary>
enum SqlEngine
{
   PostgreSql,
   MySql,
   MicrosoftSql
}
