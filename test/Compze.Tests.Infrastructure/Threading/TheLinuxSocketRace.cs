using Compze.Internals.Testing;
using Compze.Tests.Infrastructure.Matrix;
using Xunit;

namespace Compze.Tests.Infrastructure.Threading;

///<summary>A race in .NET's emulation of synchronous calls on a Linux socket that has been used asynchronously, as a database connection's<br/>
/// is once anything used it so: now and then such a call waits for a free thread-pool thread to complete. Measured 2026-12-03 with<br/>
/// every pool thread held: none in 2,400 synchronous round trips of one CI run, one in the next, on PostgreSQL, and one on MySQL in<br/>
/// the tevent store's specifications. A connection used only synchronously never waited. Windows sockets block for real.</summary>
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
}
