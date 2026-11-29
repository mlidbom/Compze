using System.Globalization;
using System.Text;
using Compze.Must._private.Serialization.Rules;
using Newtonsoft.Json;

namespace Compze.Must._private.Serialization;

/// <summary>
/// A value serialized the way Must shows and compares values: its JSON, or, when Must could not serialize it, the
/// <see cref="SerializationFailure"/> that says why.
/// </summary>
/// <remarks>
/// Serializing a value runs code Must does not control, every getter in the object graph, so it can fail. A failure
/// must never take the assertion's own message with it, must never take the test process down, and must never stall a
/// failure message: the <see cref="FirstSerializationError"/> handles every error at most one level above where it is thrown, and the
/// <see cref="LimitingJsonWriter"/> stops a graph nested too deep, and, for a failure message, JSON grown too long.
/// </remarks>
class SerializedValue
{
   SerializedValue(string? json, SerializationFailure? failure)
   {
      Json = json;
      Failure = failure;
   }

   /// <summary>Why Must could not serialize the value, or null when it could.</summary>
   public SerializationFailure? Failure { get; }

   public bool Succeeded => Failure == null;

   /// <summary>The value's JSON. Only a value that <see cref="Succeeded"/> has one.</summary>
   public string Json => field._assert().NotNull();

   /// <summary>The value serialized as failure messages show values: every member, by <paramref name="rules"/>, within every limit of the <see cref="LimitingJsonWriter"/>.</summary>
   public static SerializedValue ForAFailureMessage(object? value, SerializationRules rules) =>
      Of(value, MemberVisibility.AllMembers, rules, LimitingJsonWriter.ForAFailureMessage);

   /// <summary>The value serialized as <see cref="DeepEqualAssertions"/>' assertions compare values: the members <paramref name="visibility"/> includes, by <paramref name="rules"/>, however long its JSON grows.</summary>
   public static SerializedValue ForAComparison(object? value, MemberVisibility visibility, SerializationRules rules) =>
      Of(value, visibility, rules, LimitingJsonWriter.ForAComparison);

   static SerializedValue Of(object? value, MemberVisibility visibility, SerializationRules rules, Func<StringWriter, LimitingJsonWriter> limitingWriterFor)
   {
      var serializer = JsonSerializer.Create(rules.SettingsFor(visibility));
      var firstError = new FirstSerializationError(serializer);

      using var json = new StringWriter(new StringBuilder(256), CultureInfo.InvariantCulture);
      using(var writer = limitingWriterFor(json))
      {
         writer.Formatting = serializer.Formatting;
         serializer.Serialize(writer, value);
      }

      return firstError.Failure is {} failure
                ? new SerializedValue(null, failure)
                : new SerializedValue(json.ToString(), null);
   }
}
