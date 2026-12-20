using Compze.Tessaging.Endpoints;

namespace Compze.Tessaging._private.HandlerAvailability;

///<summary>Limits how long <see cref="IHandlerAvailability"/> waits for a handler.<br/>
/// Unknown and offline handlers share a timeout but produce different diagnostics.</summary>
class HandlerAvailabilityTimeout
{
   ///<summary>The flat 30-second default every endpoint gets unless its composition declares otherwise<br/>
   /// (<see cref="EndpointBuilder.SetHandlerAvailabilityTimeout"/>).</summary>
   internal static readonly HandlerAvailabilityTimeout Default = new(TimeSpan.FromSeconds(30));

   internal TimeSpan Duration { get; }

   internal HandlerAvailabilityTimeout(TimeSpan duration) => Duration = duration;
}
