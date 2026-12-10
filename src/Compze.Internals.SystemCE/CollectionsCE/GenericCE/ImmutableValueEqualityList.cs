using System.Collections;
using System.Runtime.CompilerServices;

namespace Compze.Internals.SystemCE.CollectionsCE.GenericCE;

///<summary>Makes an <see cref="ImmutableValueEqualityList{T}"/> from a collection expression, such as <c>["red", "green"]</c>.</summary>
public static class ImmutableValueEqualityList
{
   ///<summary>A list holding a copy of <paramref name="items"/>, in their order. A collection expression whose target is an<br/>
   /// <see cref="ImmutableValueEqualityList{T}"/> calls this.</summary>
   public static ImmutableValueEqualityList<T> Create<T>(ReadOnlySpan<T> items) => new([..items]);
}

///<summary>An immutable list that equals any other such list holding equal items in the same order, with a hash code to match. A class or a<br/>
/// record with a member declared as this type has value equality with no <c>Equals</c> written by hand, which a member declared as an<br/>
/// array, a <see cref="List{T}"/>, an <see cref="IReadOnlyList{T}"/> or an <c>ImmutableArray&lt;T&gt;</c> doesn't give it: each of those<br/>
/// equals only itself.</summary>
///<remarks>Made with a collection expression, such as <c>["red", "green"]</c>, or from any sequence, with<br/>
/// <see cref="EnumerableCE.extension{T}(IEnumerable{T}).ToImmutableValueEqualityList"/>.<br/>
/// Declare a member as this type itself, never as an <see cref="IReadOnlyList{T}"/> or another interface it implements, and never rely<br/>
/// on its equality through one: an interface says nothing about equality, so nothing keeps a <see cref="List{T}"/> out of such a member,<br/>
/// silently breaking the value equality of what holds it.</remarks>
///<remarks>It copies the items it is made from, so a change to the source afterwards changes nothing in it. Items are compared with<br/>
/// <see cref="EqualityComparer{T}.Default"/>. The hash code is computed once, as the list is made, from each item's: as with a<br/>
/// dictionary's keys, an item's hash code must not change while the list holds it.</remarks>
[CollectionBuilder(typeof(ImmutableValueEqualityList), nameof(ImmutableValueEqualityList.Create))]
public sealed class ImmutableValueEqualityList<T> : IReadOnlyList<T>, IEquatable<ImmutableValueEqualityList<T>>
{
   readonly T[] _items;
   readonly int _hashCode;

   internal ImmutableValueEqualityList(T[] items)
   {
      _items = items;
      _hashCode = HashCodeOf(items);
   }

   public int Count => _items.Length;

   public T this[int index] => _items[index];

   public IEnumerator<T> GetEnumerator() => ((IEnumerable<T>)_items).GetEnumerator();
   IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();

   ///<summary>Whether <paramref name="other"/> holds as many items as this list, each equal to the item at the same index in this list.</summary>
   public bool Equals(ImmutableValueEqualityList<T>? other) =>
      other is not null && (ReferenceEquals(this, other) || _hashCode == other._hashCode && _items.SequenceEqual(other._items));

   public override bool Equals(object? obj) => Equals(obj as ImmutableValueEqualityList<T>);
   public override int GetHashCode() => _hashCode;
   public static bool operator ==(ImmutableValueEqualityList<T>? left, ImmutableValueEqualityList<T>? right) => Equals(left, right);
   public static bool operator !=(ImmutableValueEqualityList<T>? left, ImmutableValueEqualityList<T>? right) => !Equals(left, right);

   ///<summary>Combines the items' hash codes in their order, so that lists of equal items in another order almost always differ in theirs.</summary>
   static int HashCodeOf(T[] items)
   {
      var hashCode = new HashCode();
      foreach(var item in items) hashCode.Add(item);
      return hashCode.ToHashCode();
   }
}
