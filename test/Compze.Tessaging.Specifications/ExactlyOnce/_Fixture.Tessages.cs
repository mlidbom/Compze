using System.Collections.Concurrent;
using Compze.Tessaging.TessageTypes;

// ReSharper disable PropertyCanBeMadeInitOnly.Global serialization...
// ReSharper disable MemberCanBeInternal serialization...

namespace Compze.Tessaging.Specifications.ExactlyOnce;

///<summary>An exactly-once tommand carrying its place in the order the specification sends tommands in. One made by<br/>
/// <see cref="WhichNoEndpointCanDeserialize"/> fails every deserialization, as a body that the receiving endpoint's version of the<br/>
/// tommand's type can't read would.</summary>
public class NumberedExactlyOnceTommand : Remotable.ExactlyOnce.Tommand
{
   bool _noEndpointCanDeserializeIt;

   // ReSharper disable once UnusedMember.Global Used by the serializer.
   public NumberedExactlyOnceTommand() {}
   public NumberedExactlyOnceTommand(int number) => Number = number;

   ///<summary>A tommand numbered <paramref name="number"/> that no endpoint can deserialize: each deserialization fails with an<br/>
   /// <see cref="IntentionalDeserializationFailureException"/>.</summary>
   public static NumberedExactlyOnceTommand WhichNoEndpointCanDeserialize(int number) => new(number) { _noEndpointCanDeserializeIt = true };

   public int Number { get; set; }

   ///<summary>Whether no endpoint can deserialize the tommand. Deserializing sets it, which is where such a tommand fails.</summary>
   // ReSharper disable once UnusedMember.Global Used by the serializer.
   public bool NoEndpointCanDeserializeIt
   {
      get => _noEndpointCanDeserializeIt;
      set => _noEndpointCanDeserializeIt = value ? throw IntentionalDeserializationFailureException.OfATommandNoEndpointCanDeserialize() : value;
   }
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

///<summary>What deserializing a tessage made to fail it throws: a <see cref="NumberedExactlyOnceTevent"/> made to fail its first<br/>
/// deserialization, or a <see cref="NumberedExactlyOnceTommand"/> no endpoint can deserialize.</summary>
public class IntentionalDeserializationFailureException : Exception
{
   public IntentionalDeserializationFailureException(TessageId teventId) : base($"Intentional failure of the first deserialization of tevent {teventId}") {}

   IntentionalDeserializationFailureException(string message) : base(message) {}

   internal static IntentionalDeserializationFailureException OfATommandNoEndpointCanDeserialize() =>
      new("Intentional failure of the deserialization of a tommand no endpoint can deserialize");
}

///<summary>What the receiver's handler throws on a try the specification scripts to fail.</summary>
public class IntentionalHandlerFailureException(int tommandNumber, int tryNumber)
   : Exception($"Intentional failure of try {tryNumber} of tommand {tommandNumber}")
{
   public int TommandNumber { get; } = tommandNumber;
}

public class IntentionalAdministrationObserverFailureException()
   : Exception("Intentional failure of the Receiver's observer of administration tevents");
