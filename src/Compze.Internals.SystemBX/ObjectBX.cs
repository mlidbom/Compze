using Compze.Contracts;

namespace Compze.Internals.SystemBX;

public static class ObjectBX
{
   ///<summary>Returns string.Empty if ToString() returns null.</summary>
   public static string ToStringBX(this object @this)
   {
      //refactor: ToString() ?? "" does this as well, and nothing calls it: it is public, so removing it waits for Magnus's word.
      return @this.ToString() ?? string.Empty;
   }

   /// <summary>
   /// Returns <paramref name="me"/> repeated <paramref name="times"/> times.
   /// </summary>
   public static IEnumerable<T> Repeat<T>(this T me, int times)
   {
      //refactor: The BCL's Enumerable.Repeat does this as well: it is public, so removing it waits for Magnus's word.
      while(times-- > 0)
      {
         yield return me;
      }
   }

   public static string ToStringNotNull(this object @this) => @this.ToString()._assert().NotNull();
}
