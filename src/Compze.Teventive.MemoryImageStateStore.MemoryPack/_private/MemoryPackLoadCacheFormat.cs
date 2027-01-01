using System.Buffers.Binary;
using System.Collections;
using System.Reflection;
using Compze.Internals.Contracts;
using Compze.SystemBX.CollectionsBX.GenericBX;
using Compze.Teventive.MemoryImageStateStore._internal;
using MemoryPack;
using static Compze.Internals.Contracts.Contract;

namespace Compze.Teventive.MemoryImageStateStore.MemoryPack._private;

///<summary>The load cache format <see cref="TaggregateFilesBuilderMemoryPackExtensions.UseMemoryPackCache"/> plugs in: each class's snapshots,<br/>
/// stored with MemoryPack, which reads them back far faster than the JSON they come from.</summary>
///<remarks>A cache's content is <see cref="FormatMark"/>, the length of a <see cref="LoadCacheHeader"/> in four bytes, the header, then the parts<br/>
/// one after the other. A part is the length of its listings in four bytes, the listings, a <see cref="CachedListing"/> for each snapshot, then<br/>
/// the snapshots as one MemoryPack list, in the same order. The header comes first, apart, so that a cache written for another shape of the<br/>
/// snapshot type is known by its fingerprint before any snapshot is read: MemoryPack reads by position, and could read such snapshots back<br/>
/// wrong without failing.</remarks>
sealed class MemoryPackLoadCacheFormat : ILoadCacheFormat
{
   static readonly MethodInfo IsRegisteredMethod = typeof(MemoryPackFormatterProvider).GetMethod(nameof(MemoryPackFormatterProvider.IsRegistered))!;

   ///<summary>Registers the formatters of the Compze types a snapshot may hold, before any cache is read or written: each cache is read and<br/>
   /// written through an instance of this class, and this runs before the first instance is made.</summary>
   static MemoryPackLoadCacheFormat()
   {
      MemoryPackFormatterProvider.Register(EntityIdFormatter.Instance);
      MemoryPackFormatterProvider.RegisterGenericType(typeof(ImmutableValueEqualityList<>), typeof(ImmutableValueEqualityListFormatter<>));
   }

   ///<summary>The prefix identifying this cache format. A cache without this prefix is treated as empty and<br/>
   /// written anew, as one for another shape of the snapshot type is.</summary>
   static ReadOnlySpan<byte> FormatMark => "CzMemImgLoadCache3"u8;

   public void AssertSupportsSnapshotType(Type snapshotType) =>
      State.Assert(CanSerialize(snapshotType),
                   $"The memory image state store's MemoryPack cache can't hold snapshots of {snapshotType.FullName}: MemoryPack has no formatter for the type. Make it [MemoryPackable], or register a formatter for it.");

   public IReadOnlyList<ReadOnlyMemory<byte>> ReadParts(byte[] content, Type snapshotType)
   {
      if(!content.AsSpan().StartsWith(FormatMark)) return [];
      var headerStart = FormatMark.Length + sizeof(int);
      var headerLength = BinaryPrimitives.ReadInt32LittleEndian(content.AsSpan(FormatMark.Length));
      var header = MemoryPackSerializer.Deserialize<LoadCacheHeader>(content.AsSpan(headerStart, headerLength))._assert().NotNull();
      if(header.Fingerprint != SnapshotTypeShape.GetFingerprint(snapshotType)) return [];

      var parts = new List<ReadOnlyMemory<byte>>(header.PartLengths.Count);
      var partStart = headerStart + headerLength;
      foreach(var partLength in header.PartLengths)
      {
         parts.Add(content.AsMemory(partStart, partLength));
         partStart += partLength;
      }

      State.Assert(partStart == content.Length, $"The cache's header gives parts of {partStart} bytes in all, and the cache holds {content.Length}.");
      return parts;
   }

   public IReadOnlyList<CachedSnapshot> DeserializeSnapshots(ReadOnlyMemory<byte> part, Type snapshotType)
   {
      var listingsLength = BinaryPrimitives.ReadInt32LittleEndian(part.Span);
      var listings = MemoryPackSerializer.Deserialize<List<CachedListing>>(part.Span.Slice(sizeof(int), listingsLength))._assert().NotNull();
      var snapshots = (IList)MemoryPackSerializer.Deserialize(GetSnapshotListType(snapshotType), part.Span[(sizeof(int) + listingsLength)..])._assert().NotNull();
      State.Assert(snapshots.Count == listings.Count, $"A part of the cache lists {listings.Count} snapshots and holds {snapshots.Count}.");
      return [..listings.Select((listing, index) => new CachedSnapshot(listing.Key, listing.Stamp, listing.Version, snapshots[index]._assert().NotNull()))];
   }

   public byte[] SerializePart(IReadOnlyList<CachedSnapshot> snapshots, Type snapshotType)
   {
      var snapshotListType = GetSnapshotListType(snapshotType);
      var snapshotList = (IList)Activator.CreateInstance(snapshotListType, snapshots.Count)!;
      foreach(var it in snapshots) snapshotList.Add(it.Snapshot);

      var listingsBytes = MemoryPackSerializer.Serialize(new List<CachedListing>(snapshots.Select(it => new CachedListing { Key = it.Key, Stamp = it.Stamp, Version = it.Version })));
      var snapshotsBytes = MemoryPackSerializer.Serialize(snapshotListType, snapshotList);
      var part = new byte[sizeof(int) + listingsBytes.Length + snapshotsBytes.Length];
      BinaryPrimitives.WriteInt32LittleEndian(part, listingsBytes.Length);
      listingsBytes.CopyTo(part, sizeof(int));
      snapshotsBytes.CopyTo(part, sizeof(int) + listingsBytes.Length);
      return part;
   }

   public byte[] AssembleCache(IReadOnlyList<byte[]> parts, Type snapshotType)
   {
      var headerBytes = MemoryPackSerializer.Serialize(new LoadCacheHeader { Fingerprint = SnapshotTypeShape.GetFingerprint(snapshotType), PartLengths = [..parts.Select(it => it.Length)] });
      var content = new byte[FormatMark.Length + sizeof(int) + headerBytes.Length + parts.Sum(it => it.Length)];
      FormatMark.CopyTo(content);
      BinaryPrimitives.WriteInt32LittleEndian(content.AsSpan(FormatMark.Length), headerBytes.Length);
      var position = FormatMark.Length + sizeof(int);
      headerBytes.CopyTo(content, position);
      position += headerBytes.Length;
      foreach(var part in parts)
      {
         part.CopyTo(content, position);
         position += part.Length;
      }

      return content;
   }

   static Type GetSnapshotListType(Type snapshotType) => typeof(List<>).MakeGenericType(snapshotType);

   ///<summary>Whether MemoryPack serializes <paramref name="type"/>: a <c>[MemoryPackable]</c> type registers its own formatter, and<br/>
   /// any other type needs one registered.</summary>
   static bool CanSerialize(Type type) =>
      typeof(IMemoryPackFormatterRegister).IsAssignableFrom(type) || (bool)IsRegisteredMethod.MakeGenericMethod(type).Invoke(null, null)!;
}
