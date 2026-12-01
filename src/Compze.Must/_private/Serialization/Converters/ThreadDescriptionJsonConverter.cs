using Newtonsoft.Json;

namespace Compze.Must._private.Serialization.Converters;

/// <summary>
/// Writes a <see cref="Thread"/> as a short description, its managed thread id, its name if it has one, and its state,
/// instead of serializing its members.
/// </summary>
/// <remarks>
/// A thread's members lead into its execution context, and from there to whatever any code put in an
/// <see cref="AsyncLocal{T}"/>, such as the test framework's own machinery: serializing a value that held a thread failed
/// on the test framework's console encoding, and serializing another ran for over ten minutes before a stack dump showed
/// why. Its public getters are no way around that: <see cref="Thread.IsBackground"/> and others throw once the thread
/// has ended. Its <see cref="object.ToString"/> names only its type.
/// </remarks>
class ThreadDescriptionJsonConverter : WriteOnlyJsonConverter
{
   public override bool CanConvert(Type objectType) => objectType == typeof(Thread);

   public override void WriteJson(JsonWriter writer, object? value, JsonSerializer serializer)
   {
      var thread = (Thread)value!;
      writer.WriteValue($"(thread {thread.ManagedThreadId}{NamePart(thread)}: {thread.ThreadState})");
   }

   static string NamePart(Thread thread) => thread.Name is {} name ? $" named '{name}'" : "";
}
