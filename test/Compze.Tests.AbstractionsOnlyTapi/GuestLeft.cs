using Compze.Tessaging;

namespace Compze.Tests.AbstractionsOnlyTapi;

///<summary>An <see cref="IGuestTevent.Left"/>.</summary>
public class GuestLeft : IGuestTevent.Left
{
   public TessageId Id { get; set; } = TessageId.New();
   public string Name { get; set; } = "";
}
