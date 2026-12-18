using System.Text;
using Compze.Serialization.SystemTextJson._internal;

namespace Compze.Serialization.SystemTextJson.Testing._private;

///<summary>What checking the samples of a folder found: samples that don't read back as they were stored, classes the stores keep with no<br/>
/// value listed, members no sample holds a value in, and the samples kept new. Any of them fails the check, with a message listing them all.</summary>
sealed class Findings
{
   readonly DirectoryInfo _folder;
   readonly List<string> _notRead = [];
   readonly List<string> _lost = [];
   readonly List<string> _notListed = [];
   readonly List<string> _holdingNoValue = [];
   readonly List<string> _kept = [];

   internal Findings(DirectoryInfo folder) => _folder = folder;

   internal void TypeNotKnown(Sample sample) =>
      _notRead.Add(sample.Kind == StoredValueKind.Snapshot
                      ? $"{sample}: no snapshot is listed stored as {sample.StoredAs}. List one, or delete the samples if no store keeps the class any longer."
                      : $"{sample}: its type id {sample.StoredAs} maps to no type. A type's id is kept when it is renamed; a type retired is read as another with ReadRetiredTypeAs.");

   internal void DoesNotRead(Sample sample, Exception exception) => _notRead.Add($"{sample}: {exception.GetType().Name}: {exception.Message}");

   internal void Lost(Sample sample, string loss) => _lost.Add($"{sample}: {loss}");

   internal void NoValueListedOf(Type @class) => _notListed.Add(@class.FullName!);

   internal void NoSampleHoldsAValueIn(StoredMember member, Sample listed) =>
      _holdingNoValue.Add($"{member.OfItsType}: at {member.Path} of the {listed.Kind} {(listed.Kind == StoredValueKind.Snapshot ? $"stored as {listed.StoredAs}" : $"written as a {listed.WrittenAs}")}");

   internal void Kept(Sample sample) => _kept.Add(sample.ToString());

   ///<summary>Fails, listing everything found, if anything was.</summary>
   internal void AssertThereAreNone()
   {
      if(_notRead.Count + _lost.Count + _notListed.Count + _holdingNoValue.Count + _kept.Count == 0) return;

      var message = new StringBuilder($"The serialization samples in {_folder.FullName}:");
      Section(message, "Don't read back:", _notRead);
      Section(message, "Lost when read back and written again:", _lost);
      Section(message, "Classes the stores keep, with no value listed, so that nothing guards what they store:", _notListed);
      Section(message, "Members no sample holds a value in, so that nothing guards them. Give each a value in a value you list:", _holdingNoValue);
      Section(message, "Kept new, as no sample had the shape of a value listed. Commit them with the change that made them:", _kept);
      if(_notRead.Count + _lost.Count > 0)
         message.Append("\n\nA member renamed keeps its stored name with [JsonPropertyName(\"…\")] on its property. One removed on purpose is named, on its type, "
                      + "with [RemovedMembers(\"…\")]. Delete a sample only when nothing stored as it holds needs to be read any longer.");

      throw new SerializationSamplesException(message.ToString());
   }

   static void Section(StringBuilder message, string heading, List<string> lines)
   {
      if(lines.Count == 0) return;
      message.Append("\n\n").Append(heading);
      foreach(var line in lines) message.Append("\n- ").Append(line);
   }
}
