using Compze.DependencyInjection.Abstractions;

namespace Compze.Tessaging.Administration._private.Tevents;

///<summary>Adds each observer it is handed through the callback it was created with: the endpoint's builder, while the endpoint is<br/>
/// composed.</summary>
class AdministrationTeventObservationRegistrar(Action<AdministrationTeventObserver> addObserver) : IAdministrationTeventObservationRegistrar
{
   readonly Action<AdministrationTeventObserver> _addObserver = addObserver;

   public IAdministrationTeventObservationRegistrar ForTevent<TAdministrationTevent>(Func<TAdministrationTevent, IScopeResolver, Task> observer)
      where TAdministrationTevent : IAdministrationTevent
   {
      _addObserver(AdministrationTeventObserver.Create(observer));
      return this;
   }
}
