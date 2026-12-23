using Compze.Tessaging.Endpoints;
using Compze.Tessaging.TessageTypes;

namespace Compze.Tessaging.Administration._private.Tevents;

///<summary>Captures a failed handling attempt for administration observers. The dispatcher gets the type's name<br/>
/// outside the handling path.</summary>
class FailingTessage
{
   readonly Func<string> _getTypeName;

   internal FailingTessage(TessageId id, EndpointId sender, Func<string> getTypeName, ITessage? applicationTessage, int failedHandlingAttempts, TimeSpan failingDuration)
   {
      Id = id;
      Sender = sender;
      _getTypeName = getTypeName;
      Tessage = applicationTessage;
      FailedHandlingAttempts = failedHandlingAttempts;
      FailingDuration = failingDuration;
   }

   internal TessageId Id { get; }
   internal EndpointId Sender { get; }
   internal int FailedHandlingAttempts { get; }
   internal TimeSpan FailingDuration { get; }

   ///<summary>The full name of the tessage's type, as the endpoint's administration lists it (see <see cref="FailedTessageResource.TessageTypeName"/>).</summary>
   internal string TypeName => _getTypeName();

   ///<summary>The application tessage, unwrapped for tevents, or null if deserialization failed.</summary>
   internal ITessage? Tessage { get; }
}
