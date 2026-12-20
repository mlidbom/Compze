using System.Collections.Concurrent;
using Compze.Tessaging.TessageTypes;

// ReSharper disable PropertyCanBeMadeInitOnly.Global serialization...
// ReSharper disable MemberCanBeInternal serialization...

namespace Compze.Tessaging.Specifications.ExactlyOnce;

///<summary>An exactly-once tommand carrying its position in the order the specification sends tommands in. One made by<br/>
/// <see cref="CreateUndeserializable"/> fails every deserialization, as a body that the receiving endpoint's version of the<br/>
/// tommand's type can't read would.</summary>
public class NumberedExactlyOnceTommand : Remotable.ExactlyOnce.Tommand
{
   bool _failDeserialization;

   // ReSharper disable once UnusedMember.Global Used by the serializer.
   public NumberedExactlyOnceTommand() {}
   public NumberedExactlyOnceTommand(int number) => Number = number;

   ///<summary>A tommand numbered <paramref name="number"/> that no endpoint can deserialize: each deserialization fails with an<br/>
   /// <see cref="IntentionalDeserializationFailureException"/>.</summary>
   public static NumberedExactlyOnceTommand CreateUndeserializable(int number) => new(number) { _failDeserialization = true };

   public int Number { get; set; }

   ///<summary>Whether no endpoint can deserialize the tommand. Deserializing sets it, which is where such a tommand fails.</summary>
   // ReSharper disable once UnusedMember.Global Used by the serializer.
   public bool NoEndpointCanDeserializeIt
   {
      get => _failDeserialization;
      set => _failDeserialization = value ? throw IntentionalDeserializationFailureException.CreateForUndeserializableTommand() : value;
   }
}

///<summary>A number an exactly-once specification publishes, its position in the order the specification publishes tevents in.</summary>
public interface INumberTevent : IExactlyOnceTevent
{
   int Number { get; }

   ///<summary>The specification published the number.</summary>
   interface Published : INumberTevent;
}

///<summary>The <see cref="INumberTevent.Published"/> the specification publishes. One made by<br/>
/// <see cref="CreateWithFirstDeserializationFailure"/> fails the first time it is deserialized, as a body that an endpoint's version<br/>
/// of the tevent's type can't read would, and deserializes from then on.</summary>
public class NumberedExactlyOnceTevent : INumberTevent.Published
{
   static readonly ConcurrentDictionary<TessageId, byte> TeventIdsPendingDeserializationFailure = new();

   // ReSharper disable once UnusedMember.Global Used by the serializer.
   public NumberedExactlyOnceTevent() {}
   public NumberedExactlyOnceTevent(int number) => Number = number;

   ///<summary>A tevent numbered <paramref name="number"/> whose first deserialization fails with an<br/>
   /// <see cref="IntentionalDeserializationFailureException"/>.</summary>
   public static NumberedExactlyOnceTevent CreateWithFirstDeserializationFailure(int number)
   {
      var tevent = new NumberedExactlyOnceTevent(number);
      TeventIdsPendingDeserializationFailure.TryAdd(tevent.Id, 0);
      return tevent;
   }

   ///<summary>The tevent's identity. Deserializing sets it, which is where a tevent made by<br/>
   /// <see cref="CreateWithFirstDeserializationFailure"/> fails, once.</summary>
   public TessageId Id
   {
      get;
      set
      {
         if(TeventIdsPendingDeserializationFailure.TryRemove(value, out _)) throw new IntentionalDeserializationFailureException(value);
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

   internal static IntentionalDeserializationFailureException CreateForUndeserializableTommand() =>
      new("Intentional failure of the deserialization of a tommand no endpoint can deserialize");
}

///<summary>What the receiver's handler throws on a handling attempt scheduled to fail.</summary>
public class IntentionalHandlerFailureException(int tommandNumber, int attemptNumber)
   : Exception($"Intentional failure of handling attempt {attemptNumber} of tommand {tommandNumber}")
{
   public int TommandNumber { get; } = tommandNumber;
}

public class IntentionalAdministrationObserverFailureException()
   : Exception("Intentional failure of the Receiver's observer of administration tevents");
