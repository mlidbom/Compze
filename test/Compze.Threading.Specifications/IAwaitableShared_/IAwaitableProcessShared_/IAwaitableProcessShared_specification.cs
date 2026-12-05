using Compze.Must;

using Compze.Tests.Infrastructure;
using Compze.Threading.Specifications.IAwaitableShared_.IAwaitableProcessShared_.Infrastructure;
using Compze.Threading.Specifications.TestInfrastructure;
using Xunit;

namespace Compze.Threading.Specifications.IAwaitableShared_.IAwaitableProcessShared_;

[Collection(nameof(NonParallelCollection))]
public class IAwaitableProcessShared_specification : UniversalTestBase
{
   readonly IAwaitableProcessSharedMatrixAttribute.Factory<IAwaitableProcessShared_specification> _factory = new();

   protected override void DisposeInternal() => _factory.Dispose();

   public class Mutex_property : IAwaitableProcessShared_specification
   {
      [IAwaitableProcessSharedMatrix] public void exposes_the_same_mutex_as_CriticalSection()
      {
         var shared = _factory.Create(new SharedTestValue());
         shared.CriticalSection.Must().Be(shared.Mutex);
      }
   }

   public class IDisposable : IAwaitableProcessShared_specification
   {
      [IAwaitableProcessSharedMatrix] public void can_be_disposed_without_error()
      {
         var shared = _factory.Create(new SharedTestValue());
         shared.Dispose();
      }
   }
}
