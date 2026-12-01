using System.Runtime.CompilerServices;
using Newtonsoft.Json;

namespace Compze.Must._private.Serialization;

/// <summary>
/// A <see cref="JsonTextWriter"/> that keeps serialization within Must's limits, throwing a
/// <see cref="SerializationLimitReachedException"/> where it would go past one: it refuses to nest objects and arrays deeper than
/// <see cref="DeepestNesting"/> levels, or deeper than the thread's stack allows, and, for a failure message, once the JSON is
/// longer than <see cref="LongestJsonForAFailureMessage"/> characters, to start another object or array, or to write another member
/// or item after the first of its object or array.
/// </summary>
/// <remarks>
/// Each limit on nesting keeps a deep graph from taking the test process down. The stack: a stack overflow kills the process and
/// every test running in it, and no catch can stop it. The fixed depth: indented JSON grows with the square of the depth, since
/// every line is indented by its depth, and the stack's limit grows with the stack, about a thousand levels per megabyte. Stopping
/// only where the stack runs out let a thread with a large stack build gigabytes of JSON: the Linux CI runners' test threads ran
/// out of memory, and on a 32 MB stack the out-of-memory exception, thrown that close to the stack's end, overflowed it. Stopping
/// at <see cref="DeepestNesting"/> levels keeps the JSON to a dozen megabytes or so, and makes where Must stops the same on every
/// machine whose test threads have a stack of a megabyte or more.
/// </remarks>
/// <remarks>
/// The limit on length keeps any value from stalling its failure message. A graph need not be deep to have immense JSON: Must
/// writes an object each time it reaches it, by every path that leads to it, so a graph whose objects are shared by many others
/// can write the same objects countless times, and a graph that leads into the runtime or the test framework can be huge. A
/// comparison, as <see cref="DeepEqualAssertions"/>' assertions make, has no limit on length: what it compares must be all of
/// both values.
/// </remarks>
/// <remarks>
/// The checks alone are not enough: Newtonsoft catches and rethrows an exception at every level it unwinds through, at a
/// cost of about 10 KB of stack per level, so an exception thrown deep down would overflow the stack anyway.
/// The <see cref="FirstSerializationError"/> handles every serialization error at the level it is thrown, which avoids that.
/// Newtonsoft then goes on with the next member, which the writer refuses too, and stops a collection at the first item it
/// refuses, so once the JSON is too long, serialization ends promptly.
/// </remarks>
class LimitingJsonWriter : JsonTextWriter
{
   /// <summary>The deepest nesting of objects and arrays Must serializes.</summary>
   internal const int DeepestNesting = 1_000;

   /// <summary>The length of JSON, in characters, past which Must writes no other object, array, member or item for a failure message.</summary>
   internal const int LongestJsonForAFailureMessage = 10_000_000;

   readonly StringWriter _json;
   readonly int _longestJson;

   LimitingJsonWriter(StringWriter json, int longestJson) : base(json)
   {
      _json = json;
      _longestJson = longestJson;
   }

   /// <summary>A writer that limits both the nesting and the length of the JSON it writes to <paramref name="json"/>.</summary>
   public static LimitingJsonWriter ForAFailureMessage(StringWriter json) => new(json, LongestJsonForAFailureMessage);

   /// <summary>A writer that limits only the nesting of the JSON it writes to <paramref name="json"/>.</summary>
   public static LimitingJsonWriter ForAComparison(StringWriter json) => new(json, int.MaxValue);

   public override void WriteStartObject()
   {
      ThrowIfAnotherLevelWouldGoPastALimit();
      base.WriteStartObject();
   }

   public override void WriteStartArray()
   {
      ThrowIfAnotherLevelWouldGoPastALimit();
      base.WriteStartArray();
   }

   /// <summary>Newtonsoft writes the delimiter before every member of an object, and every item of an array, but the first.</summary>
   protected override void WriteValueDelimiter()
   {
      ThrowIfTheJsonIsTooLong();
      base.WriteValueDelimiter();
   }

   void ThrowIfAnotherLevelWouldGoPastALimit()
   {
      if(AnotherLevelWouldNestTooDeep)
         throw new SerializationNestsTooDeepException(Top);

      ThrowIfTheJsonIsTooLong();
   }

   void ThrowIfTheJsonIsTooLong()
   {
      if(TheJsonIsTooLong)
         throw new SerializationGrowsTooLongException(Length);
   }

   bool AnotherLevelWouldNestTooDeep => Top >= DeepestNesting || !RuntimeHelpers.TryEnsureSufficientExecutionStack();

   bool TheJsonIsTooLong => Length > _longestJson;

   int Length => _json.GetStringBuilder().Length;
}
