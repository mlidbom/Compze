namespace Compze.Threading.Interprocess.ResourceAccess;

///<summary>The stored bytes of an <see cref="IInterprocessObject{T}"/> could not be decoded. The original bytes remain available to another reader.<br/>
/// Code that knows starting over is safe calls <see cref="IInterprocessObject{T}.ReplaceIfUnreadable"/>, which writes a new value and keeps these bytes in a file beside the object's file,
/// unless another process has started over first.<br/>
/// The message says how to start over by hand, for whoever runs the processes and can't change their code.</summary>
public sealed class InterprocessObjectDeserializationException : Exception
{
   internal InterprocessObjectDeserializationException(string filePath, Exception innerException)
      : base($"Could not deserialize the interprocess object in '{filePath}'. Its bytes were preserved. Check the original error and the serializer version. "
           + "If the state must be rebuilt, stop every process using this file, delete it, then restart those processes.", innerException) =>
      FilePath = filePath;

   ///<summary>The full path of the file whose bytes could not be decoded: for whoever looks into the damage.</summary>
   public string FilePath { get; }
}
