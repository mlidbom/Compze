using Compze.DependencyInjection.Abstractions;
using Compze.Tessaging.Engine.HandlerRegistration._private;
using Compze.Tessaging.TessageTypes;

namespace Compze.Tessaging.TessageBus;

///<summary>Registers observers of committed tevents. A composed observer lives for the lifetime of the engine.
/// A dynamic observer lives until the caller ends the <see cref="IDynamicTeventObservation"/> returned by <see cref="IDynamicTeventObservers.ObserveTevents"/>.
/// Both registrars can be used only inside their callback.</summary>
///<remarks>Each observer receives its tevents off the publishing thread, in commit order, in a fresh <see cref="IScopeResolver"/>
/// outside the publishing transaction. Its queue waits for each invocation to finish. A throwing observer is reported
/// through the background-exception reporter and its queue continues with the next tevent.</remarks>
public interface ITeventObservationRegistrar
{
   ///<summary>Registers an observer for tevents compatible with <typeparamref name="TTevent"/>. The observer receives a plain<br/>
   /// <see cref="IScopeResolver"/>, never a unit of work: its invocation is a fresh scope with no transaction. While it awaits,<br/>
   /// its queue blocks no thread, and takes the observer's next tevent only once the returned task completes.</summary>
   ITeventObservationRegistrar ForTevent<TTevent>(Func<TTevent, IScopeResolver, Task> observer) where TTevent : ITevent;

   ///<summary>The synchronous form of <see cref="ForTevent{TTevent}(Func{TTevent,IScopeResolver,Task})"/>.</summary>
   ITeventObservationRegistrar ForTevent<TTevent>(Action<TTevent, IScopeResolver> observer) where TTevent : ITevent;

   ///<summary>Registers an observer of each committed unit of work's tevents compatible with <typeparamref name="TTevent"/>, as one<br/>
   /// list in the order they were published: for a reaction that is costly for each call, such as a view refreshing, or a read<br/>
   /// model writing to a database. It is called once for each committed unit of work that published any such tevent, never with<br/>
   /// an empty list.</summary>
   ///<remarks>A tevent with no unit of work known to this process comes as a list of its own: one published through<br/>
   /// <see cref="IIndependentTeventPublisher"/>, which is its own unit of work, and one that arrives from another endpoint, since<br/>
   /// nothing on it marks its sender's unit of work.</remarks>
   ITeventObservationRegistrar ForTeventsPerUnitOfWork<TTevent>(Func<IReadOnlyList<TTevent>, IScopeResolver, Task> observer) where TTevent : ITevent;

   ///<summary>The synchronous form of <see cref="ForTeventsPerUnitOfWork{TTevent}(System.Func{System.Collections.Generic.IReadOnlyList{TTevent},Compze.DependencyInjection.Abstractions.IScopeResolver,System.Threading.Tasks.Task})"/>.</summary>
   ITeventObservationRegistrar ForTeventsPerUnitOfWork<TTevent>(Action<IReadOnlyList<TTevent>, IScopeResolver> observer) where TTevent : ITevent;

   ///<summary>Registers <paramref name="observer"/>, as every form that takes the observer's dependencies as parameters does:<br/>
   /// <see cref="ITeventObservationRegistrarMI"/>.</summary>
   internal ITeventObservationRegistrar Register(TeventObserverRegistration observer);
}
