using Compze.DependencyInjection._internal;
using Compze.DependencyInjection.Abstractions;

namespace Compze.DependencyInjection;

// ReSharper disable once InconsistentNaming extension classes are named {TypeName}CE after the type they extend; here that type is the interface IScopeResolver
public static class IScopeResolverCE
{
   extension(IScopeResolver @this)
   {
      ///<summary>Requires every component of this resolver's scope to have a synchronous dispose method, since the scope will be<br/>
      /// disposed with <see cref="IDisposable.Dispose"/>. Throws an <see cref="InvalidOperationException"/> at once if the scope<br/>
      /// already owns a component that implements only <see cref="IAsyncDisposable"/>, and from then on refuses to create such a<br/>
      /// component in it.</summary>
      ///<remarks>For a runner that must refuse before its work's end, such as before it commits a transaction: call it within<br/>
      /// the work that <see cref="IScopeFactoryCE"/>'s <c>ExecuteInIsolatedScope</c> runs, which ends the scope correctly after a refusal.<br/>
      /// <c>ExecuteInIsolatedScope</c> requires it itself too, when the work returns.</remarks>
      public void RequireSynchronousDisposeMethodOfAllResolvedComponents() =>
         @this.Resolve<DisposalRequirements>().RequireSynchronousDisposeMethodOfAllResolvedComponents();
   }
}
