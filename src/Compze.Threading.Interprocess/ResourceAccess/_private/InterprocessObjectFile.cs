using System.Buffers.Binary;

namespace Compze.Threading.Interprocess.ResourceAccess._private;

///<summary>The committed bytes of an <see cref="IInterprocessObject{T}"/>. Its mutex serializes access, including first creation and deletion.</summary>
sealed class InterprocessObjectFile
{
   const int HeaderSize = sizeof(int);
   readonly int _maxBytes;
   readonly string _stagingPath;
   internal string FilePath { get; }

   internal InterprocessObjectFile(FileInfo file, int maxBytes)
   {
      FilePath = file.FullName;
      _stagingPath = FilePath + ".pending";
      _maxBytes = maxBytes;
   }

   internal void CreateIfMissing(Func<byte[]> serializeDefault)
   {
      if(!File.Exists(FilePath)) Write(serializeDefault(), overwrite: false);
   }

   internal byte[] Read()
   {
      using var file = File.Open(FilePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
      if(file.Length < HeaderSize) throw InvalidContent("The length header is incomplete.");
      Span<byte> header = stackalloc byte[HeaderSize];
      file.ReadExactly(header);
      var length = BinaryPrimitives.ReadInt32LittleEndian(header);
      if(length < 0 || length > file.Length - HeaderSize) throw InvalidContent($"The file holds {file.Length - HeaderSize} bytes after its header, which declares {length}.");
      var content = new byte[length];
      file.ReadExactly(content);
      return content;
   }

   InterprocessObjectDeserializationException InvalidContent(string reason) => new(FilePath, new InvalidDataException(reason));

   ///<summary>Publishes the complete value in one same-directory rename. A process that dies during the write leaves the previous commit readable.</summary>
   internal void Write(byte[] content, bool overwrite = true)
   {
      if(content.Length > _maxBytes)
         throw new InvalidOperationException($"Data size {content.Length} exceeds maximum capacity {_maxBytes} bytes");
      File.Delete(_stagingPath); // A killed writer can leave its staging file owned by a different account.
      using(var staging = File.Open(_stagingPath, FileMode.CreateNew, FileAccess.Write, FileShare.Read | FileShare.Delete))
      {
         Span<byte> header = stackalloc byte[HeaderSize];
         BinaryPrimitives.WriteInt32LittleEndian(header, content.Length);
         staging.Write(header);
         staging.Write(content);
         staging.SetLength((long)HeaderSize + _maxBytes);
      }
      File.Move(_stagingPath, FilePath, overwrite);
   }

   internal void Delete()
   {
      File.Delete(_stagingPath);
      File.Delete(FilePath);
   }
}
