
// ReSharper disable VirtualMemberNeverOverridden.Global

namespace Compze.Must.Specifications;

///<summary>The base class of tests that set up and tear down: it implements <see cref="IDisposable"/> and <see cref="IAsyncLifetime"/><br/>
/// through protected virtual methods that a test overrides.</summary>
public abstract class UniversalTestBase : IDisposable, IAsyncLifetime
{
   public void Dispose() => DisposeInternal();

   public async ValueTask InitializeAsync() => await InitializeAsyncInternal();

   public async ValueTask DisposeAsync()
   {
      Dispose();
      await DisposeAsyncInternal();
   }

   protected virtual void DisposeInternal() {}
   protected virtual async Task InitializeAsyncInternal() => await Task.CompletedTask;
   protected virtual async Task DisposeAsyncInternal() => await Task.CompletedTask;
}
