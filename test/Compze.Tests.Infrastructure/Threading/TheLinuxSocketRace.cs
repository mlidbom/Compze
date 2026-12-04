using Compze.Internals.Testing;
using Compze.Tests.Infrastructure.Matrix;
using Xunit;

namespace Compze.Tests.Infrastructure.Threading;

///<summary>A race in .NET's emulation of synchronous calls on a Linux socket that is non-blocking: now and then such a call waits for a<br/>
/// free thread-pool thread to complete. A socket is non-blocking once anything used it asynchronously, and a PostgreSQL connection's is<br/>
/// from the start: Npgsql connects with the socket non-blocking, and setting it blocking again leaves .NET emulating it on Linux.<br/>
/// Measured 2026-12-03 with every pool thread held: none in 2,400 synchronous round trips of one CI run, one in the next, on<br/>
/// PostgreSQL, and one on MySQL in the tevent store's specifications. Seen 2026-12-04 on a PostgreSQL connection used only<br/>
/// synchronously, in CI run 47237308248. Windows sockets block for real.</summary>
public static class TheLinuxSocketRace
{
   ///<summary>The topic of the race, with what is known and decided of it.</summary>
   public const string Topic = "f524b819fa394b3895c9023481a26c01";

   ///<summary>Skips the current specification on Linux when it runs on a database server, whose connection it has used<br/>
   /// asynchronously: the race would now and then stall it with every thread-pool thread held.</summary>
   public static void SkipOnLinuxWhenTheDatabaseIsAServer()
   {
      if(OperatingSystem.IsLinux() && TestEnv.SqlLayer is SqlLayer.MsSql or SqlLayer.MySql or SqlLayer.PgSql)
         Assert.Skip($"On Linux, a synchronous call on a database connection that was used asynchronously now and then waits for a free thread-pool thread: a race in .NET's socket emulation. Topic {Topic}.");
   }

   ///<summary>Skips the current specification on Linux when it runs on PostgreSQL, whose connections .NET emulates from the start,<br/>
   /// however they are used: the race would now and then stall it with every thread-pool thread held.</summary>
   public static void SkipOnLinuxWhenTheDatabaseIsPostgreSql()
   {
      if(OperatingSystem.IsLinux() && TestEnv.SqlLayer is SqlLayer.PgSql)
         Assert.Skip($"On Linux, Npgsql leaves every connection's socket non-blocking, and a synchronous call on it now and then waits for a free thread-pool thread: a race in .NET's socket emulation. Topic {Topic}.");
   }
}
