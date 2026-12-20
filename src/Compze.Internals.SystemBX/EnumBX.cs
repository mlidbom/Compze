namespace Compze.Internals.SystemBX;

public static class EnumBX
{
   public static bool IsValid<TEnum>(this TEnum value) where TEnum : struct, Enum
   {
      //refactor: The BCL's Enum.IsDefined<TEnum>(value), since .NET 5, does this as well, and nothing calls it:
      //   it is public, so removing it waits for Magnus's word.
      return Values<TEnum>().Contains(value);
   }

   static IReadOnlySet<TEnum> Values<TEnum>() where TEnum : struct, Enum
      => TypeCache<TEnum>.ValidValues;

   static class TypeCache<T> where T : struct, Enum
   {
      public static readonly IReadOnlySet<T> ValidValues = Enum.GetValues<T>().ToHashSet();
   }
}
