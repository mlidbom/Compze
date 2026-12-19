using Compze.Threading;
using Compze.Internals.Sql.Common._internal;
using Compze.Internals.Sql.MicrosoftSql._private;
using Compze.Internals.Sql.MicrosoftSql.Connections;

namespace Compze.Internals.Sql.MicrosoftSql.Schema;

///<summary>Runs the supplied schema-creation scripts against its database as a single suppressed-transaction batch — exactly once, on first touch.</summary>
///<remarks>For the domain database an endpoint joins the scripts arrive as <see cref="MsSqlSchemaContribution"/>s, each feature backend's registration<br/>
/// contributing its own — so neither this plumbing nor any composing layer references or enumerates the feature backends.<br/>
/// Creating all tables together up front (before any business transaction takes a lock) is what keeps schema creation off the<br/>
/// hot path of a write/read-locked transaction.</remarks>
public class MsSqlSqlLayerSchemaManager
{
   //Several endpoints joining one domain database create their schemas concurrently - from one process or many - and the
   //scripts' IF-NOT-EXISTS guards are not concurrency-safe DDL. The engine's application lock serializes schema creation
   //across connections and processes. The lock is session-scoped, so a session of the creation's own holds it until it releases
   //it: see SessionScopedLock.
   const string AcquireSchemaCreationLockSql =
      """
      DECLARE @lockResult int;
      EXEC @lockResult = sp_getapplock @Resource = 'Compze.SchemaCreation', @LockMode = 'Exclusive', @LockOwner = 'Session', @LockTimeout = 60000;
      IF @lockResult < 0 THROW 51000, 'Failed to acquire the schema-creation application lock (Compze.SchemaCreation) within 60 seconds.', 1;
      """;

   const string ReleaseSchemaCreationLockSql = "EXEC sp_releaseapplock @Resource = 'Compze.SchemaCreation', @LockOwner = 'Session';";

   ///<summary>The name the database server shows for the session that creates the schema.</summary>
   const string ApplicationNameOfItsSession = "Compze schema creation";

   readonly SessionScopedLock<ICompzeMsSqlConnection> _schemaCreationLock;
   readonly string _schemaCreationSql;
   readonly RunOnce _runOnce = new();

   internal MsSqlSqlLayerSchemaManager(IMsSqlConnectionPool connectionPool, IReadOnlyList<string> schemaCreationScripts)
   {
      _schemaCreationLock = connectionPool.ASessionScopedLock(ApplicationNameOfItsSession,
                                                              session => session.ExecuteNonQuery(AcquireSchemaCreationLockSql),
                                                              session => session.ExecuteNonQuery(ReleaseSchemaCreationLockSql));
      _schemaCreationSql = string.Join($"{Environment.NewLine}{Environment.NewLine}", schemaCreationScripts);
   }

   ///<summary>Creates the schema if this is the first call, or waits until the first call has, blocking the calling thread either way.<br/>
   /// Does nothing when it has no statements to run, as when a test database pool sets the schema up.</summary>
   ///<remarks>Synchronous for every caller, the asynchronous SQL layers' too, which wait for it only once, as the database is first used:<br/>
   /// a call waiting for another's creation then blocks on a signal that the creating thread gives, and neither needs a free thread-pool<br/>
   /// thread. Blocking on an asynchronous creation instead needed one for each of its continuations, while many units of work at once<br/>
   /// could hold every pool thread, each blocked waiting for the creation.</remarks>
   public void EnsureSchemaInitialized()
   {
      if(NothingToCreate) return;
      //todo: (Magnus, 2026-11-24) Restore asynchronous creation for the asynchronous callers, the Tessaging SQL layers, whose
      //   InitAsync now blocks its thread on this once. A synchronous caller must still never block on a creation that runs
      //   asynchronously: it would need a free thread-pool thread for each of the creation's continuations, the starvation described
      //   above. That needs a run-once in Compze.Threading that serves both kinds of caller, which RunOnce,
      //   whose action is synchronous, does not.
      _runOnce.RunIfFirstCall(() => _schemaCreationLock.Holding(session => session.ExecuteNonQuery(_schemaCreationSql)));
   }

   ///<summary>Whether it has no statements to run, as when a test database pool takes them to set the schema up.</summary>
   bool NothingToCreate => _schemaCreationSql.Length == 0;
}
