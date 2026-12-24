
using Compze.Tessaging.TessageTypes;

namespace Compze.Tessaging.Typermedia;

///<summary>Navigates remotable typermedia APIs wherever they are served: posts remotable typermedia tommands (<see cref="IRemotableTypermediaTommand"/>) and gets<br/>
/// remotable tueries' results, each from the one endpoint that serves its type. An <see cref="IEndpointAddressedTypermediaTessage"/><br/>
/// goes to the endpoint it is addressed to, when several serve its type. When that is the navigating endpoint itself,<br/>
/// it executes them there, as another endpoint would execute them, only without the wire. The remotable sibling of<br/>
/// <see cref="ILocalTypermediaNavigatorSession"/> and <see cref="IIndependentLocalTypermediaNavigator"/>, which execute this<br/>
/// endpoint's strictly-local tueries and tommands.</summary>
///<remarks>Independent by nature, with no unit-of-work flavor to pair with: a typermedia tessage cannot be sent remotely from<br/>
/// within a transaction (<see cref="ICannotBeSentRemotelyFromWithinTransaction"/>, asserted on every call, its own endpoint's<br/>
/// types included), so navigating through it never has a caller's unit of work to join. A singleton, resolvable from the<br/>
/// root — plain application classes take it as an ordinary constructor dependency.</remarks>
///<remarks>Each call accepts the caller's cancellation token and a deadline fixed when constructed. Omitting the deadline<br/>
/// gives the call five minutes. Caller cancellation throws <see cref="RemoteCallCanceledException"/>. Deadline expiry<br/>
/// throws an execution outcome whose inner exception is a <see cref="TimeoutException"/>.</remarks>
///<remarks>When the connection to another endpoint is lost before a tuery's result arrives, an endpoint's navigator asks the tuery once<br/>
/// more, of that endpoint's next process if the current one is gone, since a tuery only reads. It never sends a tommand again that may<br/>
/// have been executed: the call throws a <see cref="TessageOutcomeUnknownException"/>.</remarks>
///<remarks>The synchronous members are synchronous throughout, not waits on the asynchronous ones: a call needs no thread-pool<br/>
/// thread, so it isn't blocked while every pool thread is busy. A call to a type this endpoint serves itself runs its handler on<br/>
/// the calling thread, and so runs only a handler registered in its synchronous form: on encountering one registered in its asynchronous<br/>
/// form, it fails at once, before the handler runs, saying to call <see cref="GetAsync{TResult}"/> or <see cref="PostAsync(IRemotableTypermediaTommand, CancellationToken, RemoteCallDeadline?)"/>.</remarks>
#pragma warning disable CA1068 // The caller's token precedes the optional deadline, as in Compze.Threading.
public interface IRemotableTypermediaNavigator
{
   //review-naming: renamed from IRemoteTypermediaNavigator, since it navigates remotable typermedia wherever it is served, its
   //   own endpoint's included (Claude, 2026-11-28).

   ///<summary>The clock a composed navigation uses to give all its steps one deadline. An application-supplied navigator<br/>
   /// uses the system clock by default.</summary>
   internal TimeProvider Clock => TimeProvider.System;

   Task PostAsync(IRemotableTypermediaTommand tommand, CancellationToken cancellationToken = default, RemoteCallDeadline? deadline = null);
   void Post(IRemotableTypermediaTommand tommand, CancellationToken cancellationToken = default, RemoteCallDeadline? deadline = null);

   Task<TResult> PostAsync<TResult>(IRemotableTypermediaTommand<TResult> typermediaTommand, CancellationToken cancellationToken = default, RemoteCallDeadline? deadline = null) where TResult : class;
   TResult Post<TResult>(IRemotableTypermediaTommand<TResult> typermediaTommand, CancellationToken cancellationToken = default, RemoteCallDeadline? deadline = null) where TResult : class;

   ///<summary>Gets the result of a handler somewhere on the bus handling the <paramref name="tuery"/></summary>
   Task<TResult> GetAsync<TResult>(IRemotableTuery<TResult> tuery, CancellationToken cancellationToken = default, RemoteCallDeadline? deadline = null) where TResult : class;

   ///<summary>Gets the result of a handler somewhere on the bus handling the <paramref name="tuery"/>, synchronously.</summary>
   TResult Get<TResult>(IRemotableTuery<TResult> tuery, CancellationToken cancellationToken = default, RemoteCallDeadline? deadline = null) where TResult : class;
}
