using Compze.Tessaging.TessageTypes;

namespace Compze.Tessaging.Typermedia._internal;

///<summary>One navigation of a <see cref="NavigationSpecification"/> or a <see cref="NavigationSpecification{TResult}"/> while it<br/>
/// runs: makes the call of each step, on the navigator it runs on, with the cancellation token and the deadline it was given,<br/>
/// and refuses to start a step that either no longer lets start.</summary>
///<remarks>A specification declares its steps and walks them in order; what makes the calls is Compze.Tessaging's, which<br/>
/// implements this. So a tapi, an assembly of tessages, can publish specifications with no reference to Compze.Tessaging.</remarks>
interface IOngoingNavigation
{
   ///<summary>Gets the result of <paramref name="tuery"/>, synchronously, on the calling thread.</summary>
   TResult Get<TResult>(IRemotableTuery<TResult> tuery) where TResult : class;

   ///<summary>Posts <paramref name="tommand"/> and returns its result, synchronously, on the calling thread.</summary>
   TResult Post<TResult>(IAtMostOnceTypermediaTommand<TResult> tommand) where TResult : class;

   ///<summary>Posts <paramref name="tommand"/>, which returns nothing, synchronously, on the calling thread.</summary>
   void Post(IAtMostOnceTypermediaTommand tommand);

   ///<summary>Gets the result of <paramref name="tuery"/>.</summary>
   Task<TResult> GetAsync<TResult>(IRemotableTuery<TResult> tuery) where TResult : class;

   ///<summary>Posts <paramref name="tommand"/> and returns its result.</summary>
   Task<TResult> PostAsync<TResult>(IAtMostOnceTypermediaTommand<TResult> tommand) where TResult : class;

   ///<summary>Posts <paramref name="tommand"/>, which returns nothing.</summary>
   Task PostAsync(IAtMostOnceTypermediaTommand tommand);

   ///<summary>Throws if the navigation's caller has cancelled it, or its deadline has passed: called between one step and<br/>
   /// the next, so that a navigation stops at the step it no longer has the time or the leave to start.</summary>
   void ThrowIfTheNextStepCannotStart();
}
