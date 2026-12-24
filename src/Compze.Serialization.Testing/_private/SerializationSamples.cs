using System.Reflection;
using System.Text.Json;
using Compze.Internals.Serialization;
using Compze.TypeIdentifiers;
using Compze.Internals.Contracts;
using static Compze.Internals.Contracts.Contract;

namespace Compze.Serialization.Testing._private;

sealed class SerializationSamples : ISerializationSamples
{
   readonly DirectoryInfo _folder;
   readonly ITypeMap _typeMap;
   readonly IReadOnlyCollection<Assembly> _storedClassAssemblies;
   readonly SampledStores _stores;
   readonly IReadOnlyDictionary<string, StoredValues> _storedValuesByKind;
   readonly BuildDataVersions _buildDataVersions;
   readonly List<ListedValue> _listed = [];
   readonly Dictionary<(string Kind, string StoredName), Type> _storedTypesByName = [];

   ///<summary>The samples in <paramref name="folder"/> of the stored classes in the assemblies that <paramref name="declareTypes"/> declares,<br/>
   /// but for those that <paramref name="stores"/> require, whose stored classes are theirs to guard.</summary>
   internal static SerializationSamples FromTypeMappings(DirectoryInfo folder, Func<TypeMapBuilder, TypeMapBuilder> declareTypes, SampledStores stores)
   {
      var typeMap = CreateTypeMap(declareTypes, stores);
      return new SerializationSamples(folder, typeMap, [..typeMap.Assemblies.Except(CreateStoresTypeMap(stores).Assemblies)], stores);
   }

   ///<summary>The samples in <paramref name="folder"/> of the stored classes in <paramref name="storedClassAssemblies"/>, which are known by<br/>
   /// names of their own, with no type ids but those of the types that <paramref name="stores"/> require mapped.</summary>
   internal static SerializationSamples FromAssemblies(DirectoryInfo folder, IReadOnlyCollection<Assembly> storedClassAssemblies, SampledStores stores) =>
      new(folder, CreateStoresTypeMap(stores), storedClassAssemblies, stores);

   ///<summary>A type map of what <paramref name="declareTypes"/> declares, and of what the serializers of <paramref name="stores"/> require mapped.</summary>
   static ITypeMap CreateTypeMap(Func<TypeMapBuilder, TypeMapBuilder> declareTypes, SampledStores stores) =>
      stores.All.Aggregate(declareTypes(new TypeMapBuilder()), (types, store) => store.DeclareRequiredTypes(types)).Build();

   ///<summary>A type map of what the serializers of <paramref name="stores"/> require mapped, alone.</summary>
   static ITypeMap CreateStoresTypeMap(SampledStores stores) => CreateTypeMap(types => types, stores);

   SerializationSamples(DirectoryInfo folder, ITypeMap typeMap, IReadOnlyCollection<Assembly> storedClassAssemblies, SampledStores stores)
   {
      _folder = folder;
      _typeMap = typeMap;
      _storedClassAssemblies = storedClassAssemblies;
      _stores = stores;
      _storedValuesByKind = stores.All.ToDictionary(it => it.SampleKind, it => new StoredValues(it, typeMap), StringComparer.Ordinal);
      _buildDataVersions = new BuildDataVersions(_typeMap);
   }

   public ISerializationSamples Add(ISampledStore store, SampleValue value)
   {
      Argument.NotNull(store);
      Argument.NotNull(value);
      Argument.Assert(_storedValuesByKind.TryGetValue(store.SampleKind, out var storedValues),
                      $"A {store.SampleKind} is listed, and no store of {store.SampleKind}s is declared. Declare the store where the samples are created, in the declareStores of FromFolder.");

      var storedAs = value.StoredName ?? GetTypeId(value.IdentifyingType!);
      if(value.StoredName is not null) DeclareStoredType(store.SampleKind, value.StoredName, value.StoredType);
      _listed.Add(new ListedValue(value, Sample.Create(store.SampleKind, storedAs, value.StoredType.GetReadableName(), _buildDataVersions.Versions, storedValues.Serialize(value.Value, value.StoredType))));
      return this;
   }

   ///<summary>Declares that the samples of a <paramref name="kind"/> known by <paramref name="storedName"/> are read as a <paramref name="storedType"/>.</summary>
   void DeclareStoredType(string kind, string storedName, Type storedType)
   {
      Argument.Assert(!_storedTypesByName.TryGetValue((kind, storedName), out var previousStoredType) || previousStoredType == storedType,
                      $"{kind}s of two types are listed as stored as {storedName}: {previousStoredType?.FullName} and {storedType.FullName}.");
      _storedTypesByName[(kind, storedName)] = storedType;
   }

   string GetTypeId(Type identifyingType)
   {
      //A closed generic type has no mapping of its own: where what it is made of has none, ITypeMap.GetId names what is missing.
      Argument.Assert(identifyingType.IsConstructedGenericType || _typeMap.TryGetId(identifyingType, out _),
                      $"A value is listed to be known by the TypeId of {identifyingType.FullName}, and the type map has none for it. Map it in its assembly's type mapper, map.Map<{identifyingType.Name}>(\"<a GUID of its own>\"), and declare that assembly to the samples: types => types.MapTypesFromAssemblyContaining<{identifyingType.Name}>().");
      return _typeMap.GetId(identifyingType).CanonicalString;
   }

   public void AssertEachReadsBack()
   {
      var stored = LoadSamples();
      var newlyStored = StoreSamplesForNewShapes(stored);

      var findings = new Findings(_folder, _stores);
      var readBack = stored.Concat(newlyStored).Where(it => CanReadSample(it, findings)).ToList();
      foreach(var store in _stores.All)
         foreach(var unlisted in GetUnlistedClasses(store))
            findings.ReportUnlistedClass(unlisted, store);
      foreach(var (member, listed) in GetMembersWithoutSampleValues(readBack)) findings.ReportMissingSampleValue(member, listed);
      foreach(var sample in newlyStored) findings.ReportNewSample(sample);

      findings.AssertNoFindings();
   }

   ///<summary>The classes <paramref name="store"/> persists of which no value is listed for it.</summary>
   IEnumerable<Type> GetUnlistedClasses(ISampledStore store) =>
      StoredClasses.GetStoredClasses(_storedClassAssemblies, store)
                   .Except(_listed.Where(it => it.Sample.Kind == store.SampleKind).Select(it => it.StoredClass))
                   .OrderBy(it => it.FullName, StringComparer.Ordinal);

   ///<summary>Each member today's build writes of the values listed that no sample holds a value in, with a value listed that writes it: a<br/>
   /// value listed must fill it, for a sample to guard it. A member is of its type wherever the type sits, so a value in it anywhere guards it,<br/>
   /// and a member renamed since a sample was stored is the same member in it under the name it was stored as.</summary>
   IEnumerable<(StoredMember Member, ListedValue Listed)> GetMembersWithoutSampleValues(IEnumerable<Sample> readBack)
   {
      var populatedMembers = readBack.Concat(_listed.Select(it => it.Sample)).SelectMany(GetMembers).Where(it => it.HasValue).Select(it => it.FullName).ToHashSet(StringComparer.Ordinal);
      return _listed.SelectMany(listed => GetMembers(listed.Sample).Select(member => (member, listed)))
                    .Where(it => !populatedMembers.Contains(it.member.FullName))
                    .DistinctBy(it => it.member.FullName)
                    .OrderBy(it => it.member.FullName, StringComparer.Ordinal);
   }

   ///<summary>The members <paramref name="sample"/> holds: one that reads back, or one of a value listed.</summary>
   IReadOnlyList<StoredMember> GetMembers(Sample sample) => _storedValuesByKind[sample.Kind].GetStoredMembers(FindSampleType(sample)!, sample.Json, sample.SerializedDataVersions);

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
      if(!_storedValuesByKind.TryGetValue(sample.Kind, out var storedValues))
      {
         findings.ReportUndeclaredStore(sample);
         return false;
      }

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
         foreach(var loss in storedValues.GetRoundTripLosses(type, sample.Json, sample.SerializedDataVersions)) findings.ReportLoss(sample, loss);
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

   ///<summary>The type <paramref name="sample"/> is read as today: that of the listed values known by its name, or the one its store reads what is<br/>
   /// known by its type id as. Null where today's build knows no such type.</summary>
   Type? FindSampleType(Sample sample)
   {
      if(_storedTypesByName.TryGetValue((sample.Kind, sample.StoredAs), out var listedType)) return listedType;
      return sample.IsKnownByTypeId && _typeMap.TryGetId(sample.StoredAs, out var typeId) ? _stores.Find(sample.Kind)?.FindStoredType(typeId.Type) : null;
   }

   IReadOnlyList<Sample> LoadSamples() =>
      _folder.Exists
         ? [.._folder.EnumerateFiles("*.json", SearchOption.AllDirectories).OrderBy(it => it.FullName, StringComparer.Ordinal).Select(Sample.Load)]
         : [];
}
