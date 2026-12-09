using System.Collections;
using System.Runtime.CompilerServices;

namespace Compze.Internals.SystemCE.CollectionsCE.GenericCE;

///<summary>Makes a <see cref="ListWithValueEquality{T}"/> from a collection expression, such as <c>["red", "green"]</c>.</summary>
public static class ListWithValueEquality
{
   ///<summary>A list holding a copy of <paramref name="items"/>, in their order. A collection expression whose target is a<br/>
   /// <see cref="ListWithValueEquality{T}"/> calls this.</summary>
   public static ListWithValueEquality<T> Create<T>(ReadOnlySpan<T> items) => new([..items]);
}

///<summary>An immutable list that equals any other such list holding equal items in the same order, with a hash code to match. A class or a<br/>
/// record with a member of this type has value equality with no <c>Equals</c> written by hand, which a member declared as an array, a<br/>
/// <see cref="List{T}"/>, an <see cref="IReadOnlyList{T}"/> or an <c>ImmutableArray&lt;T&gt;</c> doesn't give it: each of those equals<br/>
/// only itself.</summary>
///<remarks>Made with a collection expression, such as <c>["red", "green"]</c>, or from any sequence, with<br/>
/// <see cref="EnumerableCE.extension{T}(IEnumerable{T}).ToListWithValueEquality"/>. It copies the items it is made from, so a change to<br/>
/// the source afterwards changes nothing in it.</remarks>
///<remarks>Items are compared with <see cref="EqualityComparer{T}.Default"/>. The hash code is computed once, as the list is made, from each<br/>
/// item's: as with a dictionary's keys, an item's hash code must not change while the list holds it.</remarks>
[CollectionBuilder(typeof(ListWithValueEquality), nameof(ListWithValueEquality.Create))]
public sealed class ListWithValueEquality<T> : IReadOnlyList<T>, IEquatable<ListWithValueEquality<T>>
{
   //review-naming: ListWithValueEquality, chosen by the systemce-list-with-value-equality haigent (2026-12-09), for a public type of
   //   Compze.Internals.SystemCE. It says what sets it apart from the BCL's lists, as TypeIdentifiers' internal SetWithValueEquality does.
   readonly T[] _items;
   readonly int _hashCode;

   internal ListWithValueEquality(T[] items)
   {
      _items = items;
      _hashCode = HashCodeOf(items);
   }

   public int Count => _items.Length;

   public T this[int index] => _items[index];

   public IEnumerator<T> GetEnumerator() => ((IEnumerable<T>)_items).GetEnumerator();
   IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();

   ///<summary>Whether <paramref name="other"/> holds as many items as this list, each equal to the item at the same index in this list.</summary>
   public bool Equals(ListWithValueEquality<T>? other) =>
      other is not null && (ReferenceEquals(this, other) || _hashCode == other._hashCode && _items.SequenceEqual(other._items));

   public override bool Equals(object? obj) => Equals(obj as ListWithValueEquality<T>);
   public override int GetHashCode() => _hashCode;
   public static bool operator ==(ListWithValueEquality<T>? left, ListWithValueEquality<T>? right) => Equals(left, right);
   public static bool operator !=(ListWithValueEquality<T>? left, ListWithValueEquality<T>? right) => !Equals(left, right);

   ///<summary>Combines the items' hash codes in their order, so that lists of equal items in another order almost always differ in theirs.</summary>
   static int HashCodeOf(T[] items)
   {
      var hashCode = new HashCode();
      foreach(var item in items) hashCode.Add(item);
      return hashCode.ToHashCode();
   }
}
