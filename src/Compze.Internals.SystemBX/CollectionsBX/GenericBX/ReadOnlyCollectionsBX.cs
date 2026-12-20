namespace Compze.Internals.SystemBX.CollectionsBX.GenericBX;

public static class ReadOnlyCollectionsBX
{
   //review: AddToCopy and SetInCopy return a mutable copy of a read-only collection, where the BCL's ImmutableDictionary.Add and
   //   ImmutableHashSet.Add do the job.
   public static Dictionary<TKey, TValue> AddToCopy<TKey, TValue>(this IReadOnlyDictionary<TKey, TValue> @this, TKey key, TValue value) where TKey : notnull => new(@this) { { key, value } };

   ///<summary>Like <see cref="AddToCopy{TKey,TValue}"/> but overwrites: the copy holds <paramref name="value"/> under <paramref name="key"/> whether or not the key was already present.</summary>
   public static Dictionary<TKey, TValue> SetInCopy<TKey, TValue>(this IReadOnlyDictionary<TKey, TValue> @this, TKey key, TValue value) where TKey : notnull => new(@this) { [key] = value };

   public static HashSet<T> AddToCopy<T>(this IReadOnlySet<T> @this, T item) => [..@this, item];
}
