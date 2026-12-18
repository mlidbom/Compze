using System.Security.Cryptography;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using Compze.Serialization.SystemTextJson._internal;

namespace Compze.Serialization.SystemTextJson.Testing._private;

///<summary>A serialization sample: the JSON a store kept of a value, with the <see cref="StoredValueKind"/> of the value and what the<br/>
/// store knows it as: a snapshot by the name its taggregate's class is stored under, and any other value by its type id.</summary>
///<remarks>Kept in a file of its own, which holds the JSON as the store wrote it, and, for whoever reads the file, the .NET name its type<br/>
/// had when it was written.</remarks>
sealed class Sample
{
   static readonly JsonSerializerOptions Readable = new() { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

   Sample(StoredValueKind kind, string storedAs, string writtenAs, string json, FileInfo? file)
   {
      Kind = kind;
      StoredAs = storedAs;
      WrittenAs = writtenAs;
      Json = json;
      File = file;
   }

   internal StoredValueKind Kind { get; }

   ///<summary>What the store knows the value as: a snapshot's class's stored name, or the type id of any other value.</summary>
   internal string StoredAs { get; }

   ///<summary>The .NET name of the value's type when it was written: for whoever reads the file.</summary>
   internal string WrittenAs { get; }

   ///<summary>The JSON the store wrote.</summary>
   internal string Json { get; }

   ///<summary>The file this sample is kept in, or null for one not yet kept.</summary>
   internal FileInfo? File { get; }

   ///<summary>What this sample guards: the shape of values of what it is stored as, of its kind. Two samples that guard the same are one too many.</summary>
   internal string WhatItGuards => _whatItGuards ??= $"{Kind}\n{StoredAs}\n{StoredShape.Of(Json)}";
   string? _whatItGuards;

   ///<summary>A sample of a value a store wrote as <paramref name="json"/>, not yet kept in a file.</summary>
   internal static Sample Of(StoredValueKind kind, string storedAs, string writtenAs, string json) => new(kind, storedAs, writtenAs, json, file: null);

   ///<summary>The sample kept in <paramref name="file"/>.</summary>
   internal static Sample KeptIn(FileInfo file)
   {
      using var content = JsonDocument.Parse(System.IO.File.ReadAllText(file.FullName));
      var root = content.RootElement;
      return new Sample(Enum.Parse<StoredValueKind>(root.GetProperty(nameof(Kind)).GetString()!),
                        root.GetProperty(nameof(StoredAs)).GetString()!,
                        root.GetProperty(nameof(WrittenAs)).GetString()!,
                        root.GetProperty("Stored").GetRawText(),
                        file);
   }

   ///<summary>Keeps this sample in a new file of its own in <paramref name="folder"/>, under a folder for its kind, named <paramref name="name"/><br/>
   /// and a hash of what it is stored as and its shape, so that samples added on two branches don't take one file.</summary>
   ///<remarks>A sample whose file was changed by hand, such as to hold what an earlier build wrote, keeps its file's name, which then may be<br/>
   /// the name of a sample of another shape: that one takes the name with the next free number.</remarks>
   internal FileInfo KeepIn(DirectoryInfo folder, string name)
   {
      var file = AFreeFile(System.IO.Directory.CreateDirectory(Path.Combine(folder.FullName, $"{Kind}s")), $"{name}.{HashOfWhatItIsStoredAsAndItsShape()}");
      System.IO.File.WriteAllText(file.FullName, Content(), new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
      return file;

      static FileInfo AFreeFile(DirectoryInfo folder, string name) =>
         Enumerable.Range(1, int.MaxValue)
                   .Select(number => new FileInfo(Path.Combine(folder.FullName, number == 1 ? $"{name}.json" : $"{name}-{number}.json")))
                   .First(it => !it.Exists);
   }

   string HashOfWhatItIsStoredAsAndItsShape() => Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(WhatItGuards)))[..8];

   string Content() =>
      $$"""
        {
          "{{nameof(Kind)}}": {{Quoted(Kind.ToString())}},
          "{{nameof(StoredAs)}}": {{Quoted(StoredAs)}},
          "{{nameof(WrittenAs)}}": {{Quoted(WrittenAs)}},
          "Stored": {{Json.ReplaceLineEndings("\n").Replace("\n", "\n  ", StringComparison.Ordinal)}}
        }

        """.ReplaceLineEndings("\n");

   static string Quoted(string text) => JsonSerializer.Serialize(text, Readable);

   public override string ToString() => File is {} file ? $"{file.Directory!.Name}/{file.Name}, written as a {WrittenAs}" : $"a {Kind} written as a {WrittenAs}";
}
