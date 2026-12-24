using System.Diagnostics.CodeAnalysis;
using Compze.Internals.Contracts;

namespace Compze.Tessaging._private.CommitOrder;

///<summary>Queues items in commit order. Each unit of work reserves a position during preparation through<br/>
/// <see cref="CommitOrderedPublications"/>. Pending items block subsequent items until the unit of work commits<br/>
/// or withdraws its position. Already committed items can be enqueued directly. The caller synchronizes access.</summary>
sealed class CommitOrderedQueue<TItem>
{
   readonly LinkedList<Position> _positions = [];

   ///<summary>Number of items across committed and pending positions.</summary>
   internal int Count { get; private set; }

   ///<summary>Whether the first position has committed and its next item is available.</summary>
   internal bool CanDequeue => _positions.First?.Value.HasCommitted == true;

   ///<summary>Appends <paramref name="items"/> at a pending position. <see cref="Commit"/> makes them eligible for<br/>
   /// delivery and <see cref="Withdraw"/> removes them.</summary>
   internal Position EnqueuePending(IReadOnlyList<TItem> items)
   {
      Argument.Assert(items.Count > 0, () => "A queue position requires at least one item.");
      var position = new Position(items);
      position.Node = _positions.AddLast(position);
      Count += items.Count;
      return position;
   }

   ///<summary>Puts <paramref name="committedItems"/>, whose unit of work has committed already, at the end of the queue.</summary>
   internal void Enqueue(IReadOnlyList<TItem> committedItems) => Commit(EnqueuePending(committedItems));

   ///<summary>Allows the items at <paramref name="position"/> to be dequeued when they reach the front.<br/>
   /// Returns false if the position was already removed by <see cref="Clear"/>.</summary>
   internal bool Commit(Position position)
   {
      if(position.IsRemoved) return false;
      State.Assert(!position.HasCommitted, () => "This queue position has already committed. A unit of work can commit only once.");
      position.HasCommitted = true;
      return true;
   }

   ///<summary>Removes <paramref name="position"/> and returns its items, or an empty list if <see cref="Clear"/> already removed it.</summary>
   internal IReadOnlyList<TItem> Withdraw(Position position)
   {
      if(position.IsRemoved) return [];
      State.Assert(!position.HasCommitted, () => "A committed queue position cannot be withdrawn.");
      IReadOnlyList<TItem> withdrawn = [..position.Items];
      Remove(position);
      return withdrawn;
   }

   ///<summary>Dequeues the first item if its unit of work has committed (<see cref="CanDequeue"/>).</summary>
   internal bool TryDequeue([MaybeNullWhen(false)] out TItem item)
   {
      if(!CanDequeue)
      {
         item = default;
         return false;
      }

      var first = _positions.First!.Value;
      item = first.Items.Dequeue();
      Count--;
      if(first.Items.Count == 0) Remove(first);
      return true;
   }

   ///<summary>Removes and returns all items in queue order, including pending items. Subsequent calls to<br/>
   /// <see cref="Commit"/> or <see cref="Withdraw"/> for these positions have no effect.</summary>
   internal IReadOnlyList<TItem> Clear()
   {
      IReadOnlyList<TItem> items = [.._positions.SelectMany(it => it.Items)];
      foreach(var position in _positions)
      {
         position.IsRemoved = true;
         position.Node = null;
      }
      _positions.Clear();
      Count = 0;
      return items;
   }

   ///<summary>Removes and returns committed items matching <paramref name="predicate"/>, preserving the order of the rest.</summary>
   internal IReadOnlyList<TItem> RemoveCommittedItems(Func<TItem, bool> predicate)
   {
      List<TItem> removed = [];
      foreach(var position in _positions.Where(it => it.HasCommitted).ToList())
      {
         List<TItem> retained = [];
         foreach(var item in position.Items) (predicate(item) ? removed : retained).Add(item);
         Count -= position.Items.Count - retained.Count;
         position.Items.Clear();
         retained.ForEach(position.Items.Enqueue);
         if(position.Items.Count == 0) Remove(position);
      }
      return removed;
   }

   void Remove(Position position)
   {
      Count -= position.Items.Count;
      _positions.Remove(position.Node._assert().NotNull());
      position.Node = null;
      position.IsRemoved = true;
   }

   ///<summary>Identifies the items a unit of work enqueued together for commit or withdrawal.</summary>
   internal sealed class Position
   {
      internal Position(IReadOnlyList<TItem> items) => Items = new Queue<TItem>(items);

      internal Queue<TItem> Items { get; }
      internal LinkedListNode<Position>? Node { get; set; }
      internal bool HasCommitted { get; set; }

      ///<summary>Whether withdrawal, removal of the last item or <see cref="CommitOrderedQueue{TItem}.Clear"/> removed this position.</summary>
      internal bool IsRemoved { get; set; }
   }
}
