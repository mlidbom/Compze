using Compze.Internals.Sql.MySql.Commands;
using Compze.Tessaging._internal.SqlLayer;

namespace Compze.Tessaging.MySql._private;

///<summary>Tells a deadlock victim's failure by MySQL's error 1213.</summary>
sealed class MySqlDomainDatabaseFailures : ITessagingSqlLayer.IDomainDatabaseFailures
{
   public string Engine => "MySQL";
   public bool IsDeadlockVictim(Exception failure) => SqlExceptions.MySql.IsDeadlockVictim(failure);
}
