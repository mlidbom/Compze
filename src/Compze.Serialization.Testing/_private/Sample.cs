using System.Security.Cryptography;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using Compze.SerializedData;

namespace Compze.Serialization.Testing._private;

///<summary>A serialization sample: the JSON a store wrote of a value, with the <see cref="ISampledStore.SampleKind"/> of its store, what the store<br/>
/// knows the value as: a type id, or a name, such as that of the folder a taggregate class's snapshots are in, and the serialized data<br/>
/// versions it was stored at.</summary>
///<remarks>Stored in a file of its own, which holds the JSON as the store wrote it, the versions unless every assembly was at version 0,<br/>
/// and, for whoever reads the file, the .NET name its type had when it was written.</remarks>
sealed class Sample
{
   static readonly JsonSerializerOptions Readable = new() { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

   Sample(string kind, string storedAs, string writtenAs, SerializedDataVersions serializedDataVersions, string json, FileInfo? file)
   {
      Kind = kind;
      StoredAs = storedAs;
      WrittenAs = writtenAs;
      SerializedDataVersions = serializedDataVersions;
      Json = json;
      File = file;
   }

   ///<summary>The <see cref="ISampledStore.SampleKind"/> of the store that wrote the value.</summary>
   internal string Kind { get; }

   ///<summary>What the store knows the value as: a type id, or a name that outlives renaming the class.</summary>
   internal string StoredAs { get; }

   ///<summary>Whether <see cref="StoredAs"/> is shaped as a type id, which names an assembly after a comma, rather than as a name.</summary>
   ///<remarks>The file doesn't say which it is. A name with a comma in it is taken for a type id, unless a value is listed by it. The type map<br/>
   /// can't be asked instead: it throws for text that isn't shaped as a type id, so that corrupt stored data is noticed.</remarks>
   internal bool IsKnownByTypeId => StoredAs.Contains(',', StringComparison.Ordinal);

   ///<summary>The .NET name of the value's type when it was written: for whoever reads the file.</summary>
   internal string WrittenAs { get; }

   ///<summary>The serialized data versions the build that wrote it declared: those it was stored at. A file that records none was stored at<br/>
   /// version 0 of every assembly, as every sample was before assemblies declared versions.</summary>
   internal SerializedDataVersions SerializedDataVersions { get; }

   ///<summary>The JSON the store wrote.</summary>
   internal string Json { get; }

   ///<summary>The file this sample is stored in, or null for one not yet stored.</summary>
   internal FileInfo? File { get; }

   ///<summary>The sample's coverage key combines its kind, stored identity and JSON shape. One sample per key suffices.</summary>
   internal string CoverageKey => field ??= $"{Kind}\n{StoredAs}\n{StoredShape.FromJson(Json)}";

   ///<summary>A sample of a value a store wrote as <paramref name="json"/> at <paramref name="serializedDataVersions"/>, not yet stored in a file.</summary>
   internal static Sample Create(string kind, string storedAs, string writtenAs, SerializedDataVersions serializedDataVersions, string json) =>
      new(kind, storedAs, writtenAs, serializedDataVersions, json, file: null);

   ///<summary>The sample stored in <paramref name="file"/>.</summary>
   internal static Sample Load(FileInfo file)
   {
      using var content = JsonDocument.Parse(System.IO.File.ReadAllText(file.FullName));
      var root = content.RootElement;
      return new Sample(root.GetProperty(nameof(Kind)).GetString()!,
                        root.GetProperty(nameof(StoredAs)).GetString()!,
                        root.GetProperty(nameof(WrittenAs)).GetString()!,
                        ReadSerializedDataVersions(root),
                        root.GetProperty("Stored").GetRawText(),
                        file);

      static SerializedDataVersions ReadSerializedDataVersions(JsonElement root) =>
         root.TryGetProperty(nameof(SerializedDataVersions), out var versions)
            ? SerializedDataVersions.From(versions.EnumerateObject().Select(it => KeyValuePair.Create(it.Name, it.Value.GetInt32())))
            : SerializedDataVersions.Zero;
   }

   ///<summary>Stores this sample in a new file of its own in <paramref name="folder"/>, under a folder for its kind, named <paramref name="name"/><br/>
   /// and a hash of what it is stored as and its shape, so that samples added on two branches don't take one file.</summary>
   ///<remarks>A sample whose file was changed by hand, such as to hold what an earlier build wrote, retains its file's name, which then may be<br/>
   /// the name of a sample of another shape: that one takes the name with the next free number.</remarks>
   internal FileInfo StoreIn(DirectoryInfo folder, string name)
   {
      var file = FindAvailableFile(Directory.CreateDirectory(Path.Combine(folder.FullName, $"{Kind}s")), $"{name}.{ComputeCoverageHash()}");
      System.IO.File.WriteAllText(file.FullName, GetContent(), new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
      return file;

      static FileInfo FindAvailableFile(DirectoryInfo folder, string name) =>
         Enumerable.Range(1, int.MaxValue)
                   .Select(number => new FileInfo(Path.Combine(folder.FullName, number == 1 ? $"{name}.json" : $"{name}-{number}.json")))
                   .First(it => !it.Exists);
   }

   string ComputeCoverageHash() => Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(CoverageKey)))[..8];

   string GetContent() =>
      $$"""
        {
          "{{nameof(Kind)}}": {{Quote(Kind)}},
          "{{nameof(StoredAs)}}": {{Quote(StoredAs)}},
          "{{nameof(WrittenAs)}}": {{Quote(WrittenAs)}},{{FormatSerializedDataVersions()}}
          "Stored": {{Json.ReplaceLineEndings("\n").Replace("\n", "\n  ", StringComparison.Ordinal)}}
        }

        """.ReplaceLineEndings("\n");

   ///<summary>The line of the file that records <see cref="SerializedDataVersions"/>, or nothing at version 0 of every assembly.</summary>
   string FormatSerializedDataVersions() =>
      SerializedDataVersions.ByAssemblyName.Count == 0
         ? ""
         : $"\n  \"{nameof(SerializedDataVersions)}\": {{ {string.Join(", ", SerializedDataVersions.ByAssemblyName.Select(it => $"{Quote(it.Key)}: {it.Value}"))} }},";

   static string Quote(string text) => JsonSerializer.Serialize(text, Readable);

   public override string ToString() => File is {} file ? $"{file.Directory!.Name}/{file.Name}, written as a {WrittenAs}" : $"a {Kind} written as a {WrittenAs}";
}
