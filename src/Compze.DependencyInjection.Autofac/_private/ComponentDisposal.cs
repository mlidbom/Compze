using System.Runtime.ExceptionServices;
using Autofac;
using Autofac.Core;

namespace Compze.DependencyInjection.Autofac._private;

///<summary>
/// Disposes the components Compze creates in one Autofac <see cref="ILifetimeScope"/> when that scope is disposed: every one of them,<br/>
/// even when some fail to dispose, and then throws their failures. There is one per lifetime scope.
///</summary>
///<remarks>
/// Autofac's own disposal of a lifetime scope stops at the first component whose disposal throws, and leaves undisposed every<br/>
/// component created before it. Microsoft DI's disposes them all, and then throws every failure. Compze's containers must behave<br/>
/// the same whichever is plugged in, so Compze registers the components it creates with Autofac as externally owned, and<br/>
/// disposes them through this instead.
///</remarks>
///<remarks>
/// <see cref="DisposeWithItsLifetimeScope"/> gives the lifetime scope's <see cref="IDisposer"/> a <see cref="Release"/> of the component,<br/>
/// right where Autofac would have given it the component, so the components are disposed in the order Autofac would have,<br/>
/// interleaved with those Autofac owns. A <see cref="Release"/> disposes its component and records a failure here instead of throwing it.<br/>
/// The scope's disposer was given this before any <see cref="Release"/>, and so disposes it after all of them. This then throws the<br/>
/// failures, in the order they occurred, as Microsoft DI's <c>ServiceProviderEngineScope</c> does: one as itself, several as an<br/>
/// <see cref="AggregateException"/>.
///</remarks>
sealed partial class ComponentDisposal : IDisposable, IAsyncDisposable
{
   readonly List<Exception> _failures = [];

   ///<summary>Registers <see cref="ComponentDisposal"/> in <paramref name="containerBuilder"/>: one for each lifetime scope, which Autofac disposes.</summary>
   internal static void RegisterIn(global::Autofac.ContainerBuilder containerBuilder) =>
      containerBuilder.Register(_ => new ComponentDisposal())
                      .InstancePerLifetimeScope();

   ///<summary>
   /// Disposes <paramref name="component"/>, if it is disposable, when the lifetime scope that <paramref name="componentContext"/><br/>
   /// creates it in is disposed.
   ///</summary>
   internal static void DisposeWithItsLifetimeScope(object component, IComponentContext componentContext)
   {
      if(component is not (IDisposable or IAsyncDisposable)) return;

      var componentDisposal = componentContext.Resolve<ComponentDisposal>();
      var lifetimeScopesDisposer = componentContext.Resolve<ILifetimeScope>().Disposer;

#pragma warning disable CA2000 //rationale:violation-approved:Magnus-2026-12-05: The lifetime scope's disposer owns the release, and disposes it when the scope is disposed.
      switch(component)
      {
         case IDisposable disposable:
            lifetimeScopesDisposer.AddInstanceForDisposal(new SynchronouslyDisposableRelease(disposable, componentDisposal));
            break;
         case IAsyncDisposable asyncDisposable:
            lifetimeScopesDisposer.AddInstanceForAsyncDisposal(new Release(asyncDisposable, componentDisposal));
            break;
      }
#pragma warning restore CA2000
   }

   void RecordFailure(Exception failure) => _failures.Add(failure);

   ///<summary>Throws the failures to dispose the components, if any: one as itself, several as an <see cref="AggregateException"/>.</summary>
   public void Dispose()
   {
      switch(_failures.Count)
      {
         case 0:
            return;
         case 1:
            ExceptionDispatchInfo.Throw(_failures[0]);
            return;
         default:
            throw new AggregateException(_failures);
      }
   }

   ///<inheritdoc cref="Dispose"/>
   public ValueTask DisposeAsync()
   {
      Dispose();
      return ValueTask.CompletedTask;
   }
}
