using Compze.Tessaging.Endpoints;
using Compze.Tessaging.TessageTypes;

namespace Compze.Tessaging.Administration;

///<summary>A tessage an endpoint's inbox marked failed: its handling kept failing until the endpoint's retry policy gave up on<br/>
/// it, and the inbox doesn't handle it again until it is retried.</summary>
public sealed class FailedTessage
{
   internal FailedTessage(TessageId id, EndpointId sender, string tessageTypeName, string body, int failedTries, TimeSpan failingTime, DateTime markedFailedUtc, HandlingFailure lastFailure, IAtMostOnceTypermediaTommand retry)
   {
      Id = id;
      Sender = sender;
      TessageTypeName = tessageTypeName;
      Body = body;
      FailedTries = failedTries;
      FailingTime = failingTime;
      MarkedFailedUtc = markedFailedUtc;
      LastFailure = lastFailure;
      Retry = retry;
   }

   public TessageId Id { get; }

   ///<summary>The endpoint that sent the tessage: the endpoint itself, for a tessage it sent itself.</summary>
   public EndpointId Sender { get; }

   ///<summary>The full name of the tessage's type, as text: whoever administers the endpoint need not have the type.</summary>
   public string TessageTypeName { get; }

   ///<summary>The tessage, as the endpoint's serializer wrote it.</summary>
   public string Body { get; }

   ///<summary>How many tries of the tessage's handling failed, those of the endpoint's earlier processes included.</summary>
   public int FailedTries { get; }

   ///<summary>How long the tessage's handling had been failing when the endpoint's retry policy gave up on it.</summary>
   public TimeSpan FailingTime { get; }

   ///<summary>When the inbox marked the tessage failed.</summary>
   public DateTime MarkedFailedUtc { get; }

   ///<summary>What the last failed try of the tessage's handling failed with.</summary>
   public HandlingFailure LastFailure { get; }

   ///<summary>The form that retries the tessage, if it is still marked failed: the inbox makes it unhandled again, and handles<br/>
   /// it as it does a tessage just received, its retry policy starting over, out of the order its sender sent it in. Posting<br/>
   /// it while the tessage isn't marked failed, as once it has been retried, does nothing.</summary>
   public IAtMostOnceTypermediaTommand Retry { get; }
}
