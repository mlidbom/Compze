namespace Compze.Serialization.SystemTextJson.Testing._private;

///<summary>The failure of <see cref="ISerializationSamples.AssertEachReadsBack"/>, listing what it found.</summary>
sealed class SerializationSamplesException(string message) : Exception(message);
