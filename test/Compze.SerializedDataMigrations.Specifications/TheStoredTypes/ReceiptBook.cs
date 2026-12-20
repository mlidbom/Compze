using System.Collections.Concurrent;
using System.Runtime.Serialization;
using Compze.Abstractions;
using Compze.Teventive;
using Compze.Teventive.TaggregateStores;
using Compze.Teventive.Taggregates;
using Compze.Teventive.Taggregates.BaseClasses;
using Compze.Teventive.Taggregates.Tevents;
using JetBrains.Annotations;
using MemoryPack;

namespace Compze.SerializedDataMigrations.Specifications.TheStoredTypes;

#pragma warning disable CA1812 //Built by a memory image state store, through reflection, never by the specifications.

///<summary>A book of <see cref="Receipt"/>s, as the build of version 1 has it: a taggregate that a memory image state store stores as a<br/>
/// <see cref="ReceiptBookSnapshot"/>.</summary>
sealed class ReceiptBook : Taggregate<ReceiptBook, IReceiptBookTevent, ReceiptBookTevent, IReceiptBookTevent<IReceiptBookTevent>, ReceiptBookTevent<ReceiptBookTevent>>,
                           ISnapshotable<ReceiptBook, ReceiptBookSnapshot>
{
   static readonly TeventRouting<ReceiptBook, IReceiptBookTevent> Appliers = DeclareAppliers(it => it
     .For<IReceiptBookTevent.ReceiptAdded>(static (book, tevent) => book._receipts.Add(new Receipt(tevent.MessageId, tevent.Accepted, tevent.RefusalReason)))
     .IgnoreUnhandled<IReceiptBookTevent>());

   protected override TeventRouting TeventAppliers => Appliers;

   readonly List<Receipt> _receipts = [];

   public ReceiptBook(TaggregateDependencies dependencies) : base(dependencies) {}

   public IReadOnlyList<Receipt> Receipts => _receipts;

   ///<summary>A new book, <paramref name="id"/>, holding <paramref name="receipts"/>.</summary>
   public static void Create(ITaggregateStoreUpdater taggregates, EntityId id, IEnumerable<Receipt> receipts)
   {
      var book = taggregates.Create<ReceiptBook>();
      book.Publish(new ReceiptBookTevent.Created(id));
      foreach(var receipt in receipts) book.Publish(new ReceiptBookTevent.ReceiptAdded(id, receipt.MessageId, receipt.Accepted, receipt.RefusalReason));
   }

   public ReceiptBookSnapshot TakeSnapshot() => new(Id, [.._receipts]);

   public void RestoreFrom(ReceiptBookSnapshot snapshot)
   {
      RestoreIdentity(snapshot.Id);
      _receipts.AddRange(snapshot.Receipts);
   }
}

///<summary>A <see cref="ReceiptBook"/>'s whole state, as a memory image state store stores it.</summary>
[UsedImplicitly(ImplicitUseTargetFlags.WithMembers)] //Its members are read and written by Compze's serializer.
[MemoryPackable]
sealed partial class ReceiptBookSnapshot(EntityId id, IReadOnlyList<Receipt> receipts)
{
   static readonly ConcurrentDictionary<Guid, int> TimesReadFromJsonByBook = new();

   [MemoryPackAllowSerialize] public EntityId Id { get; } = id;
   public IReadOnlyList<Receipt> Receipts { get; } = receipts;

   ///<summary>How many times the snapshot of the book <paramref name="book"/> was read from its JSON since <see cref="ForgetTheReadsOf"/> last forgot them.</summary>
   internal static int TimesReadFromJson(EntityId book) => TimesReadFromJsonByBook.GetValueOrDefault(book.Value);

   internal static void ForgetTheReadsOf(EntityId book) => TimesReadFromJsonByBook.TryRemove(book.Value, out _);

   [OnDeserialized] void CountTheRead(StreamingContext _) => TimesReadFromJsonByBook.AddOrUpdate(Id.Value, 1, (_, times) => times + 1);
}

///<summary>A <see cref="ReceiptBook"/> as the build of version 0 had it, which stored its receipts as <see cref="ReceiptAsOfVersion0"/>s.</summary>
sealed class ReceiptBookAsOfVersion0 : Taggregate<ReceiptBookAsOfVersion0, IReceiptBookTevent, ReceiptBookTevent, IReceiptBookTevent<IReceiptBookTevent>, ReceiptBookTevent<ReceiptBookTevent>>,
                                       ISnapshotable<ReceiptBookAsOfVersion0, ReceiptBookSnapshotAsOfVersion0>
{
   static readonly TeventRouting<ReceiptBookAsOfVersion0, IReceiptBookTevent> Appliers = DeclareAppliers(it => it
     .For<IReceiptBookTevent.ReceiptAdded>(static (book, tevent) => book._receipts.Add(new ReceiptAsOfVersion0(tevent.MessageId, tevent.Accepted, tevent.RefusalReason)))
     .IgnoreUnhandled<IReceiptBookTevent>());

   protected override TeventRouting TeventAppliers => Appliers;

   readonly List<ReceiptAsOfVersion0> _receipts = [];

   public ReceiptBookAsOfVersion0(TaggregateDependencies dependencies) : base(dependencies) {}

   public IReadOnlyList<ReceiptAsOfVersion0> Receipts => _receipts;

   ///<summary>A new book, <paramref name="id"/>, holding <paramref name="receipts"/>.</summary>
   public static void Create(ITaggregateStoreUpdater taggregates, EntityId id, IEnumerable<Receipt> receipts)
   {
      var book = taggregates.Create<ReceiptBookAsOfVersion0>();
      book.Publish(new ReceiptBookTevent.Created(id));
      foreach(var receipt in receipts) book.Publish(new ReceiptBookTevent.ReceiptAdded(id, receipt.MessageId, receipt.Accepted, receipt.RefusalReason));
   }

   public ReceiptBookSnapshotAsOfVersion0 TakeSnapshot() => new(Id, [.._receipts]);

   public void RestoreFrom(ReceiptBookSnapshotAsOfVersion0 snapshot)
   {
      RestoreIdentity(snapshot.Id);
      _receipts.AddRange(snapshot.Receipts);
   }
}

///<summary>A <see cref="ReceiptBookAsOfVersion0"/>'s whole state, as a memory image state store stores it.</summary>
[UsedImplicitly(ImplicitUseTargetFlags.WithMembers)] //Its members are read and written by Compze's serializer.
[MemoryPackable]
sealed partial class ReceiptBookSnapshotAsOfVersion0(EntityId id, IReadOnlyList<ReceiptAsOfVersion0> receipts)
{
   [MemoryPackAllowSerialize] public EntityId Id { get; } = id;
   public IReadOnlyList<ReceiptAsOfVersion0> Receipts { get; } = receipts;
}

interface IReceiptBookTevent<out T> : ITaggregateTevent<T> where T : IReceiptBookTevent;

interface IReceiptBookTevent : ITaggregateTeventWithIdentity
{
   interface Created : IReceiptBookTevent, ITaggregateCreatedTevent;

   interface ReceiptAdded : IReceiptBookTevent
   {
      Guid MessageId { get; }
      bool Accepted { get; }
      string? RefusalReason { get; }
   }
}

[UsedImplicitly] //Built by Compze, around each tevent a book publishes.
sealed class ReceiptBookTevent<T>(T tevent) : TaggregateTevent<T>(tevent), IReceiptBookTevent<T> where T : IReceiptBookTevent;

abstract class ReceiptBookTevent : TaggregateTeventWithIdentity, IReceiptBookTevent
{
   protected ReceiptBookTevent() {}
   protected ReceiptBookTevent(EntityId taggregateId) : base(taggregateId) {}

   internal sealed class Created(EntityId book) : ReceiptBookTevent(book), IReceiptBookTevent.Created;

   [UsedImplicitly(ImplicitUseTargetFlags.WithMembers)] //Its members are read and written by Compze's serializer.
   internal sealed class ReceiptAdded(EntityId book, Guid messageId, bool accepted, string? refusalReason) : ReceiptBookTevent(book), IReceiptBookTevent.ReceiptAdded
   {
      public Guid MessageId { get; private set; } = messageId;
      public bool Accepted { get; private set; } = accepted;
      public string? RefusalReason { get; private set; } = refusalReason;
   }
}
