using Compze.Internals.Sql.PostgreSql.Commands;
using Compze.Tessaging._internal.SqlLayer;

namespace Compze.Tessaging.PostgreSql._private;

///<summary>Tells a deadlock victim's failure by PostgreSQL's SQLSTATE 40P01.</summary>
sealed class PgSqlDomainDatabaseFailures : ITessagingSqlLayer.IDomainDatabaseFailures
{
   public string Engine => "PostgreSQL";
   public bool IsDeadlockVictim(Exception failure) => SqlExceptions.PgSql.IsDeadlockVictim(failure);
}
