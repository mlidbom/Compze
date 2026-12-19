using JetBrains.Annotations;

namespace Compze.DependencyInjection._private.SystemBX.LinqBX;

///<summary>The members of Compze.Internals.SystemBX's <c>EnumerableBX</c> that this library uses: copies, so that it depends on<br/>
/// nothing that stays in Compze's repository.</summary>
static class EnumerableBX
{
   extension<T>(IEnumerable<T> @this)
   {
      ///<summary>Executes <paramref name="action"/> for each element, and returns the sequence.</summary>
      internal IEnumerable<T> ForEach([InstantHandle] Action<T> action)
      {
         foreach(var item in @this) action(item);
         return @this;
      }

      ///<summary>Executes <paramref name="action"/> for each element, and returns the sequence.</summary>
      internal IEnumerable<T> ForEach<TReturn>([InstantHandle] Func<T, TReturn> action)
      {
         foreach(var item in @this) action(item);
         return @this;
      }
   }

   ///<summary>Returns a sequence of types matching the supplied type arguments</summary>
   internal static IEnumerable<Type> OfTypes<T1>() => [typeof(T1)];

   ///<summary>Returns a sequence of types matching the supplied type arguments</summary>
   internal static IEnumerable<Type> OfTypes<T1, T2>() => OfTypes<T1>().Append(typeof(T2));

   ///<summary>Returns a sequence of types matching the supplied type arguments</summary>
   internal static IEnumerable<Type> OfTypes<T1, T2, T3>() => OfTypes<T1, T2>().Append(typeof(T3));

   ///<summary>Returns a sequence of types matching the supplied type arguments</summary>
   internal static IEnumerable<Type> OfTypes<T1, T2, T3, T4>() => OfTypes<T1, T2, T3>().Append(typeof(T4));

   ///<summary>Returns a sequence of types matching the supplied type arguments</summary>
   internal static IEnumerable<Type> OfTypes<T1, T2, T3, T4, T5>() => OfTypes<T1, T2, T3, T4>().Append(typeof(T5));

   ///<summary>Returns a sequence of types matching the supplied type arguments</summary>
   internal static IEnumerable<Type> OfTypes<T1, T2, T3, T4, T5, T6>() => OfTypes<T1, T2, T3, T4, T5>().Append(typeof(T6));

   ///<summary>Returns a sequence of types matching the supplied type arguments</summary>
   internal static IEnumerable<Type> OfTypes<T1, T2, T3, T4, T5, T6, T7>() => OfTypes<T1, T2, T3, T4, T5, T6>().Append(typeof(T7));

   ///<summary>Returns a sequence of types matching the supplied type arguments</summary>
   internal static IEnumerable<Type> OfTypes<T1, T2, T3, T4, T5, T6, T7, T8>() => OfTypes<T1, T2, T3, T4, T5, T6, T7>().Append(typeof(T8));
}
