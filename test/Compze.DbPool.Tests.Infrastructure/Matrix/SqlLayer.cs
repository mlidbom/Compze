namespace Compze.DbPool.Tests.Infrastructure.Matrix;

///<summary>A database engine DbPool lends databases of, as its specifications run on it: the dimension of the <see cref="XUnit.PCTAttribute"/>
/// matrix.</summary>
public enum SqlLayer
{
   MsSql = 1,
   MySql = 2,
   PgSql = 3,
   Sqlite = 4,
   SqliteMemory = 5
}
