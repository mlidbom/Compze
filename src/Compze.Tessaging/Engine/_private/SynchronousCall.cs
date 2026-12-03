using Compze.Contracts;
using Compze.Tessaging.Engine.HandlerRegistration._private;
using Compze.Tessaging.TessageTypes;

namespace Compze.Tessaging.Engine._private;

///<summary>A call that runs handlers on its calling thread, named by its verb, such as <c>Execute</c> or <c>Publish</c>, beside its<br/>
/// asynchronous form, such as <c>ExecuteAsync</c>: it runs only handlers registered in their synchronous form, and refuses, before it<br/>
/// runs any, to run one registered in its asynchronous form.</summary>
///<remarks>Why: waiting synchronously for an asynchronous handler needs a free thread-pool thread to finish it, and stalls while the pool<br/>
/// is busy, inside the caller's unit of work. The refusal goes by the form the handler was registered in, so it fails the same way every<br/>
/// time, with or without load, the first time the code runs.</remarks>
sealed class SynchronousCall
{
   ///<summary>The local navigators' <c>Execute</c>.</summary>
   internal static SynchronousCall Execute { get; } = new("Execute", "ExecuteAsync");

   ///<summary>The tevent publishers' <c>Publish</c>.</summary>
   internal static SynchronousCall Publish { get; } = new("Publish", "PublishAsync");

   ///<summary>The tommand senders' <c>Send</c>, of a tommand whose handler runs inline.</summary>
   internal static SynchronousCall Send { get; } = new("Send", "SendAsync");

   ///<summary>The remotable navigator's <c>Get</c>, of a tuery the endpoint serves itself.</summary>
   internal static SynchronousCall Get { get; } = new("Get", "GetAsync");

   ///<summary>The remotable navigator's <c>Post</c>, of a tommand the endpoint serves itself.</summary>
   internal static SynchronousCall Post { get; } = new("Post", "PostAsync");

   readonly string _name;
   readonly string _asynchronousForm;

   SynchronousCall(string name, string asynchronousForm)
   {
      _name = name;
      _asynchronousForm = asynchronousForm;
   }

   ///<summary>Asserts that the handler of <paramref name="tessageType"/>, a single-handler kind, was registered in its synchronous form:<br/>
   /// <paramref name="handlerIsSynchronous"/>.</summary>
   internal void AssertItCanRunTheHandlerOf(Type tessageType, bool handlerIsSynchronous) =>
      State.Assert(handlerIsSynchronous,
                   () => $"The handler of {tessageType.FullName} was registered in its asynchronous form, and {_name} is synchronous. {WhyAndWhatToDo("the handler in its synchronous form")}");

   ///<summary>Asserts that every one of <paramref name="handlers"/>, the participation handlers that publishing <paramref name="tevent"/><br/>
   /// runs, was registered in its synchronous form.</summary>
   internal void AssertItCanRunEveryOneOf(IReadOnlyList<TeventHandlerRegistration> handlers, ITevent tevent)
   {
      var asynchronous = handlers.Where(it => !it.Handler.IsSynchronous).ToList();
      State.Assert(asynchronous.Count == 0,
                   () => $"""
                          Publishing {tevent.GetType().FullName} runs participation handlers registered in their asynchronous form, and {_name} is synchronous. The handlers subscribed to: {string.Join(", ", asynchronous.Select(it => it.SubscribedTeventType.FullName))}. {WhyAndWhatToDo("those handlers in their synchronous form")}
                          A taggregate publishes its tevents synchronously, so a participation handler of a taggregate's tevents must be registered in its synchronous form.
                          """);
   }

   string WhyAndWhatToDo(string theHandlers) =>
      $"A synchronous call runs only handlers registered in their synchronous form: waiting for an asynchronous one needs a free thread-pool thread, and stalls while the pool is busy. Call {_asynchronousForm}, or register {theHandlers}.";
}
