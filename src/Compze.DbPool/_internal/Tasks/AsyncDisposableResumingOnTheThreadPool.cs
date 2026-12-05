using System.Runtime.CompilerServices;

namespace Compze.DbPool._internal.Tasks;

///<summary>What <c>await using(disposable.caf())</c> disposes, in place of the BCL's <see cref="ConfiguredAsyncDisposable"/>: the await<br/>
/// of the disposal resumes on the thread pool, as <see cref="ConfigureAwaitCE"/> describes. The code the compiler generates for<br/>
/// <c>await using</c> calls <see cref="DisposeAsync"/>, and no other code needs to.</summary>
#pragma warning disable CA1815 // Used only by the code the compiler generates for await using, it is never compared: the BCL's ConfiguredAsyncDisposable has no equality either.
readonly struct AsyncDisposableResumingOnTheThreadPool
#pragma warning restore CA1815
{
   //todo:compze: a copy of Compze.Threading's AsyncDisposableResumingOnTheThreadPool: see ConfigureAwaitCE beside it.

   readonly IAsyncDisposable _asyncDisposable;

   internal AsyncDisposableResumingOnTheThreadPool(IAsyncDisposable asyncDisposable) => _asyncDisposable = asyncDisposable;

   ///<summary>Disposes the object, for <c>await using</c> to await.</summary>
   public ValueTaskAwaitableResumingOnTheThreadPool DisposeAsync() => new(_asyncDisposable.DisposeAsync());
}
