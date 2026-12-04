namespace Compze.DbPool.ServiceClient;

///<summary>The PostgreSQL, MySQL or SQL Server pools of this process found no DbPool service to reserve their databases from, the first<br/>
/// time the process looked for it, within a few seconds: the name of the service's machine doesn't resolve, nothing listens at the<br/>
/// service's address, nothing answered there, or a registry server answers there but no DbPool service announced itself in it. The message<br/>
/// says which, and how to start a service.</summary>
///<remarks>A consumer can catch it to tell its users how to start the service it uses, and to stop trying for the rest of its run. Each<br/>
/// reservation of a process that hasn't found the service yet looks for it again. Once the process has found it, losing it, as when the<br/>
/// service restarts, fails a reservation only after the service has stayed away for 30 seconds, and with another exception.</remarks>
public sealed class DbPoolServiceNotFoundException : Exception
{
   //review-naming: DbPoolServiceNotFoundException, for the failure to find the service at first, apart from the wait for a database.
   internal DbPoolServiceNotFoundException(string message, Exception? cause = null) : base(message, cause) {}
}
