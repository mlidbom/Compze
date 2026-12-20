using System.Text;
using Compze.Internals.Serialization;

namespace Compze.Serialization.Testing._private;

///<summary>What checking the samples of a folder found: samples that don't read back as they were stored, samples stored at versions the<br/>
/// build doesn't read, stored classes with no value listed, members no sample holds a value in, and the samples newly stored.<br/>
/// Any of them fails the check, with a message listing them all.</summary>
sealed class Findings
{
   readonly DirectoryInfo _folder;
   readonly List<string> _notRead = [];
   readonly List<string> _atVersionsNotRead = [];
   readonly List<string> _lost = [];
   readonly List<string> _notListed = [];
   readonly List<string> _holdingNoValue = [];
   readonly List<string> _newlyStored = [];

   internal Findings(DirectoryInfo folder) => _folder = folder;

   internal void TypeNotKnown(Sample sample) =>
      _notRead.Add(sample.Kind == StoredValueKind.Snapshot
                      ? $"{sample}: no snapshot is listed stored as {sample.StoredAs}. List one, or delete the samples if the class is no longer stored."
                      : $"{sample}: its type id {sample.StoredAs} maps to no type. A type's id stays the same when it is renamed; a type retired is read as another with ReadRetiredTypeAs.");

   internal void DoesNotRead(Sample sample, Exception exception) => _notRead.Add($"{sample}: {exception.GetType().Name}: {exception.Message}");

   internal void StoredAtAVersionTheBuildDoesNotRead(Sample sample, string why) => _atVersionsNotRead.Add($"{sample}: {why}");

   internal void Lost(Sample sample, string loss) => _lost.Add($"{sample}: {loss}");

   internal void NoValueListedOf(Type @class) => _notListed.Add(@class.FullName!);

   internal void NoSampleHoldsAValueIn(StoredMember member, Sample listed) =>
      _holdingNoValue.Add($"{member.OfItsType}: at {member.Path} of the {listed.Kind} {(listed.Kind == StoredValueKind.Snapshot ? $"stored as {listed.StoredAs}" : $"written as a {listed.WrittenAs}")}");

   internal void NewlyStored(Sample sample) => _newlyStored.Add(sample.ToString());

   ///<summary>Fails, listing everything found, if anything was.</summary>
   internal void AssertThereAreNone()
   {
      if(_notRead.Count + _atVersionsNotRead.Count + _lost.Count + _notListed.Count + _holdingNoValue.Count + _newlyStored.Count == 0) return;

      var message = new StringBuilder($"The serialization samples in {_folder.FullName}:");
      Section(message, "Don't read back:", _notRead);
      Section(message, "Stored at serialized data versions this build doesn't read:", _atVersionsNotRead);
      Section(message, "Lost when read back and written again:", _lost);
      Section(message, "Stored classes, with no value listed, so that nothing guards what is stored of them:", _notListed);
      Section(message, "Members no sample holds a value in, so that nothing guards them. Give each a value in a value you list:", _holdingNoValue);
      Section(message, "Stored new, as no sample had the shape of a value listed. Commit them with the change that made them:", _newlyStored);
      //todo: recommends [JsonPropertyName] and [RemovedMembers], which work at every version, since nothing yet migrates what was stored
      //   before a [RenamedFrom] or a [RemovedMember], as does the README's "When a sample fails". Step 6 of the serialized data
      //   migrations, released with the stores' migrators, has both recommend [RenamedFrom("…", version: n)] and
      //   [RemovedMember("…", version: n)] instead, with "raise the assembly's SerializedDataVersion and run the migration".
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
