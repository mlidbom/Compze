using System.Text;
using Compze.Must;
using Compze.Tessaging.Endpoints;
using Compze.Tessaging.Endpoints._private;
using Compze.Tessaging._private.Transport;
using Compze.Tessaging._private.Transport.FramedConnections;
using Compze.Tessaging.Typermedia;
using Compze.xUnitBDD;
using static Compze.Must.MustActions;

namespace Compze.Tessaging.InternalSpecifications;

public class Preparing_an_exchange_frame
{
   //A substring split between the two UTF-16 code units. All encoding in these specifications is in memory.
   static string IncompleteCharacter => char.ConvertFromUtf32(0x1F642)[..1];

   [XF] public void an_unencodable_request_fails_before_it_can_be_given_an_exchange_id()
   {
      var request = new TransportRequest(TransportRequestKind.BestEffortTevent, TessageId.New(), "type", "type", IncompleteCharacter, publisher: EndpointInstance.CreatedNow(EndpointId.New()));
      var failure = Invoking(() => ExchangeFraming.EncodeRequest(request)).Must().Throw<PeerExchangeFailedException>().Which.CallerException;
      (failure is TessageNotExecutedException { InnerException: EncoderFallbackException }).Must().BeTrue();
      failure.Message.Must().Contain(request.TessageId.ToString());
   }

   [XF] public void an_unencodable_success_without_proof_of_rollback_preserves_the_exchange_id_and_reports_uncertainty()
   {
      var reply = RoundTrip(TransportResponse.Success(IncompleteCharacter));
      reply.Outcome.Must().Be(TransportOutcome.OutcomeUnknown);
      reply.FailureType.Must().Be(typeof(EncoderFallbackException).FullName!);
   }

   [XF] public void an_unencodable_failure_detail_preserves_uncertainty_about_execution()
   {
      var reply = RoundTrip(TransportResponse.Failure(TransportOutcome.OutcomeUnknown, "failure", IncompleteCharacter));
      reply.Outcome.Must().Be(TransportOutcome.OutcomeUnknown);
      reply.Detail.Must().Contain(nameof(EncoderFallbackException));
   }

   static TransportResponse RoundTrip(TransportResponse response)
   {
      using var bytes = new MemoryStream();
      ExchangeFraming.EncodeResponse(response).Write(bytes, 19);
      bytes.Position = 0;
      var (id, reply) = ExchangeFraming.ReadResponse(bytes);
      id.Must().Be(19UL);
      return reply;
   }
}
