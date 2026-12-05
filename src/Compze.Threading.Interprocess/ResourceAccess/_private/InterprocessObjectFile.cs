using System.Buffers.Binary;

namespace Compze.Threading.Interprocess.ResourceAccess._private;

///<summary>The committed bytes of an <see cref="IInterprocessObject{T}"/>. Its mutex serializes access, including first creation and deletion.</summary>
///<remarks>The file holds <see cref="Format"/>, then the length of the content, then the content, padded to the object's capacity.</remarks>
sealed class InterprocessObjectFile
{
   ///<summary>The version of the format this version keeps the file in: see <see cref="IInterprocessObject.FileFormatVersion"/>.</summary>
   internal const int FormatVersion = 2;

   ///<summary>The first four bytes of every file this version writes, which say what format the rest is in: <see cref="FormatVersion"/>, negated.<br/>
   /// Versions before the format existed wrote the length of the content there, and lock the file by another mutex, so the two must never share<br/>
   /// a file. The format is negative, which such a version refuses as the length of the content, and this version refuses a file that begins<br/>
   /// with anything else.</summary>
   const int Format = -FormatVersion;
   const int HeaderSize = 2 * sizeof(int);
   readonly int _maxBytes;
   readonly string _stagingPath;
   internal string FilePath { get; }
   internal bool Exists => File.Exists(FilePath);

   internal InterprocessObjectFile(FileInfo file, int maxBytes)
   {
      FilePath = file.FullName;
      _stagingPath = FilePath + ".pending";
      _maxBytes = maxBytes;
   }

   internal void CreateIfMissing(Func<byte[]> serializeDefault)
   {
      if(!Exists) Write(serializeDefault(), overwrite: false);
   }

   internal byte[] Read()
   {
      using var file = File.Open(FilePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
      if(file.Length < HeaderSize) throw InvalidContent("The header is incomplete.");
      Span<byte> header = stackalloc byte[HeaderSize];
      file.ReadExactly(header);
      var format = BinaryPrimitives.ReadInt32LittleEndian(header);
      if(format != Format) throw InvalidContent(WhyThisVersionCannotReadTheFormat(format));
      var length = BinaryPrimitives.ReadInt32LittleEndian(header[sizeof(int)..]);
      if(length < 0 || length > file.Length - HeaderSize) throw InvalidContent($"The file holds {file.Length - HeaderSize} bytes after its header, which declares {length}.");
      var content = new byte[length];
      file.ReadExactly(content);
      return content;
   }

   InterprocessObjectDeserializationException InvalidContent(string reason) => new(FilePath, new InvalidDataException(reason));

   static string WhyThisVersionCannotReadTheFormat(int format) =>
      format switch
      {
         >= 0 => "The file doesn't begin with its format: an earlier version of Compze.Threading.Interprocess wrote it, or it is no interprocess object's file. "
               + "A process of an earlier version locks the file by another mutex, so the two can't share it: give this version's object a file of its own.",
         > Format => $"The file is in format version {-format}, which an earlier version of Compze.Threading.Interprocess wrote, and this version, of format "
                   + $"version {FormatVersion}, can't read: give this version's object a file of its own, such as one named by IInterprocessObject.FileFormatVersion.",
         _ => $"The file is in format version {-format}, which a later version of Compze.Threading.Interprocess wrote, and this version, of format "
            + $"version {FormatVersion}, can't read: give this version's object a file of its own, such as one named by IInterprocessObject.FileFormatVersion."
      };

   ///<summary>Publishes the complete value in one same-directory rename. A process that dies during the write leaves the previous commit readable.</summary>
   internal void Write(byte[] content, bool overwrite = true)
   {
      Stage(content);
      File.Move(_stagingPath, FilePath, overwrite);
   }

   ///<summary>Publishes <paramref name="content"/> as <see cref="Write"/> does, after keeping a copy of the committed bytes in a new file beside them, whose path it returns.<br/>
   /// The copy is made once the new value is staged, so a value too large to stage keeps nothing, and the committed file is complete at every moment.</summary>
   internal string WriteKeepingTheCommittedBytes(byte[] content)
   {
      Stage(content);
      var keptIn = $"{FilePath}.unreadable-{DateTime.UtcNow:yyyyMMdd'T'HHmmss'Z'}-{Guid.NewGuid():N}";
      File.Copy(FilePath, keptIn, overwrite: false);
      File.Move(_stagingPath, FilePath, overwrite: true);
      return keptIn;
   }

   void Stage(byte[] content)
   {
      if(content.Length > _maxBytes)
         throw new InvalidOperationException($"Data size {content.Length} exceeds maximum capacity {_maxBytes} bytes");
      File.Delete(_stagingPath); // A killed writer can leave its staging file owned by a different account.
      using var staging = File.Open(_stagingPath, FileMode.CreateNew, FileAccess.Write, FileShare.Read | FileShare.Delete);
      Span<byte> header = stackalloc byte[HeaderSize];
      BinaryPrimitives.WriteInt32LittleEndian(header, Format);
      BinaryPrimitives.WriteInt32LittleEndian(header[sizeof(int)..], content.Length);
      staging.Write(header);
      staging.Write(content);
      staging.SetLength((long)HeaderSize + _maxBytes);
   }

   internal void Delete()
   {
      File.Delete(_stagingPath);
      File.Delete(FilePath);
   }
}
