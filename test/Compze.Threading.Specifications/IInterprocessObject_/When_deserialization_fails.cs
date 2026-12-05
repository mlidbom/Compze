using Compze.Threading.Specifications.TestInfrastructure;
using Compze.Must;
using Compze.Threading.Interprocess.ResourceAccess;
using Compze.Threading.Specifications.IInterprocessObject_.TestInfrastructure;

namespace Compze.Threading.Specifications.IInterprocessObject_;

public class When_deserialization_fails
{
   [MutexScopeMatrix] public void the_error_identifies_the_file_and_preserves_the_serializer_failure_and_the_committed_value()
   {
      var directory = Directory.CreateTempSubdirectory();
      try
      {
         var serializer = new CorruptingSerializer();
         using var incompatibleReader = InterprocessObjectInScope.Open(MutexScopeMatrixAttribute.Current, directory.Name, serializer, () => new SharedObject(), 4096, directory);
         using var compatibleReader = InterprocessObjectInScope.Open(MutexScopeMatrixAttribute.Current, directory.Name, new SharedObjectSerializer(), () => new SharedObject(), 4096, directory);
         compatibleReader.Update(it => it.Name = "Committed");
         serializer.FailOnDeserialize = true;

         var failure = MustActions.Invoking(() => incompatibleReader.Update(it => it.Name = "Unreadable"))
                                  .Must().Throw<InterprocessObjectDeserializationException>().Which;
         failure.InnerException.Must().BeAssignableTo<InvalidOperationException>();
         failure.Message.Must().Contain(directory.GetFiles("*.mmf").Single().FullName);
         compatibleReader.Read(it => it.Name).Must().Be("Committed");
      }
      finally { directory.Delete(recursive: true); }
   }
}
