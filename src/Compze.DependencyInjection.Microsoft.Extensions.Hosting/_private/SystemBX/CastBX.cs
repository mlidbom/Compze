using Compze.Contracts;

namespace Compze.DependencyInjection.Microsoft.Extensions.Hosting._private.SystemBX;

///<summary>Compze.Internals.SystemBX's <c>CastBX</c>: a copy, so that this library depends on nothing that stays in Compze's<br/>
/// repository.</summary>
static class CastBX
{
   extension(object @this)
   {
      internal TTarget CastTo<TTarget>() => (TTarget)@this._assert().NotNull();
   }
}
