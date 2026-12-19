using Compze.DependencyInjection._internal;
using Compze.DependencyInjection.Abstractions;

namespace Compze.DependencyInjection;

// ReSharper disable once InconsistentNaming extension classes are named {TypeName}CE after the type they extend; here that type is the interface IScopeResolver
public static class IScopeResolverCE
{
   extension(IScopeResolver @this)
   {
      ///<summary>Declares that this resolver's scope will be disposed synchronously, with <see cref="IDisposable.Dispose"/>. Throws<br/>
      /// an <see cref="InvalidOperationException"/> at once if the scope already owns a component that implements only<br/>
      /// <see cref="IAsyncDisposable"/>, and from then on refuses to create such a component in it. Each refusal names<br/>
      /// <paramref name="asynchronousRunner"/>, the runner to use instead.</summary>
      ///<remarks>For a runner that must refuse before its work's end, such as before it commits a transaction: call it within<br/>
      /// the work that <see cref="IScopeFactoryCE"/>'s <c>ExecuteInIsolatedScope</c> runs, which ends the scope correctly after a refusal.<br/>
      /// <c>ExecuteInIsolatedScope</c> seals the scope itself when the work returns, and a refusal names the runner that sealed it first.</remarks>
      public void SealForSynchronousDisposal(string asynchronousRunner)
      {
         //review-naming: SealForSynchronousDisposal and its asynchronousRunner, public since the unit of work left this package.
         @this.Resolve<DisposalRequirements>().SealForSynchronousDisposal(asynchronousRunner);
      }
   }
}
