namespace Compze.Internals.SystemCE.ThreadingCE.TasksCE;

///<summary>What <c>await using(disposable.caf())</c> disposes: the await of the disposal resumes on the thread pool, as<br/>
/// <see cref="ConfigureAwaitCE"/> describes. The code the compiler generates for <c>await using</c> calls <see cref="DisposeAsync"/>,<br/>
/// and no other code needs to.</summary>
#pragma warning disable CA1815 // Used only by the code the compiler generates for await using, it is never compared: the BCL's ConfiguredAsyncDisposable has no equality either.
public readonly struct AsyncDisposableResumingOnTheThreadPool
#pragma warning restore CA1815
{
   readonly IAsyncDisposable _asyncDisposable;

   internal AsyncDisposableResumingOnTheThreadPool(IAsyncDisposable asyncDisposable) => _asyncDisposable = asyncDisposable;

   ///<summary>Disposes the object, for <c>await using</c> to await.</summary>
   public ValueTaskAwaitableResumingOnTheThreadPool DisposeAsync() => new(_asyncDisposable.DisposeAsync());
}
