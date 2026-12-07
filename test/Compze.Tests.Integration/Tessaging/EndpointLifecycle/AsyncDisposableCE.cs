namespace Compze.Tests.Integration.Tessaging.EndpointLifecycle;

static class AsyncDisposableCE
{
   extension(IAsyncDisposable @this)
   {
      ///<summary>Disposes it, and returns what its disposal threw: null when the disposal threw nothing. For a specification<br/>
      /// of what disposal throws, whose assertions then read the result.</summary>
      internal async Task<Exception?> DisposeReturningWhatItThrowsAsync()
      {
         try
         {
            await @this.DisposeAsync();
            return null;
         }
#pragma warning disable CA1031 //What the disposal threw is the specification's subject.
         catch(Exception failure)
#pragma warning restore CA1031
         {
            return failure;
         }
      }
   }
}
