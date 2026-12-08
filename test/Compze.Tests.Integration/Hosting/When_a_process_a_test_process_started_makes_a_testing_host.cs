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
/// The runtime keeps files of its own in its temp folder, such as its diagnostics sockets on Linux.</summary>
public class When_a_process_a_test_process_started_makes_a_testing_host : UniversalTestBase
{
   static readonly TimeSpan Patience = TimeSpan.FromSeconds(60);
   readonly TemporaryDirectory _itsTempFolder = new();
   readonly TemporaryDirectory _directoryOfTheTestProcess = new();
   EndpointHostProcessHandle? _process;
   IReadOnlyList<string> _namesInItsTempFolderOnceTheHostIsMade = [];
   IReadOnlyList<string> _filesInTheDirectoryOfTheTestProcessOnceTheHostIsMade = [];

   EndpointHostProcessHandle Process => _process._assert().NotNull();

   protected override async Task InitializeAsyncInternal()
   {
      _process = EndpointHostProcessHandle.StartStandingInForATestProcessWithATestingHost(_itsTempFolder.Directory, leavingTheHostUndisposed: true,
                                                                                          directoryOfTheTestProcessThatStartsIt: _directoryOfTheTestProcess.Directory);
      using var patience = new CancellationTokenSource(Patience);
      await _process.AwaitItsTestingHostMadeAsync(patience.Token);
      _namesInItsTempFolderOnceTheHostIsMade = [.._itsTempFolder.Directory.EnumerateFileSystemInfos().Select(it => it.Name)];
      _filesInTheDirectoryOfTheTestProcessOnceTheHostIsMade = FilesIn(_directoryOfTheTestProcess);
   }

   protected override async Task DisposeAsyncInternal()
   {
      if(_process != null) await _process.DisposeAsync();
      _directoryOfTheTestProcess.Dispose();
      _itsTempFolder.Dispose();
   }

   static IReadOnlyList<string> FilesIn(TemporaryDirectory directory) => [..directory.Directory.EnumerateFiles("*", SearchOption.AllDirectories).Select(it => it.FullName)];

   [XF] public void the_directory_of_the_test_process_holds_the_hosts_files() => _filesInTheDirectoryOfTheTestProcessOnceTheHostIsMade.Must().NotBeEmpty();

   [XF] public void its_temp_folder_holds_no_Compze_folder() => _namesInItsTempFolderOnceTheHostIsMade.Must().Satisfy(names => !names.Contains("Compze"));

   public class and_the_process_ends : When_a_process_a_test_process_started_makes_a_testing_host
   {
      protected override async Task InitializeAsyncInternal()
      {
         await base.InitializeAsyncInternal();
         using var patience = new CancellationTokenSource(Patience);
         (await Process.EndItAsATestProcessEndsAsync(patience.Token)).Must().Be(0);
      }

      [XF] public void it_leaves_the_hosts_files_for_the_test_process_to_delete() =>
         FilesIn(_directoryOfTheTestProcess).Must().SequenceEqual(_filesInTheDirectoryOfTheTestProcessOnceTheHostIsMade);

      [XF] public void it_writes_nothing_to_standard_error() => Process.StandardError.Must().Be("");
   }
}
