using Newtonsoft.Json;
using ErrorEventArgs = Newtonsoft.Json.Serialization.ErrorEventArgs;

namespace Compze.Must._private.Serialization;

/// <summary>
/// Handles every error a <see cref="JsonSerializer"/> reports, at the level of the object graph it is thrown at, and keeps
/// the first as the <see cref="Failure"/>. A limit reached on one of a collection's items is the exception: it stops the
/// collection, and is handled by the level that holds the collection.
/// </summary>
/// <remarks>
/// Newtonsoft catches and rethrows an unhandled error at every level it unwinds through, at a cost of about 10 KB of stack per
/// level, so an error thrown a few hundred levels down overflows the stack, which kills the test process. Handled where it is
/// thrown, it unwinds no further.
/// </remarks>
/// <remarks>
/// A <see cref="SerializationLimitReachedException"/> thrown for one of a collection's items would be thrown for every item
/// after it too. Handled at each item, Newtonsoft goes on through them all, and, since the exception is thrown where the item's
/// object starts, keeps the item on its stack of the objects it is inside, which it searches for each next item: a failure
/// message on a list of a million objects ran for over seven minutes. Left unhandled there, it unwinds one level further.
/// </remarks>
class FirstSerializationError
{
   public FirstSerializationError(JsonSerializer serializer) => serializer.Error += Handle;

   /// <summary>The failure the first error describes, or null when there was none.</summary>
   public SerializationFailure? Failure { get; private set; }

   void Handle(object? sender, ErrorEventArgs arguments)
   {
      Failure ??= SerializationFailure.From(arguments.ErrorContext);
      arguments.ErrorContext.Handled = !StopsTheCollectionItWasThrownFor(arguments);
   }

   /// <summary>
   /// Whether the error is a limit reached on one of a collection's items, reported where it was thrown: Newtonsoft reports an
   /// error at each level it unwinds through, with the <see cref="ErrorEventArgs.CurrentObject"/> of that level, and the same
   /// error context, whose <see cref="Newtonsoft.Json.Serialization.ErrorContext.OriginalObject"/> is that of the first.
   /// </summary>
   static bool StopsTheCollectionItWasThrownFor(ErrorEventArgs arguments) =>
      arguments.ErrorContext is { Error: SerializationLimitReachedException, Member: int }
      && ReferenceEquals(arguments.CurrentObject, arguments.ErrorContext.OriginalObject);
}
