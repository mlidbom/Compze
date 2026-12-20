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
   readonly List<string> _unsupportedVersions = [];
   readonly List<string> _lost = [];
   readonly List<string> _notListed = [];
   readonly List<string> _missingSampleValues = [];
   readonly List<string> _newlyStored = [];
   readonly HashSet<StoredValueKind> _failedSampleKinds = [];

   internal Findings(DirectoryInfo folder) => _folder = folder;

   internal void ReportUnknownType(Sample sample)
   {
      _failedSampleKinds.Add(sample.Kind);
      _notRead.Add(sample.Kind == StoredValueKind.Snapshot
                      ? $"{sample}: no snapshot is listed stored as {sample.StoredAs}. List one, or delete the samples if the class is no longer stored."
                      : $"{sample}: its type id {sample.StoredAs} maps to no type. A type's id stays the same when it is renamed; a type retired is read as another with ReadRetiredTypeAs.");
   }

   internal void ReportReadFailure(Sample sample, Exception exception)
   {
      _failedSampleKinds.Add(sample.Kind);
      _notRead.Add($"{sample}: {exception.GetType().Name}: {exception.Message}");
   }

   internal void ReportUnsupportedVersion(Sample sample, string reason) => _unsupportedVersions.Add($"{sample}: {reason}");

   internal void ReportLoss(Sample sample, string loss)
   {
      _failedSampleKinds.Add(sample.Kind);
      _lost.Add($"{sample}: {loss}");
   }

   internal void ReportUnlistedClass(Type @class) => _notListed.Add(@class.FullName!);

   internal void ReportMissingSampleValue(StoredMember member, Sample listed) =>
      _missingSampleValues.Add($"{member.OfItsType}: at {member.Path} of the {listed.Kind} {(listed.Kind == StoredValueKind.Snapshot ? $"stored as {listed.StoredAs}" : $"written as a {listed.WrittenAs}")}");

   internal void ReportNewSample(Sample sample) => _newlyStored.Add(sample.ToString());

   ///<summary>Fails, listing everything found, if anything was.</summary>
   internal void AssertNoFindings()
   {
      if(_notRead.Count + _unsupportedVersions.Count + _lost.Count + _notListed.Count + _missingSampleValues.Count + _newlyStored.Count == 0) return;

      var message = new StringBuilder($"The serialization samples in {_folder.FullName}:");
      AppendSection(message, "Don't read back:", _notRead);
      AppendSection(message, "Stored at serialized data versions this build doesn't read:", _unsupportedVersions);
      AppendSection(message, "Lost when read back and written again:", _lost);
      AppendSection(message, "Stored classes, with no value listed, so that nothing guards what is stored of them:", _notListed);
      AppendSection(message, "Members no sample holds a value in, so that nothing guards them. Give each a value in a value you list:", _missingSampleValues);
      AppendSection(message, "Stored new, as no sample had the shape of a value listed. Commit them with the change that made them:", _newlyStored);
      if(_failedSampleKinds.Count > 0) message.Append("\n\n").Append(GetMemberChangeGuidance());

      throw new SerializationSamplesException(message.ToString());
   }

   ///<summary>How to declare a member renamed or removed on purpose, so that what was stored before reads: for what a domain database stores,<br/>
   /// and, when a snapshot doesn't read back, which a memory image state store may store in JSON files, for what is stored there too.</summary>
   string GetMemberChangeGuidance()
   {
      const string databaseGuidance =
         "In what a domain database stores, a member renamed is declared on its property with [RenamedFrom(\"…\", version: n)], and one removed on "
       + "purpose on its type with [RemovedMember(\"…\", version: n)], where n is the version its assembly's serialized data is raised to for the "
       + "change: raise the assembly's [assembly: SerializedDataVersion(n)], and run the migration of the application's domain database as the build "
       + "is deployed.";
      const string jsonFileGuidance =
         " Only a migration of a domain database reads those declarations. A snapshot that a memory image state store persists in JSON files, which "
       + "no migration rewrites, retains a renamed member's stored name with [JsonPropertyName(\"…\")] on its property, and names a member removed on "
       + "purpose on its type with [RemovedMembers(\"…\")]: both hold at every version.";
      const string sampleDeletionGuidance =
         " Delete a sample only when nothing stored as it holds needs to be read any longer: for what a domain database stores, the check says when.";

      return databaseGuidance + (_failedSampleKinds.Contains(StoredValueKind.Snapshot) ? jsonFileGuidance : "") + sampleDeletionGuidance;
   }

   static void AppendSection(StringBuilder message, string heading, List<string> lines)
   {
      if(lines.Count == 0) return;
      message.Append("\n\n").Append(heading);
      foreach(var line in lines) message.Append("\n- ").Append(line);
   }
}
