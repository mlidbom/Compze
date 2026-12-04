using System.Net;
using System.Net.Sockets;
using Compze.DbPool.Service.InternalSpecifications.AsAChildProcess;
using Compze.Must;
using Compze.Tests.Infrastructure.XUnit;
using Xunit;

namespace Compze.DbPool.Service.InternalSpecifications.AsALogonTask;

///<summary>A user with no administrator's rights has the service run by a scheduled task of their own, which Windows starts when they log<br/>
/// on, and which runs it with no window: in a console host with no window of its own (<see cref="LogonTask"/>). Here a task named for the<br/>
/// specification runs the service of its pool, started at once rather than at a logon.</summary>
public class A_service_run_by_a_logon_task : DbPoolServiceSpecification
{
   static readonly TimeSpan PatienceWithAStartOrAStop = TimeSpan.FromMinutes(1);

   DirectoryInfo _folder = null!;
   LogonTask _task = null!;
   string _reserved = "";

   public A_service_run_by_a_logon_task() => Assert.SkipUnless(OperatingSystem.IsWindows(), "Scheduled tasks and console hosts are Windows'.");

   FileInfo TheLog => new(Path.Combine(_folder.FullName, "service.log"));

   ///<summary>Starts the service through the task only: a service of this process's own would own the instance under the pool name.</summary>
   protected override async Task InitializeAsyncInternal()
   {
      _folder = Directory.CreateTempSubdirectory("dbpool-service-run-by-a-logon-task-");
      var registryServerPort = AFreePort();
      var configuration = Path.Combine(_folder.FullName, "configuration.json");
      await File.WriteAllTextAsync(configuration, Instance.ConfigurationFileOwningOnlyThis(registryServerPort));
      _task = LogonTask.Named($"Compze.DbPool.Service specification {PoolName}");
      await RemovingTheTaskIfItFailsAsync(async () =>
      {
         var registered = await _task.RegisterAndStartAsync("A DbPool service of a specification.",
                                                            ServiceAsAChildProcess.TheDotnetHost,
                                                            [ServiceAsAChildProcess.TheServicesProgram(), PoolName, "logon-task", "--configuration", configuration]);
         if(registered != 0) throw new InvalidOperationException($"schtasks.exe failed to register or start the task, with exit code {registered}.");
         await TheServiceRunsAsync();
         PointThePoolsAt(new IPEndPoint(IPAddress.Loopback, registryServerPort));
         _reserved = await NewPool().ConnectionStringForAsync("reserved from the service the task runs");
      });
   }

   ///<summary>Runs <paramref name="setUp"/>, the rest of a specification's setup once the task is registered, and ends and removes the task<br/>
   /// if it fails: on threadripper a failed setup's task was left running, and a task left behind starts its service at every logon.</summary>
   protected async Task RemovingTheTaskIfItFailsAsync(Func<Task> setUp)
   {
      try
      {
         await setUp();
      }
      catch
      {
         await EndAndDeleteTheTaskAsync();
         throw;
      }
   }

   async Task EndAndDeleteTheTaskAsync()
   {
      await _task.EndAsync();
      await _task.DeleteAsync();
   }

   protected override async Task DisposeAsyncInternal()
   {
      await ReturnThePoolsAsync();
      await EndAndDeleteTheTaskAsync();
      await SessionHoldingTheLockOnceAsync(it => it == null);
      await base.DisposeAsyncInternal();
      await TheLogClosedAsync();
      _folder.Delete(recursive: true);
   }

   [PCT] public void a_pool_is_given_a_database_of_its_pool() =>
      Instance.DatabaseNamed(_reserved).Must().Satisfy(it => it.StartsWith($"{PoolName}_", StringComparison.Ordinal));

   [PCT] public async Task what_it_writes_goes_to_service_log_beside_its_configuration_file() =>
      (await WhatTheLogSaysAsync()).Must().Satisfy(it => it.Contains(TheLineOfAServiceThatRuns, StringComparison.Ordinal));

   public class once_the_task_is_ended : A_service_run_by_a_logon_task
   {
      SqlSession? _sessionHoldingTheLock;

      protected override async Task InitializeAsyncInternal()
      {
         await base.InitializeAsyncInternal();
         await RemovingTheTaskIfItFailsAsync(async () =>
         {
            await ReturnThePoolsAsync();
            await _task.EndAsync();
            _sessionHoldingTheLock = await SessionHoldingTheLockOnceAsync(it => it == null);
         });
      }

      [PCT] public void the_service_has_released_its_lock_on_the_instance() => _sessionHoldingTheLock.Must().BeNull();
   }

   ///<summary>Waits until the service writes that it runs, as it does once it owns the instance and has announced its endpoint in its registry.</summary>
   async Task TheServiceRunsAsync()
   {
      var deadline = DateTime.UtcNow + PatienceWithAStartOrAStop;
      while(!(await WhatTheLogSaysAsync()).Contains(TheLineOfAServiceThatRuns, StringComparison.Ordinal))
      {
         if(DateTime.UtcNow > deadline) throw new TimeoutException($"The task's service didn't write that it runs within {PatienceWithAStartOrAStop}. It wrote:{Environment.NewLine}{await WhatTheLogSaysAsync()}");
         await Task.Delay(TimeSpan.FromMilliseconds(250));
      }
   }

   const string TheLineOfAServiceThatRuns = "The DbPool service runs";

   ///<summary>The session holding the lock of the pool once <paramref name="condition"/> holds for it, or when <see cref="PatienceWithAStartOrAStop"/><br/>
   /// has run out.</summary>
   async Task<SqlSession?> SessionHoldingTheLockOnceAsync(Func<SqlSession?, bool> condition)
   {
      var deadline = DateTime.UtcNow + PatienceWithAStartOrAStop;
      while(true)
      {
         var session = await Instance.SessionHoldingTheLockOfAsync(PoolName);
         if(condition(session) || DateTime.UtcNow > deadline) return session;
         await Task.Delay(TimeSpan.FromMilliseconds(250));
      }
   }

   ///<summary>What the service wrote to its log, read beside the service, which keeps it open for writing.</summary>
   async Task<string> WhatTheLogSaysAsync()
   {
      if(!TheLog.Exists) return "nothing: there is no service.log";
      await using var log = new FileStream(TheLog.FullName, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
      using var reader = new StreamReader(log);
      return await reader.ReadToEndAsync();
   }

   ///<summary>Waits until the service has closed its log, as it does last, once it has stopped.</summary>
   async Task TheLogClosedAsync()
   {
      var deadline = DateTime.UtcNow + PatienceWithAStartOrAStop;
      while(TheLog.Exists && DateTime.UtcNow < deadline)
      {
         try
         {
            await using var _ = new FileStream(TheLog.FullName, FileMode.Open, FileAccess.ReadWrite, FileShare.None);
            return;
         }
         catch(IOException stillOpen) when(stillOpen.HResult == ErrorSharingViolation)
         {
            await Task.Delay(TimeSpan.FromMilliseconds(250));
         }
      }
   }

   ///<summary>Windows' <c>ERROR_SHARING_VIOLATION</c>, as an <see cref="IOException"/>'s <see cref="Exception.HResult"/>: another process has the<br/>
   /// file open.</summary>
   const int ErrorSharingViolation = unchecked((int)0x80070020);

   static int AFreePort()
   {
      using var listener = new TcpListener(IPAddress.Loopback, 0);
      listener.Start();
      return ((IPEndPoint)listener.LocalEndpoint).Port;
   }
}
