using System.Collections.Concurrent;
using Compze.Tessaging.TessageTypes;

// ReSharper disable PropertyCanBeMadeInitOnly.Global serialization...
// ReSharper disable MemberCanBeInternal serialization...

namespace Compze.Tessaging.Specifications.ExactlyOnce;

///<summary>An exactly-once tommand carrying its place in the order the specification sends tommands in.</summary>
public class NumberedExactlyOnceTommand : Remotable.ExactlyOnce.Tommand
{
   // ReSharper disable once UnusedMember.Global Used by the serializer.
   public NumberedExactlyOnceTommand() {}
   public NumberedExactlyOnceTommand(int number) => Number = number;

   public int Number { get; set; }
}

///<summary>A number an exactly-once specification publishes: its place in the order the specification publishes tevents in.</summary>
public interface INumberTevent : IExactlyOnceTevent
{
   int Number { get; }

   ///<summary>The specification published the number.</summary>
   interface Published : INumberTevent;
}

///<summary>The <see cref="INumberTevent.Published"/> the specification publishes. One made by<br/>
/// <see cref="WhoseFirstDeserializationFails"/> fails the first time it is deserialized, as a body that an endpoint's version<br/>
/// of the tevent's type can't read would, and deserializes from then on.</summary>
public class NumberedExactlyOnceTevent : INumberTevent.Published
{
   static readonly ConcurrentDictionary<TessageId, byte> IdsOfTheTeventsWhoseNextDeserializationFails = new();

   // ReSharper disable once UnusedMember.Global Used by the serializer.
   public NumberedExactlyOnceTevent() {}
   public NumberedExactlyOnceTevent(int number) => Number = number;

   ///<summary>A tevent numbered <paramref name="number"/> whose first deserialization fails with an<br/>
   /// <see cref="IntentionalDeserializationFailureException"/>.</summary>
   public static NumberedExactlyOnceTevent WhoseFirstDeserializationFails(int number)
   {
      var tevent = new NumberedExactlyOnceTevent(number);
      IdsOfTheTeventsWhoseNextDeserializationFails.TryAdd(tevent.Id, 0);
      return tevent;
   }

   ///<summary>The tevent's identity. Deserializing sets it, which is where a tevent made by<br/>
   /// <see cref="WhoseFirstDeserializationFails"/> fails, once.</summary>
   public TessageId Id
   {
      get;
      set
      {
         if(IdsOfTheTeventsWhoseNextDeserializationFails.TryRemove(value, out _)) throw new IntentionalDeserializationFailureException(value);
         field = value;
      }
   } = TessageId.New();

   public int Number { get; set; }
}

///<summary>What deserializing a <see cref="NumberedExactlyOnceTevent"/> made to fail its first deserialization throws.</summary>
public class IntentionalDeserializationFailureException(TessageId teventId)
   : Exception($"Intentional failure of the first deserialization of tevent {teventId}");

///<summary>What the receiver's handler throws on a try the specification scripts to fail.</summary>
public class IntentionalHandlerFailureException(int tommandNumber, int tryNumber)
   : Exception($"Intentional failure of try {tryNumber} of tommand {tommandNumber}")
{
   public int TommandNumber { get; } = tommandNumber;
}

public class IntentionalAdministrationObserverFailureException()
   : Exception("Intentional failure of the Receiver's observer of administration tevents");
