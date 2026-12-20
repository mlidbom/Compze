using Compze.Contracts;
using Compze.Must;
using Compze.Tests.Infrastructure;
using Compze.Tests.Infrastructure.FileSystem;
using Compze.Tests.Integration.SameMachine;
using Compze.xUnitBDD;

#pragma warning disable IDE1006 //Reviewed OK: Test Naming Styles

namespace Compze.Tests.Integration.Hosting;

///<summary>A process standing in for one that a test process of a consumer of Compze.Tessaging.Hosting.Testing starts, such as a process<br/>
/// hosting an endpoint its tests converse with: it inherits the directory of the test process's files, through the variable<br/>
/// <see cref="TestProcessDirectory.Variable"/>, makes a testing host, and ends with the host still open, as the test process may well end it.<br/>
/// The runtime stores files of its own in its temp folder, such as its diagnostics sockets on Linux.</summary>
public class When_a_process_a_test_process_started_makes_a_testing_host : UniversalTestBase
{
   static readonly TimeSpan ProcessTimeout = TimeSpan.FromSeconds(60);
   readonly TemporaryDirectory _tempFolder = new();
   readonly TemporaryDirectory _testProcessDirectory = new();
   EndpointHostProcessHandle? _process;
   IReadOnlyList<string> _tempEntriesAfterHostCreation = [];
   IReadOnlyList<string> _testProcessFilesAfterHostCreation = [];

   EndpointHostProcessHandle Process => _process._assert().NotNull();

   protected override async Task InitializeAsyncInternal()
   {
      _process = EndpointHostProcessHandle.StartStandingInForATestProcessWithATestingHost(_tempFolder.Directory, leavingTheHostUndisposed: true,
                                                                                          directoryOfTheTestProcessThatStartsIt: _testProcessDirectory.Directory);
      using var startupCancellation = new CancellationTokenSource(ProcessTimeout);
      await _process.AwaitItsTestingHostMadeAsync(startupCancellation.Token);
      _tempEntriesAfterHostCreation = [.._tempFolder.Directory.EnumerateFileSystemInfos().Select(it => it.Name)];
      _testProcessFilesAfterHostCreation = GetFiles(_testProcessDirectory);
   }

   protected override async Task DisposeAsyncInternal()
   {
      if(_process != null) await _process.DisposeAsync();
      _testProcessDirectory.Dispose();
      _tempFolder.Dispose();
   }

   static IReadOnlyList<string> GetFiles(TemporaryDirectory directory) => [..directory.Directory.EnumerateFiles("*", SearchOption.AllDirectories).Select(it => it.FullName)];

   [XF] public void the_directory_of_the_test_process_holds_the_hosts_files() => _testProcessFilesAfterHostCreation.Must().NotBeEmpty();

   [XF] public void its_temp_folder_holds_no_Compze_folder() => _tempEntriesAfterHostCreation.Must().Satisfy(names => !names.Contains("Compze"));

   public class and_the_process_ends : When_a_process_a_test_process_started_makes_a_testing_host
   {
      protected override async Task InitializeAsyncInternal()
      {
         await base.InitializeAsyncInternal();
         using var exitCancellation = new CancellationTokenSource(ProcessTimeout);
         (await Process.EndItAsATestProcessEndsAsync(exitCancellation.Token)).Must().Be(0);
      }

      [XF] public void it_leaves_the_hosts_files_for_the_test_process_to_delete() =>
         GetFiles(_testProcessDirectory).Must().SequenceEqual(_testProcessFilesAfterHostCreation);

      [XF] public void it_writes_nothing_to_standard_error() => Process.StandardError.Must().Be("");
   }
}
