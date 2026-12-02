using System.Text;
using Compze.Must;
using Compze.Tessaging._internal.Transport;
using Compze.Tessaging._private.Transport;
using Compze.Tessaging._private.Transport.NamedPipes;
using Compze.Tessaging.Typermedia;
using Compze.xUnitBDD;
using static Compze.Must.MustActions;

namespace Compze.Tessaging.InternalSpecifications;

public class Preparing_a_named_pipe_frame
{
   //A substring split between the two UTF-16 code units. All encoding in these specifications is in memory.
   static string IncompleteCharacter => char.ConvertFromUtf32(0x1F642)[..1];

   [XF] public void an_unencodable_request_fails_before_it_can_be_given_an_exchange_id()
   {
      var request = new TransportRequest(TransportRequestKind.BestEffortTevent, TessageId.New(), "type", "type", IncompleteCharacter);
      var failure = Invoking(() => NamedPipeFraming.EncodeRequest(request)).Must().Throw<PeerExchangeFailedException>().Which.CallerException;
      (failure is TessageNotExecutedException { InnerException: EncoderFallbackException }).Must().BeTrue();
      failure.Message.Must().Contain(request.TessageId.ToString());
   }

   [XF] public async Task an_unencodable_result_has_an_encodable_handler_failure_reply_for_the_same_exchange()
   {
      var reply = await RoundTripAsync(TransportResponse.Success(IncompleteCharacter));
      reply.Outcome.Must().Be(TransportOutcome.HandlerFailed);
      reply.FailureType.Must().Be(typeof(EncoderFallbackException).FullName!);
   }

   [XF] public async Task an_unencodable_failure_detail_preserves_uncertainty_about_execution()
   {
      var reply = await RoundTripAsync(TransportResponse.Failure(TransportOutcome.OutcomeUnknown, "failure", IncompleteCharacter));
      reply.Outcome.Must().Be(TransportOutcome.OutcomeUnknown);
      reply.Detail.Must().Contain(nameof(EncoderFallbackException));
   }

   static async Task<TransportResponse> RoundTripAsync(TransportResponse response)
   {
      using var bytes = new MemoryStream();
      await NamedPipeFraming.EncodeResponse(response).WriteAsync(bytes, 19, CancellationToken.None);
      bytes.Position = 0;
      var (id, reply) = await NamedPipeFraming.ReadResponseAsync(bytes, CancellationToken.None);
      id.Must().Be(19UL);
      return reply;
   }
}
