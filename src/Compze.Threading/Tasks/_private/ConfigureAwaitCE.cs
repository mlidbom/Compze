namespace Compze.Threading.Tasks._private;

///<summary>Compze.Threading's own <c>caf()</c>, which its awaits apply: the await doesn't capture the <see cref="SynchronizationContext"/>,<br/>
/// and the code after it resumes on the thread pool, as <see cref="TaskAwaitableResumingOnTheThreadPool"/> describes. The rest of Compze<br/>
/// awaits through Compze.Internals.SystemCE's public <c>caf()</c>, which returns the same awaitables: Compze.Threading can't reference<br/>
/// Compze.Internals.SystemCE, which references it.</summary>
static class ConfigureAwaitCE
{
   extension(Task @this)
   {
      ///<summary>Awaited, resumes on the thread pool without capturing the <see cref="SynchronizationContext"/>.</summary>
      public TaskAwaitableResumingOnTheThreadPool caf() => new(@this);

      ///<summary>Awaited, resumes on the thread pool without capturing the <see cref="SynchronizationContext"/>, the await configured by<br/>
      /// <paramref name="options"/> as the BCL's <see cref="Task.ConfigureAwait(ConfigureAwaitOptions)"/> configures one: such as by<br/>
      /// <see cref="ConfigureAwaitOptions.SuppressThrowing"/>, by which a failed or canceled task ends the await without throwing.</summary>
      public TaskAwaitableResumingOnTheThreadPool caf(ConfigureAwaitOptions options) => new(@this, options);
   }

   extension<TResult>(Task<TResult> @this)
   {
      ///<summary>Awaited, resumes on the thread pool without capturing the <see cref="SynchronizationContext"/>.</summary>
      public TaskAwaitableResumingOnTheThreadPool<TResult> caf() => new(@this);
   }
}
