using TheServicesProgram = Compze.DbPool.Service._private.Program;

namespace Compze.Tests.DbPoolService.ChildProcess.Internals;

///<summary>The DbPool service's program as the service's specifications run it as a child process: <c>&lt;pool name&gt; run …</c> does what<br/>
/// <c>compze-dbpool-service run …</c> does, for a pool of the specification's own. No configuration file or command line of the service can<br/>
/// name a pool, and the specification's child must run beside the service that owns the SQL instances, as the specifications' other<br/>
/// services do.</summary>
static class Program
{
   static Task<int> Main(string[] args) => args is [var poolName, .. var commandOfTheService]
                                              ? TheServicesProgram.RunAsync(commandOfTheService, poolName)
                                              : throw new ArgumentException("Usage: <pool name> run [the options of compze-dbpool-service run]", nameof(args));
}
