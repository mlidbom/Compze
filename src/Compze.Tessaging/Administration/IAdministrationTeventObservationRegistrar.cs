using Compze.DependencyInjection.Abstractions;

namespace Compze.Tessaging.Administration;

///<summary>Declares the observers of the administration tevents an endpoint publishes about itself (<see cref="IAdministrationTevent"/>):<br/>
/// what an endpoint declaration's <c>ObserveAdministrationTevents</c> override receives.</summary>
///<remarks>Nothing waits for an observer: publishing an administration tevent never slows the handling it reports. Each<br/>
/// observer has a bounded queue of its own, and gets the tevents it observes one at a time, in the order they were published,<br/>
/// off the thread that published them, each in a fresh scope with no transaction. A slow observer fills only its own queue:<br/>
/// what doesn't fit is dropped for it, and the observers of <see cref="IAdministrationTeventsMayHaveBeenMissed"/> are notified.<br/>
/// A throwing observer is reported through the endpoint's background-exception reporter, never called again with that tevent,<br/>
/// and goes on to the next.</remarks>
public interface IAdministrationTeventObservationRegistrar
{
   //review-naming:administration: IAdministrationTeventObservationRegistrar, as
   //   src/Compze.Tessaging/dev_docs/WIP/tessaging-administration-bus.md names it.

   ///<summary>Observes the administration tevents compatible with <typeparamref name="TAdministrationTevent"/>: an observer of<br/>
   /// <see cref="ITessageMarkedFailed{TTessage}"/> of an interface is notified of every tessage marked failed that implements it.</summary>
   IAdministrationTeventObservationRegistrar ForTevent<TAdministrationTevent>(Func<TAdministrationTevent, IScopeResolver, Task> observer)
      where TAdministrationTevent : IAdministrationTevent;
}
