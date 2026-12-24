using Compze.Internals.Contracts;
using Compze.Tessaging.Typermedia;
using System.Text;

namespace Compze.Tessaging._private.Transport;

///<summary>How an attempt ended, as the receiver reports it in its response: the response code on the wire.</summary>
enum TransportOutcome : byte
{
   ///<summary>The call completed: the payload is its result, or the acknowledgement of its kind, which may be empty.</summary>
   Success = 1,
   ///<summary>The receiver certifies that the handler failed, and reports the failure's type, detail and message<br/>
   /// (<see cref="TransportResponse.FailureMessage"/>).</summary>
   HandlerFailed = 2,
   ///<summary>The receiver had closed its admission, as it stopped, so the handler never ran.</summary>
   StoppingBeforeExecution = 3,
   ///<summary>The call's deadline had passed when the receiver got it, so the receiver rejected it before admission and the handler never ran.</summary>
   ExpiredBeforeExecution = 4,
   ///<summary>The receiver rejected the call before executing it, and reports the reason and detail.</summary>
   RejectedBeforeExecution = 5,
   ///<summary>The receiver can't certify a terminal result, as when an admitted call was interrupted: the handler may or may not have run.</summary>
   OutcomeUnknown = 6,
   ///<summary>The receiver's inbox rejected an exactly-once tessage whose declared predecessor isn't the last it admitted from the<br/>
   /// sender's delivery stream, and reports its last admission (<see cref="TransportResponse.LastAdmittedSequenceNumber"/>).</summary>
   RejectedAwaitingPredecessor = 7
}

///<summary>The response to one attempt. Only admission can determine that stopping prevented execution.</summary>
sealed class TransportResponse
{
   internal TransportOutcome Outcome { get; }
   internal string Payload { get; }
   internal string FailureType { get; }
   internal string Detail { get; }

   ///<summary>The message of the exception that failed the handler or its result, which <see cref="Detail"/> has among much else:<br/>
   /// <see cref="TransportOutcome.HandlerFailed"/>'s alone.</summary>
   internal string? FailureMessage { get; }

   ///<summary>The sequence number of the last tessage the receiver's inbox admitted from the sender's delivery stream, when it rejected<br/>
   /// a tessage: <see cref="TransportOutcome.RejectedAwaitingPredecessor"/>'s alone.</summary>
   internal long? LastAdmittedSequenceNumber { get; }

   TransportResponse(TransportOutcome outcome, string payload = "", string failureType = "", string detail = "", string? failureMessage = null, long? lastAdmittedSequenceNumber = null)
   {
      if((outcome == TransportOutcome.HandlerFailed) != (failureMessage != null)) throw new InvalidDataException($"Invalid failure message for {outcome}.");
      if((outcome == TransportOutcome.RejectedAwaitingPredecessor) != lastAdmittedSequenceNumber.HasValue) throw new InvalidDataException($"Invalid last admitted sequence number for {outcome}.");
      Outcome = outcome;
      Payload = payload;
      FailureType = failureType;
      Detail = detail;
      FailureMessage = failureMessage;
      LastAdmittedSequenceNumber = lastAdmittedSequenceNumber;
   }

   internal static TransportResponse Success(string payload) => new(TransportOutcome.Success, payload);
   internal static TransportResponse Stopping { get; } = new(TransportOutcome.StoppingBeforeExecution);
   internal static TransportResponse Expired { get; } = new(TransportOutcome.ExpiredBeforeExecution);

   const string DeadlineExpired = "Compze.DeadlineExpiredDuringExecution";
   internal static TransportResponse DeadlineExpiredDuringExecution() =>
      Failure(TransportOutcome.OutcomeUnknown, DeadlineExpired, "The deadline expired after admission.");

   internal static TransportResponse Failure(TransportOutcome outcome, Exception exception) =>
      Failure(outcome, exception.GetType().FullName!, exception.ToString());

   internal static TransportResponse Failure(TransportOutcome outcome, string failureType, string detail) =>
      new(outcome, failureType: failureType, detail: detail);

   ///<summary>The handler threw <paramref name="exception"/>, or preparing its result did.</summary>
   internal static TransportResponse HandlerFailed(Exception exception) =>
      HandlerFailed(exception.GetType().FullName!, exception.ToString(), exception.Message);

   ///<summary>The handler, or preparing its result, failed with an exception of the type <paramref name="failureType"/>.</summary>
   ///<remarks><paramref name="failureMessage"/> can be null, whatever the annotation of <see cref="Exception.Message"/> says: a consumer's<br/>
   /// exception can override it to return null. The caller then gets an empty message.</remarks>
   internal static TransportResponse HandlerFailed(string failureType, string detail, string? failureMessage) =>
      new(TransportOutcome.HandlerFailed, failureType: failureType, detail: detail, failureMessage: failureMessage ?? "");

   ///<summary>The receiver's inbox rejected the tessage awaiting its predecessor, its last admitted from the sender's delivery stream<br/>
   /// being <paramref name="lastAdmittedSequenceNumber"/>.</summary>
   internal static TransportResponse RejectedAwaitingPredecessor(string failureType, string detail, long lastAdmittedSequenceNumber) =>
      new(TransportOutcome.RejectedAwaitingPredecessor, failureType: failureType, detail: detail, lastAdmittedSequenceNumber: lastAdmittedSequenceNumber);

   const string EncodingFailed = "The receiver could not encode its result or failure details as UTF-8 (EncoderFallbackException).";

   internal TFrame Encode<TFrame>(Func<TransportResponse, TFrame> encode)
   {
      try { return encode(this); }
      catch(EncoderFallbackException)
      {
         //Typermedia prepares its result before commit. This last transport boundary has no proof of rollback
         //for an unexpected invalid success payload. Preserve an existing failure outcome when its diagnostic is invalid.
         var outcome = Outcome == TransportOutcome.Success ? TransportOutcome.OutcomeUnknown : Outcome;
         return encode(new TransportResponse(outcome, failureType: typeof(EncoderFallbackException).FullName!,
                                             detail: EncodingFailed,
                                             failureMessage: FailureMessage == null ? null : EncodingFailed,
                                             lastAdmittedSequenceNumber: LastAdmittedSequenceNumber));
      }
   }

   internal string GetResult(TransportRequest request, string address)
   {
      if(Outcome == TransportOutcome.Success) return Payload;

      var details = $"""
                     Address: {address}
                     Kind: {request.Kind}
                     Type: {request.PayloadTypeIdString}
                     Outcome: {Outcome}
                     Exception Type: {FailureType}
                     Exception: {Detail}
                     """;
      Exception failure = Outcome switch
      {
         TransportOutcome.HandlerFailed           => new TessageHandlerFailedException(details, originalExceptionType: FailureType, originalExceptionMessage: FailureMessage._assert().NotNull()),
         TransportOutcome.StoppingBeforeExecution => new EndpointStoppingBeforeExecutionException(details),
         TransportOutcome.ExpiredBeforeExecution  => new TessageNotExecutedException(details, new TimeoutException("The deadline expired before execution.")),
         TransportOutcome.RejectedBeforeExecution  => new TessageNotExecutedException(details),
         TransportOutcome.RejectedAwaitingPredecessor => new DeliveryRejectedAwaitingPredecessorException(details, LastAdmittedSequenceNumber._assert().NotNull().Value),
         TransportOutcome.OutcomeUnknown          => new TessageOutcomeUnknownException(details, FailureType == DeadlineExpired ? new TimeoutException(Detail) : null),
         _                                        => throw new InvalidDataException($"Unsupported transport outcome {Outcome}.")
      };
      throw new PeerExchangeFailedException(failure);
   }
}