using Compze.Must;
using Compze.Tests.Infrastructure.Diagnostics;
using Compze.Tests.Unit.CQRS.Taggregates.SnapshotRoundTrips;
using Compze.xUnitBDD;

#pragma warning disable IDE1006 //Reviewed OK: Test Naming Styles

namespace Compze.Tests.Unit.CQRS.Taggregates.Allocation;

///<summary>The bytes of managed memory that a book, with state in itself, in a component and in a shared tomponent, allocates for what a<br/>
/// taggregate store does with it: a store that persists taggregates as their state makes each unit of work's copy by restoring an empty<br/>
/// book from a snapshot, and every change publishes a tevent. The bounds are what each cost when they were set, with about a quarter<br/>
/// more as headroom, so that what Compze adds to them can't grow unseen.</summary>
///<remarks>Measured on the calling thread, in a Debug build, where the JIT allocates every object on the heap. CI runs these on Windows<br/>
/// in a Debug build and on Linux in a Release build, which allocates the same or less. When the bounds were set (2026-11-16): an empty<br/>
/// book 1,264 B, a copy 1,712 B, and a published tevent 776 B in the book, 768 B in its component and 936 B in its shared tomponent.<br/>
/// On 2026-12-11: an empty book 1,240 B, a copy 1,688 B, and a published tevent 784 B, 776 B and 944 B. The 8 B more for each tevent<br/>
/// are its time stamp, a <see cref="DateTimeOffset"/> since 2026-12-08, where it was a <see cref="DateTime"/>.</remarks>
public class Allocating_a_book
{
   readonly BookServices _services = new(SnapshotHandling.Correctly);
   readonly Book _book;
   readonly BookSnapshot _snapshot;
   readonly Queue<string> _tagsNotYetAdded = new(["second tag", "third tag", "fourth tag", "fifth tag"]);

   public Allocating_a_book()
   {
      _book = Book.Create(_services, "The title", "The author");
      _book.Rate("reader one", 4);
      _book.Chapters.Add("first");
      _book.Tags.Add("fiction");
      _snapshot = _book.TakeSnapshot();
   }

   [XF] public void an_empty_book_allocates_at_most_1_600_bytes() =>
      ManagedAllocation.Measure(() => new Book(ContainerTaggregateDependencies.SystemClockDependencies, _services)).Must().Satisfy(it => it.Bytes <= 1_600);

   [XF] public void a_copy_restored_from_a_snapshot_allocates_at_most_2_100_bytes() => ManagedAllocation.Measure(RestoredCopy).Must().Satisfy(it => it.Bytes <= 2_100);

   [XF] public void publishing_a_tevent_the_book_applies_allocates_at_most_1_000_bytes() =>
      ManagedAllocation.Measure(() => _book._mutate(it => it.Rate("reader three", 3))).Must().Satisfy(it => it.Bytes <= 1_000);

   [XF] public void publishing_a_tevent_its_component_applies_allocates_at_most_1_000_bytes() =>
      ManagedAllocation.Measure(() => _book._mutate(it => it.Chapters.Add("another"))).Must().Satisfy(it => it.Bytes <= 1_000);

   [XF] public void publishing_a_tevent_its_shared_tomponent_applies_allocates_at_most_1_200_bytes() =>
      ManagedAllocation.Measure(() => _book._mutate(it => it.Tags.Add(_tagsNotYetAdded.Dequeue()))).Must().Satisfy(it => it.Bytes <= 1_200);

   Book RestoredCopy()
   {
      var copy = new Book(ContainerTaggregateDependencies.SystemClockDependencies, _services);
      copy.RestoreFrom(_snapshot);
      return copy;
   }
}
