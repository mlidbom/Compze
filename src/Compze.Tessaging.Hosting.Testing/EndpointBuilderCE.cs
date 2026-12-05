using Compze.Abstractions.Time;
using Compze.Tessaging.Endpoints;

namespace Compze.Tessaging.Hosting.Testing;

///<summary>Controls an endpoint's administration clock and queues for repeatable tests of failure observation.</summary>
public static class EndpointBuilderCE
{
   extension(EndpointBuilder @this)
   {
      ///<summary>Uses <paramref name="timeSource"/> to supply UTC times for failed tessage marks on this endpoint.</summary>
      public void UseFailureMarkTimeSource(IUtcTimeTimeSource timeSource)
      {
         //review-naming: UseFailureMarkTimeSource fixes or advances an endpoint's clock for failure marks in a test.
         @this.UseInboxTimeSource(timeSource);
      }

      ///<summary>Sets the clock that decides when scheduled work is due and timestamps failures in this endpoint's inbox.
      /// Moving a <see cref="Compze.Abstractions.Time.Testing.ManualUtcTimeSource"/> wakes the inbox before the setter returns.</summary>
      public void UseInboxTimeSource(IUtcTimeTimeSource timeSource)
      {
         //review-naming: UseInboxTimeSource sets the clock for both scheduled work and failure marks.
         @this.UseInboxTimeSource(timeSource);
      }

      ///<summary>Bounds each queue for publishing or observing administration tevents to <paramref name="capacity"/> items.</summary>
      public void LimitAdministrationTeventQueuesTo(int capacity)
      {
         //review-naming: LimitAdministrationTeventQueuesTo lets a test cause an observable queue overflow.
         @this.LimitAdministrationTeventQueuesTo(capacity);
      }
   }
}
