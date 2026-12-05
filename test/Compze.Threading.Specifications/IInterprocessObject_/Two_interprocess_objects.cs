using Compze.Must;
using Compze.Tests.Infrastructure;
using Compze.Threading.Exceptions;
using Compze.Threading.Interprocess.ResourceAccess;
using Compze.Threading.Specifications.IInterprocessObject_.TestInfrastructure;
using Compze.Threading.Specifications.TestInfrastructure;
using Compze.xUnitBDD;
using static Compze.Must.MustActions;
using Compze.Tests.Infrastructure.FileSystem;

namespace Compze.Threading.Specifications.IInterprocessObject_;

///<summary>The file an <see cref="IInterprocessObject{T}"/> is opened over is its identity: different files are different objects, with locks of<br/>
/// their own, and every spelling of one path is one object.</summary>
public abstract class Two_interprocess_objects : UniversalTestBase
{
   public static bool OnWindows => OperatingSystem.IsWindows();

   protected TemporaryDirectory TestDirectory { get; } = new();
   IInterprocessObject<SharedObject>? _first;
   IInterprocessObject<SharedObject>? _second;

   protected IInterprocessObject<SharedObject> First => _first!;
   protected IInterprocessObject<SharedObject> Second => _second!;

   protected void OpenOver(string firstPath, string secondPath)
   {
      _first = Open(firstPath);
      _second = Open(secondPath);

      static IInterprocessObject<SharedObject> Open(string path) =>
         IInterprocessObject.NewGlobal(new FileInfo(path), new SharedObjectSerializer(), () => new SharedObject(), maxBytes: 4 * 1024);
   }

   protected string InTheDirectory(params string[] path) => Path.Combine([TestDirectory.Directory.FullName, ..path]);

   ///<summary>The name the second holds once the first is updated to a name of its own.</summary>
   protected string TheSecondsNameAfterAnUpdateOfTheFirst()
   {
      First.Update(it => it.Name = "Updated through the first");
      return Second.Read(it => it.Name);
   }

   ///<summary>Updates the second on this thread while another thread holds the first's lock, giving up at once if it can't.</summary>
   protected Action UpdatingTheSecondWhileAnotherThreadHoldsTheFirst() => () =>
   {
      using var held = new LockHeldOnAnotherThread(() => First.Mutex.TakeUpdateLock());
      Second.Update(it => it.Name = "Updated through the second", timeout: LockTimeout.Zero);
   };

   protected override void DisposeInternal()
   {
      _first?.Dispose();
      _second?.Dispose();
      TestDirectory.Dispose();
   }

   public class over_files_of_one_name_in_different_folders : Two_interprocess_objects
   {
      public over_files_of_one_name_in_different_folders()
      {
         TestDirectory.Directory.CreateSubdirectory("first");
         TestDirectory.Directory.CreateSubdirectory("second");
         OpenOver(InTheDirectory("first", "object"), InTheDirectory("second", "object"));
      }

      [XF] public void an_update_of_the_first_leaves_the_second_at_its_default() => TheSecondsNameAfterAnUpdateOfTheFirst().Must().Be("Default");

      [XF] public void the_second_is_updated_at_once_while_another_thread_holds_the_first() => UpdatingTheSecondWhileAnotherThreadHoldsTheFirst()();
   }

   public class over_a_file_in_a_subfolder_and_a_file_named_with_an_underscore_in_place_of_the_separator : Two_interprocess_objects
   {
      public over_a_file_in_a_subfolder_and_a_file_named_with_an_underscore_in_place_of_the_separator()
      {
         TestDirectory.Directory.CreateSubdirectory("a");
         OpenOver(InTheDirectory("a", "b"), InTheDirectory("a_b"));
      }

      [XF] public void an_update_of_the_first_leaves_the_second_at_its_default() => TheSecondsNameAfterAnUpdateOfTheFirst().Must().Be("Default");

      [XF] public void the_second_is_updated_at_once_while_another_thread_holds_the_first() => UpdatingTheSecondWhileAnotherThreadHoldsTheFirst()();
   }

   public class over_one_path_spelled_with_a_parent_folder_segment : Two_interprocess_objects
   {
      public over_one_path_spelled_with_a_parent_folder_segment() => OpenOver(InTheDirectory("object"), InTheDirectory("elsewhere", "..", "object"));

      [XF] public void an_update_of_the_first_is_read_through_the_second() => TheSecondsNameAfterAnUpdateOfTheFirst().Must().Be("Updated through the first");

      [XF] public void the_second_is_not_updated_while_another_thread_holds_the_first() =>
         Invoking(UpdatingTheSecondWhileAnotherThreadHoldsTheFirst()).Must().Throw<TakeLockTimeoutException>();
   }

   public class over_one_path_spelled_in_capitals : Two_interprocess_objects
   {
      public over_one_path_spelled_in_capitals() => OpenOver(InTheDirectory("object"), InTheDirectory("object").ToUpperInvariant());

      [XF(Skip = "Only Windows' file systems ignore case.", SkipType = typeof(Two_interprocess_objects), SkipUnless = nameof(OnWindows))]
      public void on_Windows_the_second_is_not_updated_while_another_thread_holds_the_first() =>
         Invoking(UpdatingTheSecondWhileAnotherThreadHoldsTheFirst()).Must().Throw<TakeLockTimeoutException>();
   }
}
