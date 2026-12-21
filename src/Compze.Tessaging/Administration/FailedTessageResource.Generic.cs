using Compze.Tessaging.Endpoints;
using Compze.Tessaging.TessageTypes;
using Compze.Tessaging._internal.SqlLayer;

namespace Compze.Tessaging.Administration;

///<summary>A <see cref="FailedTessageResource"/> with the application tessage that failed handling.</summary>
public sealed class FailedTessageResource<TTessage> : FailedTessageResource where TTessage : ITessage
{
   internal FailedTessageResource(ITessagingSqlLayer.FailedTessage failed, EndpointId endpoint, TTessage tessage) : base(failed, endpoint) => Tessage = tessage;

   ///<summary>The tessage deserialized by the endpoint. For a tevent this is the tevent inside its publisher wrapper.</summary>
   public TTessage Tessage { get; }
}
