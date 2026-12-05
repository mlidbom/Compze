using Compze.Must;
using Compze.Tests.Infrastructure.Threading;
using Compze.Threading.Specifications.TestInfrastructure;
using Compze.Threading.Specifications.IAwaitableShared_.IAwaitableProcessShared_.Infrastructure;
using Xunit;

namespace Compze.Threading.Specifications.WithEveryThreadPoolThreadHeld;

[Collection(nameof(NonParallelCollection))]
public class An_awaitable_process_shared_value
{
   [IAwaitableProcessSharedMatrix] public void creating_and_disposing_a_shared_value_completes()
   {
      using var factory = new IAwaitableProcessSharedMatrixAttribute.Factory<An_awaitable_process_shared_value>();
      EveryThreadPoolThreadHeld.Run(() =>
      {
         using var shared = factory.Create(new SharedTestValue());
         shared.CriticalSection.Must().ReferenceEqual(shared.Mutex);
      });
   }
}
