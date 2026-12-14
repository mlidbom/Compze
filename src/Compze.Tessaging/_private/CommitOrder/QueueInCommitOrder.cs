using System.Diagnostics.CodeAnalysis;
using Compze.Contracts;

namespace Compze.Tessaging._private.CommitOrder;

///<summary>A queue whose items stand in the order the units of work that put them there committed in. A unit of work takes its<br/>
/// place at the end of the queue as it prepares to commit, with its items, and they can be taken from the queue once it has<br/>
/// committed: until then, no item behind them can be taken either. If it doesn't commit, its place is withdrawn. Items that are<br/>
/// committed already, such as a tevent that arrived from another endpoint, take their place committed. Not thread safe: its<br/>
/// owner guards it.</summary>
///<remarks><see cref="PublicationsInCommitOrder"/> takes a unit of work's places as it prepares to commit, which is what puts them<br/>
/// in commit order.</remarks>
sealed class QueueInCommitOrder<TItem>
{
   readonly LinkedList<Place> _places = [];

   ///<summary>How many items the queue holds, in places whose units of work have committed or have yet to.</summary>
   internal int Count { get; private set; }

   ///<summary>Whether the first item of the queue can be taken: its unit of work has committed.</summary>
   internal bool HasAnItemToTake => _places.First?.Value.HasCommitted == true;

   ///<summary>Takes a place at the end of the queue for <paramref name="items"/>, which can't be taken until its unit of work has<br/>
   /// committed (<see cref="Commit"/>), and leave the queue if it doesn't (<see cref="Withdraw"/>).</summary>
   internal Place TakeAPlace(IReadOnlyList<TItem> items)
   {
      Argument.Assert(items.Count > 0, () => "A place holds at least one item: a unit of work with nothing for the queue takes no place in it.");
      var place = new Place(items);
      place.Node = _places.AddLast(place);
      Count += items.Count;
      return place;
   }

   ///<summary>Puts <paramref name="committedItems"/>, whose unit of work has committed already, at the end of the queue.</summary>
   internal void Enqueue(IReadOnlyList<TItem> committedItems) => Commit(TakeAPlace(committedItems));

   ///<summary>The unit of work of <paramref name="place"/> has committed: its items can be taken once they are first in the queue.<br/>
   /// Answers false, changing nothing, if the queue dropped the place first (<see cref="Clear"/>).</summary>
   internal bool Commit(Place place)
   {
      if(place.HasLeftTheQueue) return false;
      State.Assert(!place.HasCommitted, () => "A unit of work commits once: its place in the queue has committed already.");
      place.HasCommitted = true;
      return true;
   }

   ///<summary>The unit of work of <paramref name="place"/> didn't commit: its items leave the queue, and those behind it can be taken<br/>
   /// as if it had never been there. Answers the items that left, none if the queue dropped the place first (<see cref="Clear"/>).</summary>
   internal IReadOnlyList<TItem> Withdraw(Place place)
   {
      if(place.HasLeftTheQueue) return [];
      State.Assert(!place.HasCommitted, () => "A place whose unit of work has committed can't be withdrawn: its items are the queue's.");
      IReadOnlyList<TItem> withdrawn = [..place.Items];
      Remove(place);
      return withdrawn;
   }

   ///<summary>Takes the first item of the queue, if its unit of work has committed (<see cref="HasAnItemToTake"/>).</summary>
   internal bool TryTake([MaybeNullWhen(false)] out TItem item)
   {
      if(!HasAnItemToTake)
      {
         item = default;
         return false;
      }

      var first = _places.First!.Value;
      item = first.Items.Dequeue();
      Count--;
      if(first.Items.Count == 0) Remove(first);
      return true;
   }

   ///<summary>Empties the queue, answering every item it held, in order. The places whose units of work have yet to commit are<br/>
   /// dropped with the rest: committing one then puts nothing in the queue (<see cref="Commit"/> answers false), and withdrawing one<br/>
   /// withdraws nothing.</summary>
   internal IReadOnlyList<TItem> Clear()
   {
      IReadOnlyList<TItem> items = [.._places.SelectMany(it => it.Items)];
      foreach(var place in _places)
      {
         place.HasLeftTheQueue = true;
         place.Node = null;
      }
      _places.Clear();
      Count = 0;
      return items;
   }

   ///<summary>Removes the items, of the places whose units of work have committed, that <paramref name="leaves"/> selects, keeping the<br/>
   /// order of the rest. Answers those it removed.</summary>
   internal IReadOnlyList<TItem> RemoveTheCommittedItemsThat(Func<TItem, bool> leaves)
   {
      List<TItem> removed = [];
      foreach(var place in _places.Where(it => it.HasCommitted).ToList())
      {
         List<TItem> staying = [];
         foreach(var item in place.Items) (leaves(item) ? removed : staying).Add(item);
         Count -= place.Items.Count - staying.Count;
         place.Items.Clear();
         staying.ForEach(place.Items.Enqueue);
         if(place.Items.Count == 0) Remove(place);
      }
      return removed;
   }

   void Remove(Place place)
   {
      Count -= place.Items.Count;
      _places.Remove(place.Node._assert().NotNull());
      place.Node = null;
      place.HasLeftTheQueue = true;
   }

   ///<summary>The place of one unit of work's items in a <see cref="QueueInCommitOrder{TItem}"/>: the handle its unit of work<br/>
   /// commits or withdraws it by.</summary>
   internal sealed class Place
   {
      internal Place(IReadOnlyList<TItem> items) => Items = new Queue<TItem>(items);

      internal Queue<TItem> Items { get; }
      internal LinkedListNode<Place>? Node { get; set; }
      internal bool HasCommitted { get; set; }

      ///<summary>Whether the place has left the queue: withdrawn, its items all taken or removed, or dropped by<br/>
      /// <see cref="QueueInCommitOrder{TItem}.Clear"/>.</summary>
      internal bool HasLeftTheQueue { get; set; }
   }
}
