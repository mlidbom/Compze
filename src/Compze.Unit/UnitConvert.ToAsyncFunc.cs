namespace Compze.SystemCE;

public static partial class UnitConvert
{
   ///<summary>Converts a <see cref="Func{TResult}"/> returning <see cref="Task"/> to one returning <see cref="Task{TResult}"/> of <see cref="Unit"/>.</summary>
   public static Func<Task<Unit>> ToAsyncFunc(this Func<Task> @this) =>
      async () =>
      {
         //rationale:violation-approved:Magnus-2026-11-28: the BCL's ConfigureAwait(false), not caf: Compze.Unit targets netstandard2.0,
         //   and caf's awaitables are in Compze.Threading, which targets net11.0 and depends on Compze.Unit. Nothing but a return follows
         //   the await, and Compze's code awaits this method's task through caf, which resumes on the thread pool.
         await @this().ConfigureAwait(false);
         return unit;
      };

   ///<summary>Converts a <see cref="Func{T, TResult}"/> returning <see cref="Task"/> to one returning <see cref="Task{TResult}"/> of <see cref="Unit"/>.</summary>
   public static Func<TParam, Task<Unit>> ToAsyncFunc<TParam>(this Func<TParam, Task> @this) =>
      async param =>
      {
         //rationale:violation-approved:Magnus-2026-11-28: ConfigureAwait(false), not caf: see the overload above.
         await @this(param).ConfigureAwait(false);
         return unit;
      };

   ///<summary>Converts a <see cref="Func{T1, T2, TResult}"/> returning <see cref="Task"/> to one returning <see cref="Task{TResult}"/> of <see cref="Unit"/>.</summary>
   public static Func<TParam1, TParam2, Task<Unit>> ToAsyncFunc<TParam1, TParam2>(this Func<TParam1, TParam2, Task> @this) =>
      async (param, param2) =>
      {
         //rationale:violation-approved:Magnus-2026-11-28: ConfigureAwait(false), not caf: see the overload above.
         await @this(param, param2).ConfigureAwait(false);
         return unit;
      };
}
