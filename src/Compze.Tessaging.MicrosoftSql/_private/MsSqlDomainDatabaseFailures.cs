using Compze.Internals.Sql.MicrosoftSql.Commands;
using Compze.Tessaging._internal.SqlLayer;

namespace Compze.Tessaging.MicrosoftSql._private;

///<summary>Tells a deadlock victim's failure by SQL Server's error 1205.</summary>
sealed class MsSqlDomainDatabaseFailures : ITessagingSqlLayer.IDomainDatabaseFailures
{
   public string Engine => "SQL Server";
   public bool IsDeadlockVictim(Exception failure) => SqlExceptions.MsSql.IsDeadlockVictim(failure);
}
