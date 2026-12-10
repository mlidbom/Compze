using Compze.Tessaging.TessageTypes;

namespace Compze.Tessaging.Specifications.BestEffort;

///<summary>A number a best-effort specification publishes: which of its publications it is.</summary>
public interface INumberTevent : IRemotableTevent
{
   int Number { get; }

   ///<summary>The specification published the number.</summary>
   interface Published : INumberTevent;
}

///<summary>A published number that counts how often its <see cref="Payload"/> is read, and can fail its serialization.</summary>
public class CountedPublication : INumberTevent.Published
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
