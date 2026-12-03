namespace Compze.DbPool.ServiceClient._internal;

///<summary>The registry a DbPool service keeps on the registry server it runs itself, and announces its endpoint in: what a client<br/>
/// opens on that server to find the endpoint, wherever it listens since the service last started.</summary>
static class DbPoolServiceRegistry
{
   internal static string Name => "Compze.DbPool";

   ///<summary>The port the service's registry server listens at unless the service is configured otherwise: where a pool finds a service<br/>
   /// on its own machine when it is configured with no address.</summary>
   internal static int DefaultPort => 7531;

   ///<summary>The environment variable that points the pools of a process at a service: the machine and port of its registry server, such<br/>
   /// as <c>threadripper:7531</c>.</summary>
   internal const string AddressVariable = "COMPOSABLE_DBPOOL_SERVICE";
}
