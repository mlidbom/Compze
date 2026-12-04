using Compze.Internals.SystemCE;
using Compze.Internals.SystemCE.LinqCE;
using Compze.Internals.SystemCE.ThreadingCE.TasksCE;
using Compze.Threading.Specifications.IInterprocessObject_.TestInfrastructure;
using Compze.Must;

using Compze.Tests.Infrastructure;
using Compze.Threading.Interprocess.ResourceAccess;
using Compze.Threading.Testing;
using Compze.xUnitBDD;

// ReSharper disable ImplicitlyCapturedClosure

namespace Compze.Threading.Specifications.IInterprocessObject_;

// NOTE: Most of the testing comes from the test matrices for <see cref="IAwaitableCriticalSection"/> in Compze.Threading.Specifications
public class InterprocessObjectTests : UniversalTestBase
{
   readonly DirectoryInfo _directory = Directory.CreateTempSubdirectory();

   protected override void DisposeInternal() => _directory.Delete(recursive: true);

   IInterprocessObject<SharedObject> Open() =>
      IInterprocessObject.NewGlobal(_directory.Name, new SharedObjectSerializer(), () => new SharedObject(), maxBytes: 4 * 1024, _directory);

   [XF] public void Create()
   {
      using var shared = Open();
      shared.Read(it => it.Name.Must().Be("Default"));
   }

   [XF] public void Create_update_and_get()
   {
      using var shared = Open();
      shared.Read(it => it.Name.Must().Be("Default"));

      shared.Update(it => it.Name = "Updated");

      shared.Read(it => it.Name.Must().Be("Updated"));

      shared.Read(it => it.Name.Must().Be("Updated"));
   }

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

   [XF] public async Task Update_blocks_GetCopy_and_Update_from_both_same_and_other_instances()
   {
      var timeout = WaitTimeout.Seconds(15);
      var updateGate = IThreadGate.NewClosed(timeout, "updateGate");
      var conflictingUpdateSectionSameInstance = IGatedCodeSection.NewClosed(timeout, "conflictingUpdateSectionSameInstance");
      var conflictingUpdateSectionOtherInstance = IGatedCodeSection.NewClosed(timeout, "conflictingUpdateSectionOtherInstance");
      var conflictingGetCopySectionSameInstance = IGatedCodeSection.NewClosed(timeout, "conflictingGetCopySectionSameInstance");
      var conflictingGetCopySectionOtherInstance = IGatedCodeSection.NewClosed(timeout, "conflictingGetCopySectionOtherInstance");

      IList<IGatedCodeSection> conflictingSections =
      [
         conflictingUpdateSectionSameInstance,
         conflictingUpdateSectionOtherInstance,
         conflictingGetCopySectionSameInstance,
         conflictingGetCopySectionOtherInstance
      ];

      using var shared1 = Open();
      using var shared2 = Open();
      // ReSharper disable AccessToDisposedClosure
      var tasks = Task.WhenAll(
         TaskCE.RunOnDedicatedThreadAsync(() => shared1.Update(_ => { updateGate.AwaitPassThrough(); })),
         TaskCE.RunOnDedicatedThreadAsync(() => conflictingUpdateSectionSameInstance.Execute(() => shared1.Update(_ => {}))),
         TaskCE.RunOnDedicatedThreadAsync(() => conflictingGetCopySectionSameInstance.Execute(() => shared1.Read(_ => {}))),
         TaskCE.RunOnDedicatedThreadAsync(() => conflictingUpdateSectionOtherInstance.Execute(() => shared2.Update(_ => {}))),
         TaskCE.RunOnDedicatedThreadAsync(() => conflictingGetCopySectionOtherInstance.Execute(() => shared2.Read(_ => {}))));

      await updateGate.AwaitQueueLengthEqualToAsync(1);
      foreach(var section in conflictingSections)
      {
         await section.EntranceGate.AwaitQueueLengthEqualToAsync(1);
         section.Open();
      }

      await Task.Delay(50.Milliseconds());

      conflictingSections.ForEach(it => it.ExitGate.PassedThrough.Count.Must().Be(0));
      updateGate.Open();
      foreach(var section in conflictingSections) await section.ExitGate.AwaitPassedThroughCountEqualToAsync(1);

      await tasks;
      // ReSharper restore AccessToDisposedClosure
   }
}
