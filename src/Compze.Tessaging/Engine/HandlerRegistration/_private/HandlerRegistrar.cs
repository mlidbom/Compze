using Compze.Internals.Contracts;

namespace Compze.Tessaging.Engine.HandlerRegistration._private;

///<summary>A registrar can add handlers or observers only while its registration callback is running.</summary>
abstract class HandlerRegistrar
{
   volatile bool _isCallbackCompleted;

   internal static void RunCallback<TRegistrar>(TRegistrar registrar, Action<TRegistrar> callback) where TRegistrar : HandlerRegistrar
   {
      try
      {
         callback(registrar);
      }
      finally
      {
         registrar._isCallbackCompleted = true;
      }
   }

   protected void AssertCallbackActive() =>
      State.Assert(!_isCallbackCompleted, () => "The registration callback has ended, and the registrar exists only inside it.");
}
