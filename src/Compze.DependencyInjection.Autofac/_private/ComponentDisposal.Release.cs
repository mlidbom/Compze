using Compze.Threading.Tasks;

namespace Compze.DependencyInjection.Autofac._private;

partial class ComponentDisposal
{
   ///<summary>
   /// Stands in for one component on an Autofac lifetime scope's disposer: disposing it disposes the component, and a failure<br/>
   /// to dispose the component is gathered with the <see cref="ComponentDisposal"/> instead of thrown, so that Autofac goes on to<br/>
   /// dispose the rest.
   ///</summary>
   ///<remarks>
   /// It is only <see cref="IAsyncDisposable"/>, as a component that is only <see cref="IAsyncDisposable"/> is, so that Autofac's<br/>
   /// synchronous disposal treats it as it would treat such a component. A disposable component's stand-in is a<br/>
   /// <see cref="SynchronouslyDisposableRelease"/>.
   ///</remarks>
   class Release : IAsyncDisposable
   {
      readonly object _component;
      readonly ComponentDisposal _componentDisposal;

      internal Release(object component, ComponentDisposal componentDisposal)
      {
         _component = component;
         _componentDisposal = componentDisposal;
      }

      ///<summary>Disposes the component as Autofac's asynchronous disposal would: asynchronously if it can be, else synchronously,<br/>
      /// gathering a failure with the <see cref="ComponentDisposal"/> instead of throwing it.</summary>
      public async ValueTask DisposeAsync() => await _componentDisposal._failures.RunAsync(DisposeTheComponentAsync).caf();

      async Task DisposeTheComponentAsync()
      {
         if(_component is IAsyncDisposable asyncDisposable)
            await asyncDisposable.DisposeAsync().caf();
         else
            ((IDisposable)_component).Dispose();
      }

      ///<summary>Disposes the component synchronously, gathering a failure with the <see cref="ComponentDisposal"/> instead of throwing it.</summary>
      private protected void DisposeSynchronously() => _componentDisposal._failures.Run(((IDisposable)_component).Dispose);
   }
}
