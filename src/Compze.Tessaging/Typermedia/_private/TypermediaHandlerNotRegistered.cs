using Compze.Tessaging.Engine.Exceptions;

namespace Compze.Tessaging.Typermedia._private;

///<summary>Records a refusal at the roster lookup, before any application handler or unit of work starts.</summary>
sealed class TypermediaHandlerNotRegistered(NoHandlerException missing) : Exception(missing.Message, missing)
{
   internal static THandler Lookup<THandler>(Type type, Func<Type, THandler> lookup)
   {
      try { return lookup(type); }
      catch(NoHandlerException missing) { throw new TypermediaHandlerNotRegistered(missing); }
   }
}
