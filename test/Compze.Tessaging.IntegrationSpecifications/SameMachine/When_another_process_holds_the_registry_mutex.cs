using System.IO.Pipes;
using Compze.Tests.Infrastructure;
using Compze.Tessaging.Tests.Infrastructure.Hosting;
using Compze.Tests.Infrastructure.XUnit;
using Compze.xUnitBDD;

namespace Compze.Tessaging.IntegrationSpecifications.SameMachine;

public class When_another_process_holds_the_registry_mutex : UniversalTestBase
{
   const string RegistryDirectoryVariable = "COMPZE_MEMBERSHIP_WAIT_SPECIFICATION_REGISTRY_DIRECTORY";

   ///<summary>Disposed with the specification, not in its body: a failure to delete the registry's directory must not hide what failed in the body.</summary>
   readonly TemporaryEndpointRegistry _registry = new();

   protected override void DisposeInternal() => _registry.Dispose();

   [XF] public async Task cancelling_the_membership_wait_returns_before_the_initial_snapshot_can_be_read()
   {
      var pipeName = _registry.Directory.Name;
      using var pipeCancellation = new CancellationTokenSource(TimeSpan.FromSeconds(15));
      await using var pipe = new NamedPipeServerStream(pipeName, PipeDirection.InOut, 1, PipeTransmissionMode.Byte, PipeOptions.Asynchronous);
      await using var child = ExplicitTestProcess.Start(typeof(MutexHolderProcess), nameof(MutexHolderProcess.hold_the_registry_mutex_until_the_parent_releases_it),
                                                               new Dictionary<string, string> { [RegistryDirectoryVariable] = _registry.Directory.FullName });
      await pipe.WaitForConnectionAsync(pipeCancellation.Token);
      await pipe.ReadExactlyAsync(new byte[1], pipeCancellation.Token);
      try
      {
         using var cancellation = new CancellationTokenSource(TimeSpan.FromMilliseconds(100));
         await Task.Run(() => _registry.Registry.AwaitPossibleMembershipChange(TimeSpan.FromMinutes(1), cancellation.Token)).WaitAsync(TimeSpan.FromSeconds(3));
      }
      finally { await pipe.WriteAsync(new byte[1], pipeCancellation.Token); }
   }

   ///<summary>What the other process runs: a class of its own, so that it opens no registry of its own as it starts.</summary>
   public class MutexHolderProcess
   {
      [XF(Explicit = true)] public void hold_the_registry_mutex_until_the_parent_releases_it()
      {
         var directory = new DirectoryInfo(Environment.GetEnvironmentVariable(RegistryDirectoryVariable)!);
         using var pipe = new NamedPipeClientStream(".", directory.Name, PipeDirection.InOut);
         pipe.Connect(15000);
         using var mutex = TemporaryEndpointRegistry.OpenMutexIn(directory);
         mutex.Read(() =>
         {
            pipe.WriteByte(1);
            return pipe.ReadByte();
         });
      }
   }
}
