using Compze.Contracts;

namespace Compze.Tessaging.Engine.HandlerRegistration._private;

///<summary>A registrar can add handlers or observers only while its registration callback is running.</summary>
abstract class HandlerRegistrar
{
   volatile bool _callbackHasEnded;

   internal static void RunCallback<TRegistrar>(TRegistrar registrar, Action<TRegistrar> callback) where TRegistrar : HandlerRegistrar
   {
      try
      {
         callback(registrar);
      }
      finally
      {
         registrar._callbackHasEnded = true;
      }
   }

   protected void AssertUsedOnlyInsideItsCallback() =>
      State.Assert(!_callbackHasEnded, () => "The registration callback has ended, and the registrar exists only inside it.");
}
