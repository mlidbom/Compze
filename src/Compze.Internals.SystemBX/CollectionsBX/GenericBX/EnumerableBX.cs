namespace Compze.Internals.SystemBX.CollectionsBX.GenericBX;

public static class EnumerableBX
{
   //refactor: The same OfTypes as LinqBX.EnumerableBX's, which a collection expression, [typeof(A), typeof(B)], does as well,
   //   since C# 12. Its callers could use one, and then it is public, so removing it waits for Magnus's word.
   ///<summary>Returns a sequence of types matching the supplied type arguments</summary>
   public static IEnumerable<Type> OfTypes<T1>() =>
      [typeof(T1)];

   ///<summary>Returns a sequence of types matching the supplied type arguments</summary>
   public static IEnumerable<Type> OfTypes<T1, T2>() => OfTypes<T1>().Append(typeof(T2));

   ///<summary>Returns a sequence of types matching the supplied type arguments</summary>
   public static IEnumerable<Type> OfTypes<T1, T2, T3>() => OfTypes<T1, T2>().Append(typeof(T3));

   ///<summary>Returns a sequence of types matching the supplied type arguments</summary>
   public static IEnumerable<Type> OfTypes<T1, T2, T3, T4>() => OfTypes<T1, T2, T3>().Append(typeof(T4));

   ///<summary>Returns a sequence of types matching the supplied type arguments</summary>
   public static IEnumerable<Type> OfTypes<T1, T2, T3, T4, T5>() => OfTypes<T1, T2, T3, T4>().Append(typeof(T5));
}
