using Compze.Tessaging.Administration._private;
using Compze.Tessaging._internal.SqlLayer;
using Compze.Tessaging.Endpoints;

namespace Compze.Tessaging.Administration;

///<summary>A tessage an endpoint's inbox marked failed: its handling kept failing until the endpoint's retry policy gave up on<br/>
/// it, and the inbox doesn't handle it again until it is retried.</summary>
public class FailedTessageResource
{
   internal FailedTessageResource(ITessagingSqlLayer.FailedTessage failed, EndpointId endpoint)
   {
      //todo: Before the administration bus carries this resource between processes, give it a constructor
      //   that can restore its resource properties without an inbox SQL row.
      Id = failed.TessageId;
      Sender = failed.SenderEndpointId;
      TessageTypeName = failed.Type.Name;
      Body = failed.SerializedTessage;
      FailedHandlingAttempts = failed.FailedHandlingAttempts;
      FailingDuration = failed.FailingDuration;
      MarkedFailedAt = failed.MarkedFailedUtc;
      LastFailure = new HandlingFailure(failed.ExceptionType, failed.ExceptionMessage, failed.ExceptionStackTrace);
      if(failed.CanBeRetried) Retry = new RetryFailedTessageTommand(endpoint, Id);
   }

   public TessageId Id { get; }

   ///<summary>The endpoint that sent the tessage: the endpoint itself, for a tessage it sent itself.</summary>
   public EndpointId Sender { get; }

   ///<summary>The full name of the tessage's type, as text: whoever administers the endpoint need not have the type. When the type is<br/>
   /// gone from the endpoint's own code, deleted or without its type mapping, this is the last name it had there.</summary>
   public string TessageTypeName { get; }

   ///<summary>The tessage, as the endpoint's serializer wrote it.</summary>
   public string Body { get; }

   ///<summary>How many attempts to handle the tessage failed, those of the endpoint's earlier processes included.</summary>
   public int FailedHandlingAttempts { get; }

   ///<summary>How long the tessage's handling had been failing when the endpoint's retry policy gave up on it.</summary>
   public TimeSpan FailingDuration { get; }

   ///<summary>When the inbox marked the tessage failed.</summary>
   public DateTimeOffset MarkedFailedAt { get; }

   ///<summary>What the last failed attempt to handle the tessage failed with.</summary>
   public HandlingFailure LastFailure { get; }

   ///<summary>The tommand that retries the tessage, if it is still marked failed: the inbox makes it unhandled again, and handles<br/>
   /// it as it does a tessage just received, its retry policy starting over, out of the order its sender sent it in. Posting<br/>
   /// it while the tessage isn't marked failed, as once it has been retried, does nothing. A terminally failed<br/>
   /// nontransactional tommand has already committed its failure outcome and exposes no retry action.</summary>
   ///<remarks>Null while the endpoint's code lacks the type that the tessage had when it was marked failed, since nothing there could<br/>
   /// handle the tessage. Posting a retry taken earlier then throws an <see cref="InvalidOperationException"/>, and leaves the tessage<br/>
   /// marked failed. Once the endpoint has the type again, the tessage can be retried again.</remarks>
   public IAdministrationTommand? Retry { get; }
}
