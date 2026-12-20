namespace Compze.Tests.Common.Serialization;

///<summary>An interface this assembly maps to a GUID, with <see cref="PercentOff"/> an implementation it maps too: for specifications whose<br/>
/// values of it are also types of another assembly, one declared stable-named, whose types retain their .NET names.</summary>
public interface IDiscount
{
   ///<summary>How many percent of the price the discount takes off.</summary>
   int Percent { get; }
}

///<summary>An implementation of <see cref="IDiscount"/> mapped to a GUID of its own.</summary>
public class PercentOff(int percent) : IDiscount
{
   public int Percent { get; } = percent;
}
