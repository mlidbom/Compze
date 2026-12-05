namespace Compze.DependencyInjection.Autofac._private;

partial class ComponentDisposal
{
   ///<summary>
   /// The <see cref="Release"/> of a component that is <see cref="IDisposable"/>: it is <see cref="IDisposable"/> too, so that Autofac's<br/>
   /// synchronous disposal calls the component's <see cref="IDisposable.Dispose"/>, as it would without the stand-in.
   ///</summary>
   sealed class SynchronouslyDisposableRelease(IDisposable component, ComponentDisposal componentDisposal) : Release(component, componentDisposal), IDisposable
   {
      public void Dispose() => DisposeSynchronously();
   }
}
