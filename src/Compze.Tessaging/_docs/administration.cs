// ReSharper disable All

using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.Tessaging.Administration;
using Compze.Tessaging.Endpoints;
using Compze.Tessaging.Endpoints.ExactlyOnce;
using Compze.Tessaging.TessageTypes;

#pragma warning disable // Documentation example code: deliberately illustrative, not production code.

namespace Compze.Tessaging.Documentation.Administering;

static class AdministrationExample
{
   #region retrying_failed_tessages
   internal static async Task RetryEveryFailedTessageAsync(ITessagingAdministration administration)
   {
      var page = await administration.ThisEndpoint.GetAsync(EndpointAdministration.FailedTessages);
      while(true)
      {
         foreach(var failed in page.FailedTessages)
         {
            Console.WriteLine($"{failed.TessageTypeName} from endpoint {failed.Sender} failed {failed.FailedHandlingAttempts} times: {failed.LastFailure.Message}");
            await administration.ThisEndpoint.PostAsync(failed.Retry);
         }

         if(page.Next is not {} next) break;
         page = await administration.ThisEndpoint.GetAsync(next);
      }
   }
   #endregion
}

#region observing_administration_tevents
class OrdersEndpoint : ExactlyOnceEndpointDeclaration<OrdersEndpoint>, IEndpointIdentity
{
   public static string Name => "Orders";
   public static EndpointId Id { get; } = new(Guid.Parse("5B8E2D41-7C3A-4F69-9E1D-0A6B4C2F8D73"));

   protected override void ObserveAdministrationTevents(IAdministrationTeventObservationRegistrar observe) => observe
      .ForTevent((ITessageHandlingAttemptFailed attemptFailed, IScopeResolver _) =>
       {
          Console.WriteLine($"Handling attempt {attemptFailed.FailedHandlingAttempts} of tessage {attemptFailed.TessageId} failed: {attemptFailed.Failure.Message}");
          return Task.CompletedTask;
       })
      .ForTevent((ITessageMarkedFailed<IExactlyOnceTommand> marked, IScopeResolver _) =>
       {
          Console.WriteLine($"Gave up on the tommand {marked.Tessage.GetType().Name} {marked.TessageId} at {marked.MarkedFailedAt}");
          return Task.CompletedTask;
       })
      .ForTevent(async (IAdministrationTeventsMayHaveBeenMissed missed, IScopeResolver scope) =>
       {
          var navigator = scope.Resolve<ITessagingAdministration>().ThisEndpoint;
          //The stored metadata remains readable even when a failed body cannot be deserialized or validated.
          var tuery = EndpointAdministration.FailedTessagesMarkedSince(missed.ReadFailedTessagesFrom);
          while(tuery != null)
          {
             var page = await navigator.GetAsync(tuery);
             foreach(var failed in page.FailedTessages) Console.WriteLine($"Failed {failed.TessageTypeName} {failed.Id}");
             tuery = page.Next;
          }
       });
}
#endregion
