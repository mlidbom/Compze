using Compze.Tessaging;

namespace Compze.Tests.AbstractionsOnlyTapi;

///<summary>The <see cref="IGuestTevent.Arrived"/> the greeter publishes.</summary>
public class GuestArrived : IGuestTevent.Arrived
{
   public TessageId Id { get; set; } = TessageId.New();
   public string Name { get; set; } = "";
}
