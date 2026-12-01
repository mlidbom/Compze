using System.Globalization;

namespace Compze.Must._private.Serialization;

/// <summary>
/// Thrown by <see cref="LimitingJsonWriter"/> when a value's JSON grows longer than <see cref="LimitingJsonWriter.LongestJson"/>
/// characters.
/// </summary>
class SerializationGrowsTooLongException(int length)
   : SerializationLimitReachedException($"The value's JSON grows longer than Must serializes: Must stopped at {InCharacters(length)}. It serializes at most {InCharacters(LimitingJsonWriter.LongestJson)}. Leave out what makes it long, with the rules ExcludeMember and ExcludeType, or assert on a smaller part of it.")
{
   static string InCharacters(int length) => $"{length.ToString("N0", CultureInfo.InvariantCulture)} characters";
}
