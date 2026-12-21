using Compze.Abstractions;
using Compze.DocumentDb._internal;
using Compze.Internals.Serialization;
using Compze.SerializedData;
using Compze.Tessaging.TessageBus._internal;
using Compze.Tessaging.TessageTypes;
using Compze.Teventive._internal;
using Compze.Teventive.MemoryImageStateStore._internal;
using Compze.Teventive.Taggregates.Tevents;
using Compze.Teventive.TeventStore._internal;
using Compze.TypeIdentifiers;

namespace Compze.Serialization.Testing._private;

///<summary>Values of a type map's types as Compze's stores store them: written as the store of each <see cref="StoredValueKind"/> writes<br/>
/// them, and read back as it reads them. For checking that what an earlier build stored still reads, with nothing lost.</summary>
///<remarks>A value is read as it was serialized at the serialized data versions it was stored at, as a migration reads it, and written<br/>
/// again by the store's own serializer, at the versions the build declares.</remarks>
sealed class StoredValues
{
   readonly ITypeMap _typeMap;
   readonly StoreSerializers _currentSerializers;
   readonly Dictionary<SerializedDataVersions, VersionedReader> _readersByVersion = [];

   ///<summary>The values of the types <paramref name="typeMap"/> maps, which must map what the stores' serializers require mapped.</summary>
   internal StoredValues(ITypeMap typeMap)
   {
      _typeMap = typeMap;
      _currentSerializers = StoreSerializers.Create(typeMap);
   }

   ///<summary>The assemblies whose types the stores' serializers require mapped, as their registrars require them.</summary>
   internal static TypeMapBuilder RequireStoreTypeMappings(TypeMapBuilder types)
   {
      //refactor: The store serializers and sample checks declare the same assembly mapping requirements separately.
      //   Use one shared declaration to prevent them from diverging.
      return types.MapTypesFromAssemblyContaining<EntityId>()
                  .MapTypesFromAssemblyContaining<IExactlyOnceTevent>()
                  .MapTypesFromAssemblyContaining<TessagingSerializer>()
                  .MapTypesFromAssemblyContaining<ITaggregateTevent>();
   }

   ///<summary>What a memory image state store stores of <paramref name="snapshot"/>, a snapshot of a taggregate class whose snapshot type is<br/>
   /// <paramref name="snapshotType"/>.</summary>
   internal string SerializeSnapshot(object snapshot, Type snapshotType) => _currentSerializers.Write(StoredValueKind.Snapshot, snapshotType, snapshot);

   ///<summary><paramref name="tevent"/>, wrapped as a <paramref name="taggregateClass"/> wraps it when it publishes it: what the tevent store stores.</summary>
   internal static ITaggregateTevent<ITaggregateTeventWithIdentity> WrapTaggregateTevent(Type taggregateClass, ITaggregateTeventWithIdentity tevent) =>
      TaggregateTeventWrapper.Wrap(taggregateClass, tevent);

   ///<summary>What the tevent store stores of <paramref name="wrappedTevent"/>.</summary>
   internal string SerializeTevent(ITaggregateTevent<ITaggregateTeventWithIdentity> wrappedTevent) => _currentSerializers.Write(StoredValueKind.Tevent, wrappedTevent.GetType(), wrappedTevent);

   ///<summary>What an endpoint's inbox and outbox store of <paramref name="tessage"/>.</summary>
   internal string SerializeTessage(IAtLeastOnceTessage tessage) => _currentSerializers.Write(StoredValueKind.Tessage, tessage.GetType(), tessage);

   ///<summary>What the document db stores of <paramref name="document"/>.</summary>
   internal string SerializeDocument(object document) => _currentSerializers.Write(StoredValueKind.Document, document.GetType(), document);

   ///<summary>Reads <paramref name="json"/>, a <paramref name="kind"/> of value stored as a <paramref name="type"/> at <paramref name="storedVersions"/>,<br/>
   /// as a migration reads it, writes what it read again as the store writes it, and lists what that lost of what <paramref name="json"/><br/>
   /// holds: a line for each member lost, with what was stored and what came back. Throws as the store's reader does where it can't read<br/>
   /// <paramref name="json"/>.</summary>
   ///<remarks>A snapshot is stored as the snapshot type of its taggregate's class, a tevent as its wrapper, and a tessage and a document as<br/>
   /// their own types.</remarks>
   internal IReadOnlyList<string> GetRoundTripLosses(StoredValueKind kind, Type type, string json, SerializedDataVersions storedVersions)
   {
      var reading = GetReader(storedVersions);
      return reading.StoredJson.DescribeLosses(type, stored: json, rewritten: _currentSerializers.Write(kind, type, reading.Serializers.Read(kind, type, json)));
   }

   ///<summary>Each member <paramref name="json"/>, stored as a <paramref name="type"/> at <paramref name="storedVersions"/>, holds, of the type it is a<br/>
   /// member of, wherever that type sits in it, and whether it holds a value there: a member renamed since by its current name.</summary>
   internal IReadOnlyList<StoredMember> GetStoredMembers(Type type, string json, SerializedDataVersions storedVersions) => GetReader(storedVersions).StoredJson.GetStoredMembers(type, json);

   VersionedReader GetReader(SerializedDataVersions versions)
   {
      if(!_readersByVersion.TryGetValue(versions, out var reading))
         _readersByVersion.Add(versions, reading = new VersionedReader(versions, _typeMap));
      return reading;
   }

   ///<summary>What reads values stored at one set of serialized data versions: the stores' serializers at those versions, and the stored<br/>
   /// JSON at them, which a rewrite at the build's versions is compared with.</summary>
   sealed class VersionedReader
   {
      internal VersionedReader(SerializedDataVersions versions, ITypeMap typeMap)
      {
         Serializers = StoreSerializers.FromVersions(versions, typeMap);
         StoredJson = IStoredJson.At(versions, typeMap, Option.IsNoneType);
      }

      internal StoreSerializers Serializers { get; }
      internal IStoredJson StoredJson { get; }
   }

   ///<summary>The serializer of the store of each <see cref="StoredValueKind"/>.</summary>
   sealed class StoreSerializers
   {
      readonly TaggregateSnapshotSerializer _snapshots;
      readonly TeventStoreSerializer _tevents;
      readonly TessagingSerializer _tessages;
      readonly DocumentDbSerializer _documents;

      StoreSerializers(TaggregateSnapshotSerializer snapshots, TeventStoreSerializer tevents, TessagingSerializer tessages, DocumentDbSerializer documents)
      {
         _snapshots = snapshots;
         _tevents = tevents;
         _tessages = tessages;
         _documents = documents;
      }

      ///<summary>The stores' own serializers, which serialize at the versions the build declares.</summary>
      internal static StoreSerializers Create(ITypeMap typeMap) => new(new(typeMap), new(typeMap), new(typeMap), new(typeMap));

      ///<summary>The stores' serializers at <paramref name="versions"/>, as a migration reads what was stored at them.</summary>
      internal static StoreSerializers FromVersions(SerializedDataVersions versions, ITypeMap typeMap) =>
         new(TaggregateSnapshotSerializer.At(versions, typeMap), TeventStoreSerializer.At(versions, typeMap), TessagingSerializer.At(versions, typeMap), DocumentDbSerializer.At(versions, typeMap));

      ///<summary>What the store of <paramref name="kind"/> writes of <paramref name="value"/>, stored as a <paramref name="type"/>.</summary>
      internal string Write(StoredValueKind kind, Type type, object value) =>
         kind switch
         {
            StoredValueKind.Snapshot => _snapshots.Serialize(value, type),
            StoredValueKind.Tevent => _tevents.Serialize((ITaggregateTevent<ITaggregateTeventWithIdentity>)value),
            StoredValueKind.Tessage => _tessages.SerializeTessage((ITessage)value),
            StoredValueKind.Document => _documents.Serialize(value),
            _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, null)
         };

      ///<summary>What the store of <paramref name="kind"/> reads of <paramref name="json"/>, stored as a <paramref name="type"/>.</summary>
      internal object Read(StoredValueKind kind, Type type, string json) =>
         kind switch
         {
            StoredValueKind.Snapshot => _snapshots.Deserialize(type, json)!,
            StoredValueKind.Tevent => _tevents.Deserialize(type, json),
            StoredValueKind.Tessage => _tessages.DeserializeTessage(type, json),
            StoredValueKind.Document => _documents.Deserialize(type, json)!,
            _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, null)
         };
   }
}
