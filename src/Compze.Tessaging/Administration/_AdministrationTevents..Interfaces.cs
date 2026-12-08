using Compze.Tessaging.Endpoints;
using Compze.Tessaging.TessageTypes;

namespace Compze.Tessaging.Administration;

///<summary>A tevent an endpoint publishes about itself as it happens, for whoever administers it, such as a failed try of a<br/>
/// tessage's handling: observed, never handled (see <see cref="IAdministrationTeventObservationRegistrar"/>). Only Compze<br/>
/// publishes them, and none is an <see cref="ITevent"/>, so none can travel the application's bus.</summary>
///<remarks>Unlike an application's tevent, one may tell of a unit of work that rolled back, as <see cref="ITessageTryFailed"/><br/>
/// does. It is delivered to the observers there are when it is published, and to each at most once: an observer whose queue is<br/>
/// full misses it, and the observers of <see cref="IAdministrationTeventsMayHaveBeenMissed"/> are told.</remarks>
public interface IAdministrationTevent
{
   //review-naming:administration: IAdministrationTevent, ITessageTryFailed, ITessageMarkedFailed and
   //   IAdministrationTeventsMayHaveBeenMissed, as src/Compze.Tessaging/dev_docs/WIP/tessaging-administration-bus.md names them.

   ///<summary>The endpoint the tevent is about, which published it.</summary>
   EndpointId Endpoint { get; }
}

///<summary>A try to handle a tessage in the endpoint's inbox failed, and the inbox recorded it: the tessage is tried again, or<br/>
/// marked failed (<see cref="ITessageMarkedFailed"/>). The try's unit of work rolled back.</summary>
///<remarks>Told once, right after the inbox recorded the failed try, and not again after a restart.</remarks>
public interface ITessageTryFailed : IAdministrationTevent
{
   TessageId TessageId { get; }

   ///<summary>The endpoint that sent the tessage: the endpoint itself, for a tessage it sent itself.</summary>
   EndpointId Sender { get; }

   ///<summary>The full name of the tessage's type, as text: whoever observes need not have the type.</summary>
   string TessageTypeName { get; }

   ///<summary>How many tries of the tessage's handling have failed, this one included, those of the endpoint's earlier<br/>
   /// processes and those before a retry included.</summary>
   int FailedTries { get; }

   ///<summary>How long the tessage's handling has been failing, as the endpoint's retry policy counts it: since its first<br/>
   /// failed try, or since it was retried.</summary>
   TimeSpan FailingTime { get; }

   ///<summary>What the try failed with.</summary>
   HandlingFailure Failure { get; }
}

///<summary>An <see cref="ITessageTryFailed"/> with the tessage whose try failed, for observers that know its type: an observer of<br/>
/// <c>ITessageTryFailed&lt;IMyTommand&gt;</c> hears of the failed tries of every tessage that is an <c>IMyTommand</c>.</summary>
///<remarks>The endpoint tells this form whenever a try got as far as deserializing the tessage, and only the untyped form when<br/>
/// none did, such as when the tessage's body can't be deserialized.</remarks>
public interface ITessageTryFailed<out TTessage> : ITessageTryFailed where TTessage : ITessage
{
   ///<summary>The tessage whose try failed: for a tevent, the tevent itself, not the <see cref="IPublisherTevent{TTevent}"/> that<br/>
   /// wraps it.</summary>
   TTessage Tessage { get; }
}

///<summary>The endpoint's inbox marked a tessage failed: its handling kept failing until the endpoint's<br/>
/// <see cref="Endpoints.ExactlyOnce.RetryPolicy"/> gave up on it. The inbox doesn't handle it again until it is retried<br/>
/// (<see cref="FailedTessage.Retry"/>).</summary>
///<remarks>Told once the mark has committed and the inbox has let go of the tessage, so that a retry it prompts is taken. Told<br/>
/// again after each start of the endpoint, for each tessage still marked failed, so that a mark whose telling the end of the<br/>
/// endpoint's process cut short is heard after all: an observer must be safe to hear of a mark more than once.</remarks>
public interface ITessageMarkedFailed : IAdministrationTevent
{
   TessageId TessageId { get; }

   ///<summary>The endpoint that sent the tessage: the endpoint itself, for a tessage it sent itself.</summary>
   EndpointId Sender { get; }

   ///<summary>The full name of the tessage's type, as text: whoever observes need not have the type.</summary>
   string TessageTypeName { get; }

   ///<summary>How many tries of the tessage's handling failed, those of the endpoint's earlier processes and those before a<br/>
   /// retry included.</summary>
   int FailedTries { get; }

   ///<summary>How long the tessage's handling had been failing when the endpoint's retry policy gave up on it.</summary>
   TimeSpan FailingTime { get; }

   ///<summary>When the inbox marked the tessage failed, as its administration lists it: <see cref="FailedTessage.MarkedFailedAt"/>.</summary>
   DateTimeOffset MarkedFailedAt
   {
      //review-naming: MarkedFailedAt, was MarkedFailedUtc: a DateTimeOffset at offset zero says Utc itself (compze-clock-is-timeprovider, 2026-12-08).
      get;
   }

   ///<summary>What the last failed try of the tessage's handling failed with.</summary>
   HandlingFailure LastFailure { get; }
}

///<summary>An <see cref="ITessageMarkedFailed"/> with the tessage marked failed, for observers that know its type, as<br/>
/// <see cref="ITessageTryFailed{TTessage}"/> is.</summary>
public interface ITessageMarkedFailed<out TTessage> : ITessageMarkedFailed where TTessage : ITessage
{
   ///<summary>The tessage marked failed: for a tevent, the tevent itself, not the <see cref="IPublisherTevent{TTevent}"/> that<br/>
   /// wraps it.</summary>
   TTessage Tessage { get; }
}

///<summary>Administration tevents of the endpoint may not have reached all of its observers: a queue on their way was full, and<br/>
/// what didn't fit was dropped. An observer that keeps anything from administration tevents reads the record again, such as<br/>
/// the endpoint's tessages marked failed (<see cref="EndpointAdministration.FailedTessages"/>).</summary>
public interface IAdministrationTeventsMayHaveBeenMissed : IAdministrationTevent
{
   ///<summary>The inclusive start time for <see cref="EndpointAdministration.FailedTessagesMarkedSince"/> or<br/>
   /// <see cref="EndpointAdministration.FailedTessagesOf{TTessage}"/>. It is the earliest time among the dropped tevents this<br/>
   /// notice covers. For a mark, including one republished on restart, it is the original <see cref="ITessageMarkedFailed.MarkedFailedAt"/>.</summary>
   DateTimeOffset ReadFailedTessagesFrom
   {
      //review-naming: ReadFailedTessagesFrom, was ReadFailedTessagesFromUtc: the inclusive recovery time, which can precede the overflow
      //   during restart replay. A DateTimeOffset at offset zero says Utc itself (compze-clock-is-timeprovider, 2026-12-08).
      get;
   }
}
