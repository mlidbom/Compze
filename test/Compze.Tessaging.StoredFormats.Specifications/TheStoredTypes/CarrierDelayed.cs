using Compze.Tessaging;
using Compze.Tessaging.TessageTypes;
using JetBrains.Annotations;

namespace Compze.Tessaging.StoredFormats.Specifications.TheStoredTypes;

interface ICarrierDelayed : IExactlyOnceTevent;

///<summary>A tevent of no taggregate, which an endpoint stores in the wrapper that Compze publishes it in.</summary>
[UsedImplicitly(ImplicitUseTargetFlags.WithMembers)] //Its members are read and written by Compze's serializer.
sealed class CarrierDelayed(string carrier) : ICarrierDelayed
{
   public TessageId Id { get; private set; } = TessageId.New();
   public string Carrier { get; private set; } = carrier;
}
