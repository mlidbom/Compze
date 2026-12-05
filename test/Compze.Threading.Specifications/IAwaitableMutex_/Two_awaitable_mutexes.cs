using Compze.Must;
using Compze.Tests.Infrastructure;
using Compze.Threading.Exceptions;
using Compze.Threading.Interprocess;
using Compze.Threading.Specifications.TestInfrastructure;
using Compze.xUnitBDD;
using static Compze.Must.MustActions;
using Compze.Tests.Infrastructure.FileSystem;

namespace Compze.Threading.Specifications.IAwaitableMutex_;

///<summary>The file an <see cref="IAwaitableMutex"/> is opened over is its identity: different files are different mutexes, and every spelling of one<br/>
/// path is one mutex.</summary>
public abstract class Two_awaitable_mutexes : UniversalTestBase
{
   public static bool OnWindows => OperatingSystem.IsWindows();

   protected TemporaryDirectory TestDirectory { get; } = new();
   IAwaitableMutex? _first;
   IAwaitableMutex? _second;

   protected IAwaitableMutex First => _first!;
   protected IAwaitableMutex Second => _second!;

   protected void OpenOver(string firstPath, string secondPath)
   {
      _first = IAwaitableMutex.Global(new FileInfo(firstPath));
      _second = IAwaitableMutex.Global(new FileInfo(secondPath));
   }

   protected string InTheDirectory(params string[] path) => Path.Combine([TestDirectory.Directory.FullName, ..path]);

   ///<summary>Takes the second's update lock on this thread while another thread holds the first's, giving up at once if it can't.</summary>
   protected Action TakingTheSecondWhileAnotherThreadHoldsTheFirst() => () =>
   {
      using var held = new LockHeldOnAnotherThread(() => First.TakeUpdateLock());
      Second.TakeUpdateLock(timeout: LockTimeout.Zero).Dispose();
   };

   protected override void DisposeInternal()
   {
      _first?.Dispose();
      _second?.Dispose();
      TestDirectory.Dispose();
   }

   public class over_files_of_one_name_in_different_folders : Two_awaitable_mutexes
   {
      public over_files_of_one_name_in_different_folders()
      {
         TestDirectory.Directory.CreateSubdirectory("first");
         TestDirectory.Directory.CreateSubdirectory("second");
         OpenOver(InTheDirectory("first", "mutex"), InTheDirectory("second", "mutex"));
      }

      [XF] public void the_second_is_taken_at_once_while_another_thread_holds_the_first() => TakingTheSecondWhileAnotherThreadHoldsTheFirst()();

      [XF] public void a_condition_wait_on_the_second_ends_at_once_while_another_thread_holds_the_first()
      {
         using var held = new LockHeldOnAnotherThread(() => First.TakeUpdateLock());
         Second.TryAwait(() => true, waitTimeout: WaitTimeout.Zero, lockTimeout: LockTimeout.Zero).Must().BeTrue();
      }
   }

   public class over_a_file_in_a_subfolder_and_a_file_named_with_an_underscore_in_place_of_the_separator : Two_awaitable_mutexes
   {
      public over_a_file_in_a_subfolder_and_a_file_named_with_an_underscore_in_place_of_the_separator()
      {
         TestDirectory.Directory.CreateSubdirectory("a");
         OpenOver(InTheDirectory("a", "b"), InTheDirectory("a_b"));
      }

      [XF] public void the_second_is_taken_at_once_while_another_thread_holds_the_first() => TakingTheSecondWhileAnotherThreadHoldsTheFirst()();
   }

   public class over_one_path_spelled_with_a_parent_folder_segment : Two_awaitable_mutexes
   {
      public over_one_path_spelled_with_a_parent_folder_segment() => OpenOver(InTheDirectory("mutex"), InTheDirectory("elsewhere", "..", "mutex"));

      [XF] public void the_second_is_not_taken_while_another_thread_holds_the_first() =>
         Invoking(TakingTheSecondWhileAnotherThreadHoldsTheFirst()).Must().Throw<TakeLockTimeoutException>();
   }

   public class over_one_path_spelled_relative_to_the_current_directory : Two_awaitable_mutexes
   {
      public over_one_path_spelled_relative_to_the_current_directory() =>
         OpenOver(InTheDirectory("mutex"), Path.GetRelativePath(Environment.CurrentDirectory, InTheDirectory("mutex")));

      [XF] public void the_second_is_not_taken_while_another_thread_holds_the_first() =>
         Invoking(TakingTheSecondWhileAnotherThreadHoldsTheFirst()).Must().Throw<TakeLockTimeoutException>();
   }

   public class over_one_path_spelled_in_capitals : Two_awaitable_mutexes
   {
      public over_one_path_spelled_in_capitals() => OpenOver(InTheDirectory("mutex"), InTheDirectory("mutex").ToUpperInvariant());

      [XF(Skip = "Only Windows' file systems ignore case.", SkipType = typeof(Two_awaitable_mutexes), SkipUnless = nameof(OnWindows))]
      public void on_Windows_the_second_is_not_taken_while_another_thread_holds_the_first() =>
         Invoking(TakingTheSecondWhileAnotherThreadHoldsTheFirst()).Must().Throw<TakeLockTimeoutException>();
   }
}
