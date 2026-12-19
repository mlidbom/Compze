using Xunit;

namespace Compze.DependencyInjection.Specifications.Infrastructure;

///<summary>The base class of specifications that set up and tear down: it implements <see cref="IDisposable"/> and<br/>
/// <see cref="IAsyncLifetime"/> through protected virtual methods that a specification overrides.</summary>
public abstract class SpecificationBase : IDisposable, IAsyncLifetime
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
