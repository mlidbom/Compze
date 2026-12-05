using Compze.Threading.Specifications.TestInfrastructure;
using Compze.Must;
using Compze.Threading.Interprocess.ResourceAccess;
using Compze.Threading.Specifications.IInterprocessObject_.TestInfrastructure;

namespace Compze.Threading.Specifications.IInterprocessObject_;

public class When_deleting_a_shared_object
{
   [MutexScopeMatrix] public void an_instance_already_open_reads_the_new_default_after_the_object_is_deleted_and_created_again()
   {
      var directory = Directory.CreateTempSubdirectory();
      try
      {
         using var first = Open(directory);
         using var second = Open(directory);
         first.Update(it => it.Name = "Previous");
         first.Dispose();
         first.Delete();
         using var recreated = Open(directory);
         second.Read(it => it.Name).Must().Be("Default");
      }
      finally { directory.Delete(recursive: true); }
   }

   [MutexScopeMatrix] public void a_file_held_against_deletion_on_windows_reports_the_sharing_violation_and_keeps_its_value()
   {
      if(!OperatingSystem.IsWindows()) return;
      var directory = Directory.CreateTempSubdirectory();
      try
      {
         using var shared = Open(directory);
         shared.Update(it => it.Name = "Previous");
         using(var reader = directory.GetFiles("*.mmf").Single().Open(FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
            MustActions.Invoking(shared.Delete).Must().Throw<IOException>();
         shared.Read(it => it.Name).Must().Be("Previous");
         shared.Delete();
      }
      finally { directory.Delete(recursive: true); }
   }

   static IInterprocessObject<SharedObject> Open(DirectoryInfo directory) =>
      InterprocessObjectInScope.Open(MutexScopeMatrixAttribute.Current, directory.Name, new SharedObjectSerializer(), () => new SharedObject(), 4096, directory);
}
