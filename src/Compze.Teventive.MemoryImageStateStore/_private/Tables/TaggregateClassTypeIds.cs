using Compze.Internals.Contracts;
using Compze.Teventive.Taggregates._internal;
using Compze.TypeIdentifiers;
using static Compze.Internals.Contracts.Contract;
using Schema = Compze.Teventive.MemoryImageStateStore._internal.SqlLayer.IMemoryImageStateStoreSqlLayer.TableSchemaStrings;

namespace Compze.Teventive.MemoryImageStateStore._private.Tables;

///<summary>The <see cref="TypeId"/> of each taggregate class a memory image state store persists in tables, by which its rows hold their class:<br/>
/// as the type map persists it, its <see cref="TypeId.CanonicalString"/>, so that the class can be renamed or moved and its rows still be read.</summary>
sealed class TaggregateClassTypeIds
{
   readonly IReadOnlyDictionary<Type, string> _typeIdByClass;
   readonly IReadOnlyDictionary<string, SnapshotableTaggregateClass> _classByTypeId;

   ///<summary>The <see cref="TypeId"/>s <paramref name="typeMap"/> gives <paramref name="classes"/>, which the store persists: each class needs one.</summary>
   internal TaggregateClassTypeIds(ITypeMap typeMap, IEnumerable<SnapshotableTaggregateClass> classes)
   {
      _classByTypeId = classes.ToDictionary(it => GetMappedTypeId(it.Class));
      _typeIdByClass = _classByTypeId.ToDictionary(it => it.Value.Class, it => it.Key);

      string GetMappedTypeId(Type taggregateClass)
      {
         State.Assert(typeMap.TryGetId(taggregateClass, out var typeId),
                      $"The memory image state store persists {taggregateClass.FullName} in {TaggregateTableStorage.StorageLocation}, whose rows hold each taggregate's class by its TypeId, and the type map has none for it. Map it, as your other types are mapped: map.Map<{taggregateClass.Name}>(\"<a GUID of its own>\").");
         State.Assert(typeId.CanonicalString.Length <= Schema.TypeIdLength,
                      $"The TypeId of {taggregateClass.FullName}, \"{typeId.CanonicalString}\", is longer than the {Schema.TypeIdLength} characters the memory image state store's rows hold. Map it to a GUID of its own.");
         return typeId.CanonicalString;
      }
   }

   ///<summary>Every class's <see cref="TypeId"/>, as the rows hold it.</summary>
   internal IReadOnlyList<string> All => [.._classByTypeId.Keys];

   ///<summary>The <see cref="TypeId"/> of <paramref name="taggregateClass"/>, as its rows hold it.</summary>
   internal string GetTypeId(Type taggregateClass) => _typeIdByClass[taggregateClass];

   ///<summary>The class whose rows hold <paramref name="typeId"/>.</summary>
   internal SnapshotableTaggregateClass GetClass(string typeId)
   {
      State.Assert(_classByTypeId.TryGetValue(typeId, out var taggregateClass),
                   $"No taggregate class the memory image state store persists has the TypeId \"{typeId}\": it persists {string.Join(", ", _classByTypeId.Select(it => $"{it.Value.Class.FullName} (\"{it.Key}\")"))}.");
      return taggregateClass;
   }
}
