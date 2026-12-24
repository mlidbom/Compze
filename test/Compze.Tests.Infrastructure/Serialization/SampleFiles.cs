using System.Text.Json;
using System.Text.Json.Nodes;
using Compze.Tests.Infrastructure.FileSystem;

namespace Compze.Tests.Infrastructure.Serialization;

///<summary>The files that one specification's serialization samples are stored in, in a folder of their own: reads them, and changes them to<br/>
/// be as an earlier build would have written them. Disposing it deletes them.</summary>
public sealed class SampleFiles : IDisposable
{
   readonly TemporaryDirectory _directory = new();

   ///<summary>The full path of the folder the samples are stored in.</summary>
   public string Folder => _directory.Directory.FullName;

   ///<summary>Each sample's file, by its path in the folder, without the hash of its shape: <c>Snapshots/cat</c>.</summary>
   public IReadOnlyList<string> GetSampleNames() => [..EnumerateFiles().Select(GetSampleName).Order(StringComparer.Ordinal)];

   ///<summary>The content of the one sample that <see cref="GetSampleNames"/> names <paramref name="sample"/>.</summary>
   public JsonObject Read(string sample) => JsonNode.Parse(File.ReadAllText(GetFile(sample).FullName))!.AsObject();

   ///<summary>Changes the one sample that <see cref="GetSampleNames"/> names <paramref name="sample"/>.</summary>
   public void Update(string sample, Action<JsonObject> change)
   {
      var content = Read(sample);
      change(content);
      File.WriteAllText(GetFile(sample).FullName, content.ToJsonString(new JsonSerializerOptions { WriteIndented = true }));
   }

   ///<summary>Renames the <paramref name="member"/> that <paramref name="holder"/>, a part of a sample, holds.</summary>
   public static void RenameMember(JsonObject holder, string member, string renamed)
   {
      var value = holder[member]!.DeepClone();
      holder.Remove(member);
      holder[renamed] = value;
   }

   FileInfo GetFile(string sample) => EnumerateFiles().Single(it => GetSampleName(it) == sample);

   IEnumerable<FileInfo> EnumerateFiles() => _directory.Directory.EnumerateFiles("*.json", SearchOption.AllDirectories);

   ///<summary>The folder and the name of <paramref name="file"/>, whose name is <c>{sample}.{hash}.json</c>.</summary>
   static string GetSampleName(FileInfo file) => $"{file.Directory!.Name}/{Path.GetFileNameWithoutExtension(Path.GetFileNameWithoutExtension(file.Name))}";

   public void Dispose() => _directory.Dispose();
}
