using Compze.Tessaging.Endpoints;
using Compze.Tessaging.TessageTypes;

namespace Compze.Tessaging.Administration;

///<summary>A tevent an endpoint publishes about itself as it happens, for whoever administers it, such as a failed attempt to<br/>
/// handle a tessage: observed, never handled (see <see cref="IAdministrationTeventObservationRegistrar"/>). Only Compze<br/>
/// publishes them, and none is an <see cref="ITevent"/>, so none can travel the application's bus.</summary>
///<remarks>Unlike an application's tevent, one may report a unit of work that rolled back, as<br/>
/// <see cref="ITessageHandlingAttemptFailed"/> does. It is delivered to the observers there are when it is published, and to each<br/>
/// at most once: an observer whose queue is full misses it, and the observers of<br/>
/// <see cref="IAdministrationTeventsDropped"/> are notified.</remarks>
public interface IAdministrationTevent
{
   //review-naming:administration: IAdministrationTevent, ITessageMarkedFailed and
   //   IAdministrationTeventsDropped, as src/Compze.Tessaging/dev_docs/TODO/tessaging-administration-bus.md names them.

   ///<summary>The endpoint the tevent is about, which published it.</summary>
   EndpointId Endpoint { get; }
}

///<summary>An attempt to handle a tessage in the endpoint's inbox failed, and the inbox recorded it: its handling is attempted<br/>
/// again, or the tessage is marked failed (<see cref="ITessageMarkedFailed"/>). The attempt's unit of work rolled back.</summary>
///<remarks>Published once, right after the inbox recorded the failed attempt, and not again after a restart.</remarks>
public interface ITessageHandlingAttemptFailed : IAdministrationTevent
{
   TessageId TessageId { get; }

   ///<summary>The endpoint that sent the tessage: the endpoint itself, for a tessage it sent itself.</summary>
   EndpointId Sender { get; }

   ///<summary>The full name of the tessage's type, as text: whoever observes need not have the type.</summary>
   string TessageTypeName { get; }

   ///<summary>How many attempts to handle the tessage have failed, this one included, those of the endpoint's earlier<br/>
   /// processes and those before a retry included.</summary>
   int FailedHandlingAttempts { get; }

   ///<summary>How long the tessage's handling has been failing, as the endpoint's retry policy counts it: since its first<br/>
   /// failed attempt, or since it was retried.</summary>
   TimeSpan FailingDuration { get; }

   ///<summary>What the attempt failed with.</summary>
   HandlingFailure Failure { get; }
}

///<summary>An <see cref="ITessageHandlingAttemptFailed"/> with the tessage whose handling was attempted, for observers that know<br/>
/// its type: an observer of <c>ITessageHandlingAttemptFailed&lt;IMyTommand&gt;</c> is notified of the failed handling attempts of<br/>
/// every tessage that is an <c>IMyTommand</c>.</summary>
///<remarks>The endpoint publishes this form whenever an attempt got as far as deserializing the tessage, and only the untyped<br/>
/// form when none did, such as when the tessage's body can't be deserialized.</remarks>
public interface ITessageHandlingAttemptFailed<out TTessage> : ITessageHandlingAttemptFailed where TTessage : ITessage
{
   ///<summary>The tessage whose handling was attempted: for a tevent, the tevent itself, not the<br/>
   /// <see cref="IPublisherTevent{TTevent}"/> that wraps it.</summary>
   TTessage Tessage { get; }
}

///<summary>The endpoint's inbox marked a tessage failed: its handling kept failing until the endpoint's<br/>
/// <see cref="Endpoints.ExactlyOnce.RetryPolicy"/> gave up on it. The inbox doesn't handle it again until it is retried<br/>
/// (<see cref="FailedTessageResource.Retry"/>).</summary>
///<remarks>Published once the mark has committed and the inbox has released the tessage, so that a retry it prompts takes<br/>
/// effect. Published again after each start of the endpoint, for each tessage still marked failed, so that a mark whose<br/>
/// publication the end of the endpoint's process cut short still reaches its observers: an observer must handle the same mark<br/>
/// more than once safely.</remarks>
public interface ITessageMarkedFailed : IAdministrationTevent
{
   TessageId TessageId { get; }

   ///<summary>The endpoint that sent the tessage: the endpoint itself, for a tessage it sent itself.</summary>
   EndpointId Sender { get; }

   ///<summary>The full name of the tessage's type, as the endpoint's administration lists it:<br/>
   /// <see cref="FailedTessageResource.TessageTypeName"/>.</summary>
   string TessageTypeName { get; }

   ///<summary>How many attempts to handle the tessage failed, those of the endpoint's earlier processes and those before a<br/>
   /// retry included.</summary>
   int FailedHandlingAttempts { get; }

   ///<summary>How long the tessage's handling had been failing when the endpoint's retry policy gave up on it.</summary>
   TimeSpan FailingDuration { get; }

   ///<summary>When the inbox marked the tessage failed, as its administration lists it: <see cref="FailedTessageResource.MarkedFailedAt"/>.</summary>
   DateTimeOffset MarkedFailedAt { get; }

   ///<summary>What the last failed attempt to handle the tessage failed with.</summary>
   HandlingFailure LastFailure { get; }
}

///<summary>An <see cref="ITessageMarkedFailed"/> with the tessage marked failed, for observers that know its type, as<br/>
/// <see cref="ITessageHandlingAttemptFailed{TTessage}"/> is.</summary>
///<remarks>The endpoint publishes only the untyped form of a tessage whose type is gone from its code.</remarks>
public interface ITessageMarkedFailed<out TTessage> : ITessageMarkedFailed where TTessage : ITessage
{
   ///<summary>The tessage marked failed: for a tevent, the tevent itself, not the <see cref="IPublisherTevent{TTevent}"/> that<br/>
   /// wraps it.</summary>
   TTessage Tessage { get; }
}

///<summary>Administration tevents of the endpoint may not have reached all of its observers: a queue on their way was full, and<br/>
/// what didn't fit was dropped. An observer that builds state from administration tevents reads the record again, such as<br/>
/// the endpoint's tessages marked failed (<see cref="EndpointAdministration.FailedTessages"/>).</summary>
public interface IAdministrationTeventsDropped : IAdministrationTevent
{
   ///<summary>The inclusive start time for <see cref="EndpointAdministration.FailedTessagesMarkedSince"/> or<br/>
   /// <see cref="EndpointAdministration.FailedTessagesOf{TTessage}"/>. It is the earliest time among the dropped tevents this<br/>
   /// notice covers. For a mark, including one republished on restart, it is the original <see cref="ITessageMarkedFailed.MarkedFailedAt"/>.</summary>
   DateTimeOffset EarliestDroppedAt { get; }
}
