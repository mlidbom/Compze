using Compze.Internals.SystemBX._private;

namespace Compze.Internals.SystemBX;

public static class ReadOnlyDictionaryBX
{
   public static (bool Success, TValue? Value) TryGetTuple<TKey, TValue>(this IReadOnlyDictionary<TKey, TValue> me, TKey key) =>
      TryGetToTuple.Call<TKey, TValue>(me.TryGetValue, key);
}
