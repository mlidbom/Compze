using System.Collections.Concurrent;
using System.Diagnostics.Tracing;
using Compze.DependencyInjection;
using Compze.Internals.SystemCE.ThreadingCE.TasksCE;
using Compze.Internals.Testing;
using Compze.Must;
using Compze.Sql.MicrosoftSql._internal;
using Compze.Tests.Infrastructure;
using Compze.Tests.Infrastructure.Matrix;
using Compze.Tests.Infrastructure.XUnit;
using Microsoft.Data.SqlClient;
using Xunit;

namespace Compze.Sql.InternalSpecifications;

///<summary>wip: an experiment of the hunt for garbled SQL Server statements. Commands run beside a thread that enables and disables<br/>
/// SqlClient's EventSource, as an EventListener does as it is created and disposed.</summary>
public class SqlClientEventSourceTogglingExperiment : UniversalTestBase
{
   const int CommandThreads = 4;
   static readonly TimeSpan RunFor = TimeSpan.FromSeconds(10);

   sealed class EnablesSqlClientsEventSource : EventListener
   {
      protected override void OnEventSourceCreated(EventSource eventSource)
      {
         if(eventSource.Name == "Microsoft.Data.SqlClient.EventSource") EnableEvents(eventSource, EventLevel.Informational, (EventKeywords)1);
      }
   }

   [PCT] public async Task commands_beside_a_listener_created_and_disposed_over_and_over() => await RunCommandsBeside(toggle: true);

   [PCT] public async Task commands_beside_a_listener_that_stays() => await RunCommandsBeside(toggle: false);

   static async Task RunCommandsBeside(bool toggle)
   {
      if(TestEnv.SqlLayer != SqlLayer.MsSql) Assert.Skip("SqlClient only.");
      await using var database = DomainDatabaseOnTheCurrentSqlLayer.Named(nameof(SqlClientEventSourceTogglingExperiment));
      var pool = database.Container.Resolve<IMsSqlConnectionPool>();
      using var stays = toggle ? null : new EnablesSqlClientsEventSource();
      using var stop = new CancellationTokenSource(RunFor);
      var toggles = 0L;
      var commands = 0L;
      var failures = new ConcurrentQueue<string>();
      var toggler = TaskCE.RunOnDedicatedThreadAsync(() =>
      {
         while(toggle && !stop.IsCancellationRequested)
         {
            using(new EnablesSqlClientsEventSource()) Interlocked.Increment(ref toggles);
         }
      });
      var runners = Enumerable.Range(0, CommandThreads).Select(_ => TaskCE.RunOnDedicatedThreadAsync(() =>
      {
         while(!stop.IsCancellationRequested)
         {
            try
            {
               pool.ExecuteScalar("SELECT 1");
               Interlocked.Increment(ref commands);
            }
            catch(SqlException failure)
            {
               failures.Enqueue(failure.Message);
            }
         }
      })).ToList();
      await toggler;
      await Task.WhenAll(runners);
      TestContext.Current.SendDiagnosticMessage($"toggle {toggle}: {toggles} toggles, {commands} commands, {failures.Count} failures");
      new { toggles, commands, failures = failures.GroupBy(it => it).Select(it => $"{it.Count()} x {it.Key}").ToList() }.Must().Satisfy(it => it.failures.Count == 0);
   }
}
