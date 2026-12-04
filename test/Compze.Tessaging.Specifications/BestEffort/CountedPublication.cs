using Compze.Tessaging.TessageTypes;

namespace Compze.Tessaging.Specifications.BestEffort;

public interface ICountedPublication : IRemotableTevent
{
   int Number { get; }
}

public class CountedPublication : ICountedPublication
{
   int _payloadReads;
   string _payload = "";
   public int Number { get; set; }
   internal int PayloadReads => _payloadReads;
   internal bool FailSerialization { get; init; }
   public string Payload
   {
      get
      {
         _payloadReads++;
         if(FailSerialization) throw new InvalidOperationException("The publication cannot be serialized.");
         return _payload;
      }
      set => _payload = value;
   }
}
