using System.Collections;

namespace Compze.TypeIdentifiers._private;

///<summary>A read-only set that equals any other such set holding the same items, whatever their order: a set that is a value, as each part<br/>
/// of a <see cref="TypeMapContent"/> is.</summary>
///<remarks>Its hash code is computed once, from every item, so two sets of different items are almost always told apart by their hash codes<br/>
/// alone.</remarks>
sealed class SetWithValueEquality<T> : IReadOnlyCollection<T>, IEquatable<SetWithValueEquality<T>> where T : notnull
{
   readonly HashSet<T> _items;
   readonly int _hashCode;

   internal SetWithValueEquality(IEnumerable<T> items)
   {
      _items = [..items];
      _hashCode = HashCodeOfTheItemsInAnyOrder(_items);
   }

   public int Count => _items.Count;
   public IEnumerator<T> GetEnumerator() => _items.GetEnumerator();
   IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();

   public bool Equals(SetWithValueEquality<T>? other) => other is not null && _hashCode == other._hashCode && _items.SetEquals(other._items);
   public override bool Equals(object? obj) => Equals(obj as SetWithValueEquality<T>);
   public override int GetHashCode() => _hashCode;

   ///<summary>The sum of the items' hash codes, which the order they come in doesn't change.</summary>
   static int HashCodeOfTheItemsInAnyOrder(HashSet<T> items) => items.Aggregate(items.Count, (sum, item) => unchecked(sum + items.Comparer.GetHashCode(item)));
}
