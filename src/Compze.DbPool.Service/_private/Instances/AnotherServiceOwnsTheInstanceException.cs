namespace Compze.DbPool.Service._private.Instances;

///<summary>Why a DbPool service refuses to start: another service owns one of the SQL instances it is configured to own. A SQL instance<br/>
/// has one DbPool service, since the services of a consumer all lend the one pool, under one lock.</summary>
sealed class AnotherServiceOwnsTheInstanceException : Exception
{
   internal AnotherServiceOwnsTheInstanceException(string instance, string lockName, string sessionHoldingTheLock, TimeSpan waited)
      : base($"Another DbPool service owns {instance}: {sessionHoldingTheLock} holds the lock '{lockName}' there, and held it throughout the {waited.TotalSeconds} seconds this service waited for it. A SQL server has one DbPool service: stop the one that owns it, or have this one own other servers.") {}
}
