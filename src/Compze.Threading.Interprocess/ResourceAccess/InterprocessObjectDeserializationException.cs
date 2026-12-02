namespace Compze.Threading.Interprocess.ResourceAccess;

///<summary>The stored bytes of an <see cref="IInterprocessObject{T}"/> could not be decoded. The original bytes remain available to another reader.</summary>
public sealed class InterprocessObjectDeserializationException : Exception
{
   internal InterprocessObjectDeserializationException(string filePath, Exception innerException)
      : base($"Could not deserialize the interprocess object in '{filePath}'. Its bytes were preserved. Check the original error and the serializer version. "
           + "If the state must be rebuilt, stop every process using this file, delete it, then restart those processes.", innerException) {}
}
