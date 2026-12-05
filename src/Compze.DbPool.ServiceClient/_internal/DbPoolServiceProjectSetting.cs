namespace Compze.DbPool.ServiceClient._internal;

///<summary>The build property that points a test project's PostgreSQL, MySQL and SQL Server pools at a DbPool service, <see cref="Name"/>:<br/>
/// the machine and port the service listens at, such as <c>192.168.0.11:7531</c>. Without it, the pools reserve from the service at<br/>
/// <see cref="DefaultPort"/> of their own machine.</summary>
static class DbPoolServiceProjectSetting
{
   internal static string Name => "CompzeDbPoolService";

   ///<summary>The port a service listens at unless it is configured otherwise: where a pool finds a service on its own machine when its<br/>
   /// project's setting names none.</summary>
   internal static int DefaultPort => 7531;
}
