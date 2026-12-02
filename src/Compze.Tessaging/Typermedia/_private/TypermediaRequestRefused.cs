using Compze.Tessaging.Engine.Exceptions;

namespace Compze.Tessaging.Typermedia._private;

///<summary>The receiver could not read or route the request to an application handler.</summary>
sealed class TypermediaRequestRefused(Exception cause) : Exception(cause.Message, cause)
{
   internal static THandler Lookup<THandler>(Type type, Func<Type, THandler> lookup)
   {
      try { return lookup(type); }
      catch(NoHandlerException missing) { throw new TypermediaRequestRefused(missing); }
   }
}
