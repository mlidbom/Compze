using Compze.Contracts;

namespace Compze.Abstractions;

///<summary>An absence that converts to <see cref="Option{T}.None"/> for the required value type.</summary>
public sealed class Option
{
   Option() {}

   /// <summary>Return this when there is no value.</summary>
   public static Option None
   {
      //review-naming: Option.None lets a handler return absence without repeating its result type.
      get;
   } = new();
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
