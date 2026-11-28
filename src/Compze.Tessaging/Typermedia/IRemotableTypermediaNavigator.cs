
using Compze.Tessaging.TessageTypes;

namespace Compze.Tessaging.Typermedia;

///<summary>Navigates remotable typermedia APIs wherever they are served: posts at-most-once typermedia tommands and gets<br/>
/// remotable tueries' results, each from the one endpoint that serves its type. When that is the navigating endpoint itself,<br/>
/// it executes them there, as another endpoint would execute them, only without the wire. The remotable sibling of<br/>
/// <see cref="ILocalTypermediaNavigatorSession"/> and <see cref="IIndependentLocalTypermediaNavigator"/>, which execute this<br/>
/// endpoint's strictly-local tueries and tommands.</summary>
///<remarks>Independent by nature, with no unit-of-work flavor to pair with: a typermedia tessage cannot be sent remotely from<br/>
/// within a transaction (<see cref="ICannotBeSentRemotelyFromWithinTransaction"/>, asserted on every call, its own endpoint's<br/>
/// types included), so navigating through it never has a caller's unit of work to join. A singleton, resolvable from the<br/>
/// root — plain application classes take it as an ordinary constructor dependency.</remarks>
public interface IRemotableTypermediaNavigator
{
   //review-naming: renamed from IRemoteTypermediaNavigator, since it navigates remotable typermedia wherever it is served, its
   //   own endpoint's included (Claude, 2026-11-28).

   Task PostAsync(IAtMostOnceTypermediaTommand tommand);
   void Post(IAtMostOnceTypermediaTommand tommand);

   Task<TResult> PostAsync<TResult>(IAtMostOnceTypermediaTommand<TResult> typermediaTommand);
   TResult Post<TResult>(IAtMostOnceTypermediaTommand<TResult> typermediaTommand);

   ///<summary>Gets the result of a handler somewhere on the bus handling the <paramref name="tuery"/></summary>
   Task<TResult> GetAsync<TResult>(IRemotableTuery<TResult> tuery);

   ///<summary>Synchronous wrapper for: <see cref="GetAsync{TResult}"/>.</summary>
   TResult Get<TResult>(IRemotableTuery<TResult> tuery);
}