using Compze.Tessaging.Typermedia;
using System.Text;

namespace Compze.Tessaging._private.Transport;

enum TransportOutcome : byte
{
   Success = 1,
   HandlerFailed = 2,
   StoppingBeforeExecution = 3,
   ExpiredBeforeExecution = 4,
   RefusedBeforeExecution = 5,
   OutcomeUnknown = 6
}

///<summary>The receiver's answer to one attempt. Only the admission decision can answer that stopping prevented execution.</summary>
sealed class TransportResponse
{
   internal TransportOutcome Outcome { get; }
   internal string Payload { get; }
   internal string FailureType { get; }
   internal string Detail { get; }

   TransportResponse(TransportOutcome outcome, string payload = "", string failureType = "", string detail = "")
   {
      Outcome = outcome;
      Payload = payload;
      FailureType = failureType;
      Detail = detail;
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

   internal TFrame Encode<TFrame>(Func<TransportResponse, TFrame> encode)
   {
      try { return encode(this); }
      catch(EncoderFallbackException)
      {
         //Typermedia prepares its result before commit. This last transport boundary has no proof of rollback
         //for an unexpected invalid success payload. Preserve an existing failure outcome when its diagnostic is invalid.
         var outcome = Outcome == TransportOutcome.Success ? TransportOutcome.OutcomeUnknown : Outcome;
         return encode(Failure(outcome, typeof(EncoderFallbackException).FullName!,
                               "The receiver could not encode its result or failure details as UTF-8 (EncoderFallbackException)."));
      }
   }

   internal string ResultFor(TransportRequest request, string address)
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
         TransportOutcome.HandlerFailed           => new TessageHandlerFailedException(details),
         TransportOutcome.StoppingBeforeExecution => new EndpointStoppingBeforeExecutionException(details),
         TransportOutcome.ExpiredBeforeExecution  => new TessageNotExecutedException(details, new TimeoutException("The deadline expired before execution.")),
         TransportOutcome.RefusedBeforeExecution  => new TessageNotExecutedException(details),
         TransportOutcome.OutcomeUnknown          => new TessageOutcomeUnknownException(details, FailureType == DeadlineExpired ? new TimeoutException(Detail) : null),
         _                                        => throw new InvalidDataException($"Unsupported transport outcome {Outcome}.")
      };
      throw new PeerExchangeFailedException(failure);
   }
}