using Compze.Internals.Contracts;
using Compze.Tessaging.Engine.HandlerRegistration._private;
using Compze.Tessaging.TessageTypes;

namespace Compze.Tessaging.Engine._private;

///<summary>A synchronous call runs handlers on the calling thread. It rejects asynchronous handlers before<br/>
/// running any handler. Blocking on an asynchronous handler could stall the caller's unit of work if all<br/>
/// thread pool threads are busy. Checking the registered form makes this independent of thread pool load.</summary>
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
   /// <paramref name="isSynchronous"/>.</summary>
   internal void AssertSynchronousHandler(Type tessageType, bool isSynchronous) =>
      State.Assert(isSynchronous,
                   $"The handler of {tessageType.FullName} was registered in its asynchronous form, and {_name} is synchronous. {GetSynchronousCallGuidance("the handler in its synchronous form")}");

   ///<summary>Asserts that every one of <paramref name="handlers"/>, the participation handlers that publishing <paramref name="tevent"/><br/>
   /// runs, was registered in its synchronous form.</summary>
   internal void AssertSynchronousTeventHandlers(IReadOnlyList<TeventHandlerRegistration> handlers, ITevent tevent)
   {
      var asynchronousHandlers = handlers.Where(it => !it.Handler.IsSynchronous).ToList();
      State.Assert(asynchronousHandlers.Count == 0,
                   $"""
                          Publishing {tevent.GetType().FullName} runs participation handlers registered in their asynchronous form, and {_name} is synchronous. The handlers subscribed to: {string.Join(", ", asynchronousHandlers.Select(it => it.SubscribedTeventType.FullName))}. {GetSynchronousCallGuidance("those handlers in their synchronous form")}
                          A taggregate publishes its tevents synchronously, so a participation handler of a taggregate's tevents must be registered in its synchronous form.
                          """);
   }

   string GetSynchronousCallGuidance(string handlerDescription) =>
      $"A synchronous call runs only handlers registered in their synchronous form: waiting for an asynchronous one needs a free thread-pool thread, and stalls while the pool is busy. Call {_asynchronousForm}, or register {handlerDescription}.";
}
