using System.IO.Pipes;
using Compze.DependencyInjection;
using Compze.Internals.Testing;
using Compze.Must;
using Compze.Tessaging.TessageBus;
using Compze.Tests.Infrastructure.Matrix;
using Compze.Tests.Infrastructure.XUnit;
using Compze.Tests.SameMachine.EndpointHostProcess;
using Compze.Threading;
using Compze.Tests.Infrastructure.Sql;
using Npgsql;
using Xunit;
using HostProcess = Compze.Tests.SameMachine.EndpointHostProcess.Program;

#pragma warning disable IDE1006 //Reviewed OK: Test Naming Styles

namespace Compze.Tessaging.IntegrationSpecifications.SameMachine;

public partial class Given_a_separate_process_hosting_an_endpoint_discovered_through_a_shared_interprocess_registry
{
   [PCT] public async Task a_new_worker_that_owns_the_database_session_still_waits_for_the_old_process_to_finish_its_outside_handling_attempt()
   {
      Assert.SkipUnless(TestEnv.SqlLayer == SqlLayer.PgSql, "This handover severs PostgreSQL's advisory-lock session.");
      var builder = TestEnv.DIContainer.CreateTestingContainerBuilder();
      builder.Registrar.RegisterMatrixDbPoolIfNeeded();
      await using var poolRoot = builder.Build();
      var database = poolRoot.RootResolver.Resolve<DbPool.IDbPool>().GetDatabase("externally gated tommand worker");
      var sharedDatabase = await database.ShareReservationAsync();
      using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(55));
      var token = timeout.Token;
      var account = _workDirectory.Directory.CreateSubdirectory("account");
      await using var previous = StartWorker();
      await previous.AwaitOutsideWorkerStartupAsync(token);
      var step = new ExternalStepTommand();
      using var original = OpenReceiptPipe();
      await _specificationEndpoint.ServiceLocator.Resolve<IIndependentTommandSender>().SendAsync(step);
      await original.WaitForConnectionAsync(token);
      (await ReadHandlingAttemptAsync(original)).Must().Be((1, 0));
      using var successor = OpenReceiptPipe();
      var successorConnecting = successor.WaitForConnectionAsync(token);

      await using var control = (NpgsqlConnection)await database.OpenIndependentSessionAsync();
      //The previous worker's are the only sessions in this reservation's database that hold a process lock yet.
      int[] severed;
      await using(var sever = control.CreateCommand())
      {
         sever.CommandText = $"SELECT COALESCE(array_agg(pid), '{{}}') FROM ({ProcessLockHolders}) AS the_previous_workers WHERE pg_terminate_backend(pid)";
         severed = (int[])(await sever.ExecuteScalarAsync(token))!;
      }
      severed.Must().NotBeEmpty();

      //The old endpoint has cancelled the invocation, which deliberately stays alive until its receipt arrives.
      using var cancellationWatch = new FileSystemWatcher(_workDirectory.Directory.FullName, $"{step.Id}.stopping");
      var cancelled = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
      cancellationWatch.Created += (_, _) => cancelled.TrySetResult();
      cancellationWatch.EnableRaisingEvents = true;
      await previous.RequestOutsideWorkStopAsync();
      if(!File.Exists(Path.Combine(_workDirectory.Directory.FullName, $"{step.Id}.stopping")))
         await cancelled.Task.WaitAsync(token);
      await using var next = StartWorker();
      await using(var owner = control.CreateCommand())
      {
         owner.CommandText = $"SELECT EXISTS (SELECT pid FROM ({ProcessLockHolders}) AS the_next_workers WHERE pid <> ALL(@severed))";
         owner.Parameters.AddWithValue("severed", severed);
         using var checkAgain = new PeriodicTimer(TimeSpan.FromMilliseconds(20));
         while(await owner.ExecuteScalarAsync(token) is not true)
         {
            next.ThrowIfProcessExited();
            await checkAgain.WaitForNextTickAsync(token);
         }
      }

      //The replacement has acquired actual database ownership. The original handler is still blocked inside its pipe read.
      successorConnecting.IsCompleted.Must().BeFalse();
      await original.WriteAsync(new byte[] { 1 }, token);
      await successorConnecting;
      (await ReadHandlingAttemptAsync(successor)).Must().Be((2, 1));
      await successor.WriteAsync(new byte[] { 1 }, token);
      await _replyTommandGate.AwaitPassedThroughCountEqualToAsync(1, timeout: WaitTimeout.Seconds(30));
      await next.StopOutsideWorkCleanlyAsync(token);

      EndpointHostProcessHandle StartWorker() =>
         EndpointHostProcessHandle.Start(_workDirectory.Directory.Name, _workDirectory.Directory, HostProcess.OutsideWorkComposition, account, sharedDatabase,
            connectionSettings: new NpgsqlConnectionStringBuilder { MaxPoolSize = 1, MinPoolSize = 0 }.ConnectionString);
      NamedPipeServerStream OpenReceiptPipe() => new(step.ReceiptPipe, PipeDirection.InOut, 2, PipeTransmissionMode.Byte, PipeOptions.Asynchronous);

      async Task<(int Number, int Previous)> ReadHandlingAttemptAsync(NamedPipeServerStream pipe)
      {
         var attemptNumbers = new byte[sizeof(int) * 2];
         await pipe.ReadExactlyAsync(attemptNumbers, token);
         return (BitConverter.ToInt32(attemptNumbers, 0), BitConverter.ToInt32(attemptNumbers, sizeof(int)));
      }
   }

   ///<summary>The sessions in the database that hold a process lock: the server shows them as the application Compze's process locks name, and<br/>
   /// PostgreSQL's process locks are advisory locks.</summary>
   const string ProcessLockHolders = """
      SELECT DISTINCT a.pid
      FROM pg_stat_activity a
      JOIN pg_locks l ON a.pid = l.pid
      WHERE a.datname = current_database() AND a.application_name = 'Compze process locks'
        AND l.locktype = 'advisory' AND l.granted
      """;
}
