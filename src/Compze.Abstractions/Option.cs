using Compze.Contracts;

namespace Compze.Abstractions;

///<summary>
/// Makes an <see cref="Option{T}"/> without naming its type: <see cref="None"/>, an absence that converts to
/// <see cref="Option{T}.None"/> for the required value type,<br/>
/// and <see cref="FromNullable{T}(T)"/> and <see cref="FromNullable{T}(Nullable{T})"/>, which turn a value that may be null into an <see cref="Option{T}"/>.
///</summary>
public sealed class Option
{
   Option() {}

   /// <summary>Return this when there is no value.</summary>
   public static Option None
   {
      //review-naming: Option.None lets a handler return absence without repeating its result type.
      get;
   } = new();

   /// <summary>
   /// <see cref="Option{T}.None"/> when <paramref name="value"/> is null, otherwise <see cref="Option{T}.Some"/> holding it.<br/>
   /// For a reference that may be null, such as what <see cref="Enumerable.FirstOrDefault{TSource}(IEnumerable{TSource})"/> returns.
   /// </summary>
   public static Option<T> FromNullable<T>(T? value) where T : class =>
      value is null ? None : new Option<T>.Some(value);

   /// <summary>
   /// <see cref="Option{T}.None"/> when <paramref name="value"/> has no value, otherwise <see cref="Option{T}.Some"/> holding its value.<br/>
   /// For a <see cref="Nullable{T}"/>, such as an <c>int?</c>.
   /// </summary>
   public static Option<T> FromNullable<T>(T? value) where T : struct =>
      value is {} present ? new Option<T>.Some(present) : None;

   ///<summary>Whether a value of <paramref name="type"/> is an absence of a value: an <see cref="Option{T}.None"/>. A member of a stored value<br/>
   /// that holds one holds no value, as a migration of the stored data compares what it rewrote with what was stored.</summary>
   internal static bool IsAnAbsenceOfAValue(Type type) => type.IsGenericType && type.GetGenericTypeDefinition() == typeof(Option<>.None);
}

///<summary>Either <see cref="Some"/> carrying a value or <see cref="None"/>. A switch on the two cases is exhaustive.</summary>
public closed class Option<T> where T : notnull
{
   /// <summary>Holds the value that was found.</summary>
   public sealed class Some : Option<T>
   {
      public Some(T value)
      {
         Argument.NotNull(value);
         Value = value;
      }

      public T Value { get; }
   }

   /// <summary>Indicates that there is no value.</summary>
   public sealed class None : Option<T>
   {
      internal static readonly None Instance = new();
   }

#pragma warning disable CA2225 // The named forms are new Option<T>.Some(value) and Option.None.
   /// <summary>Wraps <paramref name="value"/> in <see cref="Some"/>.</summary>
   public static implicit operator Option<T>(T value) => new Some(value);

   /// <summary>Converts <see cref="Option.None"/> to the shared <see cref="None"/> for <typeparamref name="T"/>.</summary>
   public static implicit operator Option<T>(Option none)
   {
      Argument.NotNull(none);
      return None.Instance;
   }
#pragma warning restore CA2225
}
