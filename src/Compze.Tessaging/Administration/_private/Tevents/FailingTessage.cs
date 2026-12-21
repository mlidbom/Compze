using Compze.Internals.SystemBX.ReflectionBX;
using Compze.Tessaging.Endpoints;
using Compze.Tessaging.TessageTypes;

namespace Compze.Tessaging.Administration._private.Tevents;

///<summary>Captures a failed handling attempt for administration observers. The dispatcher formats<br/>
/// the type outside the handling path.</summary>
class FailingTessage
{
   readonly Type _type;

   internal FailingTessage(TessageId id, EndpointId sender, Type type, ITessage? applicationTessage, int failedHandlingAttempts, TimeSpan failingDuration)
   {
      Id = id;
      Sender = sender;
      _type = type;
      Tessage = applicationTessage;
      FailedHandlingAttempts = failedHandlingAttempts;
      FailingDuration = failingDuration;
   }

   internal TessageId Id { get; }
   internal EndpointId Sender { get; }
   internal int FailedHandlingAttempts { get; }
   internal TimeSpan FailingDuration { get; }

   ///<summary>The full name of the tessage's type, as the endpoint's administration lists it (see <see cref="FailedTessageResource.TessageTypeName"/>).</summary>
   internal string TypeName => _type.GetFullNameCompilable();

   ///<summary>The application tessage, unwrapped for tevents, or null if deserialization failed.</summary>
   internal ITessage? Tessage { get; }
}
