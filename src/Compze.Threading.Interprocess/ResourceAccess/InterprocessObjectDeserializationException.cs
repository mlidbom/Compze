namespace Compze.Threading.Interprocess.ResourceAccess;

///<summary>The stored bytes of an <see cref="IInterprocessObject{T}"/> could not be decoded. The original bytes remain available to another reader.<br/>
/// To start over, <see cref="IInterprocessObject{T}.Replace"/> writes a new value and keeps these bytes in a file beside the object's file.</summary>
public sealed class InterprocessObjectDeserializationException : Exception
{
   internal InterprocessObjectDeserializationException(string filePath, Exception innerException)
      : base($"Could not deserialize the interprocess object in '{filePath}'. Its bytes were preserved. Check the original error and the serializer version. "
           + "To start over, replace the object's value: the bytes that could not be read are then kept in a file beside this one.", innerException) =>
      FilePath = filePath;

   ///<summary>The full path of the file whose bytes could not be decoded: for whoever looks into the damage.</summary>
   public string FilePath { get; }
}
