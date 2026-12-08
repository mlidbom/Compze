using Compze.Contracts;
using Compze.Must;
using Compze.Tests.Infrastructure;
using Compze.Tests.Infrastructure.FileSystem;
using Compze.Tests.Integration.SameMachine;
using Compze.xUnitBDD;

#pragma warning disable IDE1006 //Reviewed OK: Test Naming Styles

namespace Compze.Tests.Integration.Hosting;

///<summary>A process standing in for a test process of a consumer of Compze.Tessaging.Hosting.Testing, in a temp folder of its own: it makes a<br/>
/// testing host, as a test does, and then ends, as a test process does once its tests have run. What it keeps in its temp folder is in<br/>
/// the folder Compze there: the runtime keeps files of its own beside it, such as its diagnostics sockets on Linux.</summary>
public class When_a_test_process_makes_a_testing_host : UniversalTestBase
{
   static readonly TimeSpan Patience = TimeSpan.FromSeconds(60);
   readonly TemporaryDirectory _itsTempFolder = new();
   EndpointHostProcessHandle? _testProcess;
   IReadOnlyList<string> _filesInTheCompzeFolderOnceTheHostIsMade = [];

   protected virtual bool LeavesTheHostUndisposed => false;

   EndpointHostProcessHandle TestProcess => _testProcess._assert().NotNull();

   protected override async Task InitializeAsyncInternal()
   {
      _testProcess = EndpointHostProcessHandle.StartStandingInForATestProcessWithATestingHost(_itsTempFolder.Directory, LeavesTheHostUndisposed);
      using var patience = new CancellationTokenSource(Patience);
      await _testProcess.AwaitItsTestingHostMadeAsync(patience.Token);
      _filesInTheCompzeFolderOnceTheHostIsMade = FilesInTheCompzeFolderOfItsTempFolder();
   }

   protected override async Task DisposeAsyncInternal()
   {
      if(_testProcess != null) await _testProcess.DisposeAsync();
      _itsTempFolder.Dispose();
   }

   async Task EndTheTestProcessAsync()
   {
      using var patience = new CancellationTokenSource(Patience);
      (await TestProcess.EndItAsATestProcessEndsAsync(patience.Token)).Must().Be(0);
   }

   DirectoryInfo TheCompzeFolderOfItsTempFolder => new(Path.Combine(_itsTempFolder.Directory.FullName, "Compze"));

   IReadOnlyList<string> FilesInTheCompzeFolderOfItsTempFolder() =>
      TheCompzeFolderOfItsTempFolder.Exists ? [..TheCompzeFolderOfItsTempFolder.EnumerateFiles("*", SearchOption.AllDirectories).Select(it => it.FullName)] : [];

   [XF] public void the_Compze_folder_in_its_temp_folder_holds_the_hosts_files() => _filesInTheCompzeFolderOnceTheHostIsMade.Must().NotBeEmpty();

   public class and_the_process_ends_having_disposed_the_host : When_a_test_process_makes_a_testing_host
   {
      protected override async Task InitializeAsyncInternal()
      {
         await base.InitializeAsyncInternal();
         await EndTheTestProcessAsync();
      }

      [XF] public void it_leaves_nothing_in_the_Compze_folder_in_its_temp_folder_but_the_folder_Tests_where_test_processes_keep_their_directories() =>
         TheCompzeFolderOfItsTempFolder.EnumerateFileSystemInfos("*", SearchOption.AllDirectories)
                                       .Select(it => Path.GetRelativePath(TheCompzeFolderOfItsTempFolder.FullName, it.FullName))
                                       .Must().SequenceEqual(["Tests"]);
   }

   ///<summary>On Windows a file still open can't be deleted, and a host holds some of its files open until it is disposed.</summary>
   public class and_the_process_ends_without_disposing_the_host : When_a_test_process_makes_a_testing_host
   {
      protected override bool LeavesTheHostUndisposed => true;

      protected override async Task InitializeAsyncInternal()
      {
         await base.InitializeAsyncInternal();
         await EndTheTestProcessAsync();
      }

      [XF] public void it_names_on_standard_error_each_file_it_leaves_in_the_Compze_folder_in_its_temp_folder() =>
         new { FilesLeft = FilesInTheCompzeFolderOfItsTempFolder(), TestProcess.StandardError }.Must().Satisfy(it => it.FilesLeft.All(file => it.StandardError.Contains(file, StringComparison.Ordinal)));
   }
}
