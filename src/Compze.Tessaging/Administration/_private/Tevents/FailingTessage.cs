using Compze.Internals.SystemCE.ReflectionCE;
using Compze.Tessaging.Endpoints;
using Compze.Tessaging.TessageTypes;

namespace Compze.Tessaging.Administration._private.Tevents;

///<summary>A tessage in the endpoint's inbox whose handling failed, as an administration tevent tells of it: which it is, who<br/>
/// sent it, its type, how its handling has failed so far, and the tessage itself, if a try deserialized it.</summary>
///<remarks>Made on the handling's path, so it holds only what the inbox has at hand: the type's name is written only when the administration tevent is made, off that path.</remarks>
class FailingTessage
{
   readonly Type _type;

   internal FailingTessage(TessageId id, EndpointId sender, Type type, ITessage? applicationTessage, int failedTries, TimeSpan failingTime)
   {
      Id = id;
      Sender = sender;
      _type = type;
      Tessage = applicationTessage;
      FailedTries = failedTries;
      FailingTime = failingTime;
   }

   internal TessageId Id { get; }
   internal EndpointId Sender { get; }
   internal int FailedTries { get; }
   internal TimeSpan FailingTime { get; }

   ///<summary>The full name of the tessage's type, as the endpoint's administration lists it (see <see cref="FailedTessage.TessageTypeName"/>).</summary>
   internal string TypeName => _type.GetFullNameCompilable();

   ///<summary>The tessage as a typed administration tevent tells of it: for a tevent, the tevent its<br/>
   /// <see cref="IPublisherTevent{TTevent}"/> wraps. Null when no try deserialized it.</summary>
   internal ITessage? Tessage { get; }
}
