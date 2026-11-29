using Newtonsoft.Json;

namespace Compze.Must._private.Serialization.Converters;

/// <summary>Writes an <see cref="ExecutionContext"/> as a short marker, instead of serializing its members.</summary>
/// <remarks>
/// An execution context holds the value of every <see cref="AsyncLocal{T}"/> that flowed to where it was captured: whatever
/// any code put there, the test framework's own machinery included, and nothing about the value under assertion. Many
/// objects capture one, such as each callback registered with a <see cref="CancellationTokenSource"/>: serializing a value
/// that held a cancellation token source with one callback reached the test framework's whole graph of test cases, and wrote
/// over ten million characters of it.
/// </remarks>
class ExecutionContextDescriptionJsonConverter : WriteOnlyJsonConverter
{
   public override bool CanConvert(Type objectType) => objectType == typeof(ExecutionContext);

   public override void WriteJson(JsonWriter writer, object? value, JsonSerializer serializer) => writer.WriteValue("(execution context)");
}
