namespace Compze.DependencyInjection.Microsoft.Extensions.Hosting._private.SystemBX.LinqBX;

///<summary>The member of Compze.Internals.SystemBX's <c>EnumerableBX</c> that this library uses: a copy, so that it depends on<br/>
/// nothing that stays in Compze's repository.</summary>
static class EnumerableBX
{
   extension<T>(IEnumerable<T> @this)
   {
      ///<summary>Executes <paramref name="action"/> for each element, and returns the sequence.</summary>
      internal IEnumerable<T> ForEach(Action<T> action)
      {
         foreach(var item in @this) action(item);
         return @this;
      }
   }
}
