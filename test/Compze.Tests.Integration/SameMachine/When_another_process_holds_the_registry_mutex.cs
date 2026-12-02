using System.IO.Pipes;
using Compze.Tests.Infrastructure.XUnit;
using Compze.xUnitBDD;

namespace Compze.Tests.Integration.SameMachine;

public class When_another_process_holds_the_registry_mutex
{
   const string RegistryNameVariable = "COMPZE_MEMBERSHIP_WAIT_SPECIFICATION";

   [XF] public async Task cancelling_the_membership_wait_returns_before_the_initial_snapshot_can_be_read()
   {
      using var registry = new EndpointRegistryInATemporaryDirectory();
      var registryName = registry.Directory.Name;
      using var patience = new CancellationTokenSource(TimeSpan.FromSeconds(15));
      await using var pipe = new NamedPipeServerStream(registryName, PipeDirection.InOut, 1, PipeTransmissionMode.Byte, PipeOptions.Asynchronous);
      await using var child = ExplicitTestInAChildProcess.Start(typeof(When_another_process_holds_the_registry_mutex), nameof(hold_the_registry_mutex_until_the_parent_releases_it),
                                                               new Dictionary<string, string> { [RegistryNameVariable] = registryName });
      await pipe.WaitForConnectionAsync(patience.Token);
      await pipe.ReadExactlyAsync(new byte[1], patience.Token);
      try
      {
         using var cancellation = new CancellationTokenSource(TimeSpan.FromMilliseconds(100));
         await Task.Run(() => registry.Registry.AwaitPossibleMembershipChange(TimeSpan.FromMinutes(1), cancellation.Token)).WaitAsync(TimeSpan.FromSeconds(3));
      }
      finally { await pipe.WriteAsync(new byte[1], patience.Token); }
   }

   [XF(Explicit = true)] public void hold_the_registry_mutex_until_the_parent_releases_it()
   {
      var registryName = Environment.GetEnvironmentVariable(RegistryNameVariable)!;
      using var pipe = new NamedPipeClientStream(".", registryName, PipeDirection.InOut);
      pipe.Connect(15000);
      var directory = new DirectoryInfo(Path.Combine(Path.GetTempPath(), registryName));
      using var mutex = EndpointRegistryInATemporaryDirectory.OpenMutexIn(directory);
      mutex.Read(() =>
      {
         pipe.WriteByte(1);
         return pipe.ReadByte();
      });
   }
}
