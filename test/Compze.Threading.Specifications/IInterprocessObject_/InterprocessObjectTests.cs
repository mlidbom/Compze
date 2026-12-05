using Compze.Threading.Specifications.TestInfrastructure;
using Compze.Threading.Specifications.IInterprocessObject_.TestInfrastructure;
using Compze.Must;

using Compze.Tests.Infrastructure;
using Compze.Threading.Interprocess.ResourceAccess;
using Compze.xUnitBDD;

namespace Compze.Threading.Specifications.IInterprocessObject_;

public class InterprocessObjectTests : UniversalTestBase
{
   readonly DirectoryInfo _directory = Directory.CreateTempSubdirectory();

   protected override void DisposeInternal() => _directory.Delete(recursive: true);

   IInterprocessObject<SharedObject> Open() =>
      InterprocessObjectIn.Open(_directory.Name, new SharedObjectSerializer(), () => new SharedObject(), maxBytes: 4 * 1024, _directory);

   [XF] public void Two_instances_with_same_name_share_data()
   {
      using var shared1 = Open();
      using var shared2 = Open();

      shared1.Read(it => it.Name.Must().Be("Default"));
      shared2.Read(it => it.Name.Must().Be("Default"));

      shared1.Update(it => it.Name = "Updated");

      shared1.Read(it => it.Name.Must().Be("Updated"));
      shared2.Read(it => it.Name.Must().Be("Updated"));
   }

   [XF] public void Once_all_instances_are_disposed_data_is_retained()
   {
      var writtenName = Guid.NewGuid().ToString();
      using(var writer = Open())
         writer.Update(it => it.Name = writtenName);

      using var reopened = Open();
      reopened.Read(it => it.Name).Must().Be(writtenName);
   }

   [XF] public void After_Delete_a_new_instance_with_the_same_name_gets_the_default_value()
   {
      using var shared = Open();

      shared.Update(it => it.Name = "Updated");
      shared.Read(it => it.Name.Must().Be("Updated"));

      shared.Delete();

      using var fresh = Open();
      fresh.Read(it => it.Name.Must().Be("Default"));
   }
}
