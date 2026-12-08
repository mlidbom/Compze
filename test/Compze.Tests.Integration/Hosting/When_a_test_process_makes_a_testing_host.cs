using Compze.Contracts;
using Compze.Must;
using Compze.Tests.Infrastructure;
using Compze.Tests.Infrastructure.FileSystem;
using Compze.Tests.Integration.SameMachine;
using Compze.xUnitBDD;

#pragma warning disable IDE1006 //Reviewed OK: Test Naming Styles

namespace Compze.Tests.Integration.Hosting;

///<summary>A process standing in for a test process of a consumer of Compze.Tessaging.Hosting.Testing, in a temp folder of its own: it makes a<br/>
/// testing host, as a test does, and then ends, as a test process does once its tests have run.</summary>
public class When_a_test_process_makes_a_testing_host : UniversalTestBase
{
   static readonly TimeSpan Patience = TimeSpan.FromSeconds(60);
   readonly TemporaryDirectory _itsTempFolder = new();
   EndpointHostProcessHandle? _testProcess;
   IReadOnlyList<string> _filesInItsTempFolderOnceTheHostIsMade = [];

   protected virtual bool LeavesTheHostUndisposed => false;

   EndpointHostProcessHandle TestProcess => _testProcess._assert().NotNull();

   protected override async Task InitializeAsyncInternal()
   {
      _testProcess = EndpointHostProcessHandle.StartStandingInForATestProcessWithATestingHost(_itsTempFolder.Directory, LeavesTheHostUndisposed);
      using var patience = new CancellationTokenSource(Patience);
      await _testProcess.AwaitItsTestingHostMadeAsync(patience.Token);
      _filesInItsTempFolderOnceTheHostIsMade = FilesInItsTempFolder();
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

   IReadOnlyList<string> FilesInItsTempFolder() => [.._itsTempFolder.Directory.EnumerateFiles("*", SearchOption.AllDirectories).Select(it => it.FullName)];

   [XF] public void its_temp_folder_holds_the_hosts_files() => _filesInItsTempFolderOnceTheHostIsMade.Must().NotBeEmpty();

   public class and_the_process_ends_having_disposed_the_host : When_a_test_process_makes_a_testing_host
   {
      protected override async Task InitializeAsyncInternal()
      {
         await base.InitializeAsyncInternal();
         await EndTheTestProcessAsync();
      }

      [XF] public void it_leaves_nothing_in_its_temp_folder_but_the_folder_Compze_Tests_where_test_processes_keep_their_directories() =>
         _itsTempFolder.Directory.EnumerateFileSystemInfos("*", SearchOption.AllDirectories)
                       .Select(it => Path.GetRelativePath(_itsTempFolder.Directory.FullName, it.FullName))
                       .Must().SequenceEqual([Path.Combine("Compze"), Path.Combine("Compze", "Tests")]);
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

      [XF] public void it_names_on_standard_error_each_file_it_leaves_in_its_temp_folder() =>
         new { FilesLeft = FilesInItsTempFolder(), TestProcess.StandardError }.Must().Satisfy(it => it.FilesLeft.All(file => it.StandardError.Contains(file, StringComparison.Ordinal)));
   }
}
