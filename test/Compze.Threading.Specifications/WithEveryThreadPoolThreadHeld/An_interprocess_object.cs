using Compze.Must;
using Compze.Tests.Infrastructure.Threading;
using Compze.Threading.Specifications.TestInfrastructure;
using Compze.Tests.Infrastructure;
using Compze.Threading.Interprocess.ResourceAccess;
using Compze.Threading.Specifications.IInterprocessObject_.TestInfrastructure;
using Xunit;
using Compze.xUnitBDD;
using Compze.Tests.Infrastructure.FileSystem;

namespace Compze.Threading.Specifications.WithEveryThreadPoolThreadHeld;

[Collection(nameof(NonParallelCollection))]
public class An_interprocess_object : UniversalTestBase
{
   readonly TemporaryDirectory _directory = new();
   protected override void DisposeInternal() => _directory.Dispose();

   IInterprocessObject<SharedObject> Open(IInterprocessObjectSerializer<SharedObject> serializer) =>
      InterprocessObjectIn.Open(_directory.Directory.Name, serializer, () => new SharedObject(), 4096, _directory.Directory);

   [XF] public void opening_and_disposing_an_instance_completes() => EveryThreadPoolThreadHeld.Run(() =>
   {
      using var instance = Open(new SharedObjectSerializer());
      return instance.Read(it => it.Name);
   }).Must().Be("Default");

   [XF] public void Delete_allows_the_next_instance_to_create_the_default_value() => EveryThreadPoolThreadHeld.Run(() =>
   {
      using var original = Open(new SharedObjectSerializer());
      original.Update(it => it.Name = "Previous");
      original.Delete();
      using var reopened = Open(new SharedObjectSerializer());
      return reopened.Read(it => it.Name);
   }).Must().Be("Default");

   [XF] public void ReplaceIfUnreadable_replaces_a_value_that_cannot_be_read() => EveryThreadPoolThreadHeld.Run(() =>
   {
      var serializer = new CorruptingSerializer();
      using var instance = Open(serializer);
      serializer.FailOnDeserialize = true;
      instance.ReplaceIfUnreadable(new SharedObject { Name = "Replacement" }).Must().NotBeNull();
      serializer.FailOnDeserialize = false;
      return instance.Read(it => it.Name);
   }).Must().Be("Replacement");
}
