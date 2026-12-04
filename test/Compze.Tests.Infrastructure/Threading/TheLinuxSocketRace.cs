using Compze.Internals.Testing;
using Compze.Tests.Infrastructure.Matrix;
using Xunit;

namespace Compze.Tests.Infrastructure.Threading;

///<summary>A race in .NET's emulation of synchronous calls on a Linux socket that is non-blocking: now and then such a call waits for a<br/>
/// free thread-pool thread to complete. On Linux a database server connection's socket is such a socket however it is used: it is<br/>
/// once anything used it asynchronously, Npgsql connects with it non-blocking, and SqlClient's managed network layer reads<br/>
/// synchronously over asynchronous reads. Measured 2026-12-03 with every pool thread held: none in 2,400 synchronous round trips<br/>
/// of one CI run, one in the next, on PostgreSQL, and one on MySQL in the tevent store's specifications. Seen 2026-12-04 on<br/>
/// connections used only synchronously: PostgreSQL in CI run 47237308248, SQL Server in CI run 47249240259. Windows sockets<br/>
/// block for real.</summary>
public static class TheLinuxSocketRace
{
   ///<summary>The topic of the race, with what is known and decided of it.</summary>
   public const string Topic = "f524b819fa394b3895c9023481a26c01";

   ///<summary>Skips the current specification on Linux when it runs on a database server: the race would now and then stall it<br/>
   /// with every thread-pool thread held, however its connection has been used.</summary>
   public static void SkipOnLinuxWhenTheDatabaseIsAServer()
   {
      if(Environment.GetEnvironmentVariable("COMPZE_TEST_LINUX_SOCKET_RACE") == "1") return;
      if(OperatingSystem.IsLinux() && TestEnv.SqlLayer is SqlLayer.MsSql or SqlLayer.MySql or SqlLayer.PgSql)
         Assert.Skip($"On Linux, a synchronous call on a database server connection now and then waits for a free thread-pool thread: a race in .NET's socket emulation. Topic {Topic}.");
   }
}
