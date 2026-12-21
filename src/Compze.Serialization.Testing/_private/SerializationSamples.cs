using Compze.Contracts;
using System.Text.Json;
using System.Reflection;
using Compze.Internals.Serialization;
using Compze.Tessaging.TessageTypes;
using Compze.Teventive;
using Compze.Teventive.Taggregates;
using Compze.Teventive.Taggregates.Tevents;
using Compze.TypeIdentifiers;

using static Compze.Contracts.Contract;

namespace Compze.Serialization.Testing._private;

sealed class SerializationSamples : ISerializationSamples
{
   readonly DirectoryInfo _folder;
   readonly ITypeMap _typeMap;
   readonly IReadOnlyCollection<Assembly> _storedClassAssemblies;
   readonly StoredValues _storedValues;
   readonly BuildDataVersions _buildDataVersions;
   readonly List<ListedValue> _listed = [];
   readonly Dictionary<string, Type> _snapshotTypesByStoredName = [];

   ///<summary>The samples in <paramref name="folder"/> of the stored classes in the assemblies that <paramref name="declareTypes"/> declares,<br/>
   /// but for Compze's own, whose stored classes are Compze's to guard.</summary>
   internal static SerializationSamples FromTypeMappings(DirectoryInfo folder, Func<TypeMapBuilder, TypeMapBuilder> declareTypes)
   {
      var typeMap = CreateTypeMap(declareTypes);
      return new SerializationSamples(folder, typeMap, [..typeMap.Assemblies.Except(CreateCompzeTypeMap().Assemblies)]);
   }

   ///<summary>The samples in <paramref name="folder"/> of the stored classes in <paramref name="storedClassAssemblies"/>, which are known by<br/>
   /// names of their own, with no type ids but those of Compze's own types.</summary>
   internal static SerializationSamples FromAssemblies(DirectoryInfo folder, IReadOnlyCollection<Assembly> storedClassAssemblies) =>
      new(folder, CreateCompzeTypeMap(), storedClassAssemblies);

   ///<summary>A type map of what the stores' serializers require mapped, and of what <paramref name="declareTypes"/> declares.</summary>
   static ITypeMap CreateTypeMap(Func<TypeMapBuilder, TypeMapBuilder> declareTypes) => StoredValues.RequireStoreTypeMappings(declareTypes(new TypeMapBuilder())).Build();

   ///<summary>A type map of Compze's own types alone.</summary>
   static ITypeMap CreateCompzeTypeMap() => CreateTypeMap(types => types);

   SerializationSamples(DirectoryInfo folder, ITypeMap typeMap, IReadOnlyCollection<Assembly> storedClassAssemblies)
   {
      _folder = folder;
      _typeMap = typeMap;
      _storedClassAssemblies = storedClassAssemblies;
      _storedValues = new StoredValues(_typeMap);
      _buildDataVersions = new BuildDataVersions(_typeMap);
   }

   public ISerializationSamples Snapshot<TTaggregate, TSnapshot>(TSnapshot snapshot)
      where TTaggregate : ISnapshotable<TTaggregate, TSnapshot>
      where TSnapshot : notnull
   {
      Argument.Assert(_typeMap.TryGetId(typeof(TTaggregate), out var classesTypeId),
                      $"The snapshots of {typeof(TTaggregate).FullName} are listed to be known by its TypeId, and the type map has none for it. Map it in its assembly's type mapper, map.Map<{typeof(TTaggregate).Name}>(\"<a GUID of its own>\"), and declare that assembly to the samples: types => types.MapTypesFromAssemblyContaining<{typeof(TTaggregate).Name}>().");
      return AddSnapshot<TTaggregate, TSnapshot>(classesTypeId.CanonicalString, snapshot, fileName: GetFileName(typeof(TTaggregate)));
   }

   public ISerializationSamples Snapshot<TTaggregate, TSnapshot>(string storedAs, TSnapshot snapshot)
      where TTaggregate : ISnapshotable<TTaggregate, TSnapshot>
      where TSnapshot : notnull =>
      AddSnapshot<TTaggregate, TSnapshot>(storedAs, snapshot, fileName: storedAs);

   ///<summary>Lists <paramref name="snapshot"/> among the samples of its class, known by <paramref name="storedAs"/>, in a file named by<br/>
   /// <paramref name="fileName"/>.</summary>
   ISerializationSamples AddSnapshot<TTaggregate, TSnapshot>(string storedAs, TSnapshot snapshot, string fileName) where TSnapshot : notnull
   {
      Argument.Assert(!_snapshotTypesByStoredName.TryGetValue(storedAs, out var previousSnapshotType) || previousSnapshotType == typeof(TSnapshot),
                      $"Snapshots of two snapshot types are listed as stored as {storedAs}: {previousSnapshotType?.FullName} and {typeof(TSnapshot).FullName}.");
      _snapshotTypesByStoredName[storedAs] = typeof(TSnapshot);
      return AddSample(typeof(TTaggregate), Sample.Create(StoredValueKind.Snapshot, storedAs, GetReadableTypeName(typeof(TSnapshot)), _buildDataVersions.Versions, _storedValues.SerializeSnapshot(snapshot, typeof(TSnapshot))), fileName);
   }

   public ISerializationSamples Tevent<TTaggregate>(ITaggregateTeventWithIdentity tevent) where TTaggregate : ITaggregate
   {
      var wrapped = StoredValues.WrapTaggregateTevent(typeof(TTaggregate), tevent);
      return AddSample(tevent.GetType(), CreateSample(StoredValueKind.Tevent, wrapped.GetType(), _storedValues.SerializeTevent(wrapped)), GetFileName(tevent.GetType()));
   }

   public ISerializationSamples Tessage(IAtLeastOnceTessage tessage) =>
      AddSample(tessage.GetType(), CreateSample(StoredValueKind.Tessage, tessage.GetType(), _storedValues.SerializeTessage(tessage)), GetFileName(tessage.GetType()));

   public ISerializationSamples Document(object document) =>
      AddSample(document.GetType(), CreateSample(StoredValueKind.Document, document.GetType(), _storedValues.SerializeDocument(document)), GetFileName(document.GetType()));

   public void AssertEachReadsBack()
   {
      var stored = LoadSamples();
      var newlyStored = StoreSamplesForNewShapes(stored);

      var findings = new Findings(_folder);
      var readBack = stored.Concat(newlyStored).Where(it => CanReadSample(it, findings)).ToList();
      foreach(var unlisted in StoredClasses.GetStoredClasses(_storedClassAssemblies).Except(_listed.Select(it => it.Class)).OrderBy(it => it.FullName, StringComparer.Ordinal))
         findings.ReportUnlistedClass(unlisted);
      foreach(var (member, listed) in GetMembersWithoutSampleValues(readBack)) findings.ReportMissingSampleValue(member, listed);
      foreach(var sample in newlyStored) findings.ReportNewSample(sample);

      findings.AssertNoFindings();
   }

   ///<summary>Each member today's build writes of the values listed that no sample holds a value in, with a value listed that writes it: a<br/>
   /// value listed must fill it, for a sample to guard it. A member is of its type wherever the type sits, so a value in it anywhere guards it,<br/>
   /// and a member renamed since a sample was stored is the same member in it under the name it was stored as.</summary>
   IEnumerable<(StoredMember Member, Sample Listed)> GetMembersWithoutSampleValues(IEnumerable<Sample> readBack)
   {
      var listed = _listed.Select(it => it.Sample).ToList();
      var populatedMembers = readBack.Concat(listed).SelectMany(GetMembers).Where(it => it.HasValue).Select(it => it.FullName).ToHashSet(StringComparer.Ordinal);
      return listed.SelectMany(sample => GetMembers(sample).Select(member => (member, sample)))
                   .Where(it => !populatedMembers.Contains(it.member.FullName))
                   .DistinctBy(it => it.member.FullName)
                   .OrderBy(it => it.member.FullName, StringComparer.Ordinal);
   }

   IReadOnlyList<StoredMember> GetMembers(Sample sample) => _storedValues.GetStoredMembers(FindSampleType(sample)!, sample.Json, sample.SerializedDataVersions);

   ///<summary>Stores a sample of each listed value whose shape no sample of its type has, stored or listed before it, and returns them.</summary>
   IReadOnlyList<Sample> StoreSamplesForNewShapes(IEnumerable<Sample> stored)
   {
      var coveredShapes = stored.Select(it => it.CoverageKey).ToHashSet(StringComparer.Ordinal);
      return [.._listed.Where(it => coveredShapes.Add(it.Sample.CoverageKey))
                       .Select(it => Sample.Load(it.Sample.StoreIn(_folder, it.FileName)))];
   }

   ///<summary>Whether <paramref name="sample"/> reads back, as a migration would read what it holds, at the versions it was stored at, and<br/>
   /// today's build would write it again, noting in <paramref name="findings"/> what doesn't: a sample that reads may still lose a value.</summary>
   bool CanReadSample(Sample sample, Findings findings)
   {
      if(_buildDataVersions.GetVersionErrors(sample.SerializedDataVersions) is { Count: > 0 } versionErrors)
      {
         foreach(var versionError in versionErrors) findings.ReportUnsupportedVersion(sample, versionError);
         return false;
      }

      if(FindSampleType(sample) is not {} type)
      {
         findings.ReportUnknownType(sample);
         return false;
      }

      try
      {
         foreach(var loss in _storedValues.GetRoundTripLosses(sample.Kind, type, sample.Json, sample.SerializedDataVersions)) findings.ReportLoss(sample, loss);
         return true;
      }
      catch(JsonException invalidJson)
      {
         findings.ReportReadFailure(sample, invalidJson);
         return false;
      }
      catch(InvalidOperationException unmappedTypeId)
      {
         findings.ReportReadFailure(sample, unmappedTypeId);
         return false;
      }
   }

   ///<summary>The type <paramref name="sample"/> is read as today: the snapshot type of the listed snapshots known as its class is, or<br/>
   /// the type its type id resolves to. Null where today's build knows no such type.</summary>
   Type? FindSampleType(Sample sample) =>
      sample.Kind == StoredValueKind.Snapshot
         ? _snapshotTypesByStoredName.GetValueOrDefault(sample.StoredAs)
         : _typeMap.TryGetId(sample.StoredAs, out var typeId) ? typeId.Type : null;

   IReadOnlyList<Sample> LoadSamples() =>
      _folder.Exists
         ? [.._folder.EnumerateFiles("*.json", SearchOption.AllDirectories).OrderBy(it => it.FullName, StringComparer.Ordinal).Select(Sample.Load)]
         : [];

   ISerializationSamples AddSample(Type @class, Sample sample, string fileName)
   {
      _listed.Add(new ListedValue(@class, sample, fileName));
      return this;
   }

   Sample CreateSample(StoredValueKind kind, Type type, string json) =>
      Sample.Create(kind, _typeMap.GetId(type).CanonicalString, GetReadableTypeName(type), _buildDataVersions.Versions, json);

   ///<summary>A name for a sample file of <paramref name="type"/>: its name, with those of the types it is nested in, without generic arities.</summary>
   static string GetFileName(Type type) => type.DeclaringType is {} outer ? $"{GetFileName(outer)}.{RemoveGenericArity(type.Name)}" : RemoveGenericArity(type.Name);

   static string GetReadableTypeName(Type type) =>
      type.IsConstructedGenericType
         ? $"{GetReadableTypeName(type.GetGenericTypeDefinition())}<{string.Join(", ", type.GetGenericArguments().Select(GetReadableTypeName))}>"
         : RemoveGenericArity(type.FullName!.Replace('+', '.'));

   static string RemoveGenericArity(string name) => name.Split('`')[0];

   ///<summary>A value the specification listed: of a stored class, as a sample not yet stored, and the name a file of it gets.</summary>
   sealed class ListedValue(Type @class, Sample sample, string fileName)
   {
      internal Type Class { get; } = @class;
      internal Sample Sample { get; } = sample;
      internal string FileName { get; } = fileName;
   }
}
