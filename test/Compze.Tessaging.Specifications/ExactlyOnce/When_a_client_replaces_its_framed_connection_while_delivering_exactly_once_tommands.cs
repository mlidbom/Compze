using System.Text.Json;
using Compze.DependencyInjection;
using Compze.Must;
using Compze.Tessaging.Endpoints;
using Compze.Tessaging.Specifications.FramedConnections;
using Compze.Tests.Infrastructure.XUnit;
using Compze.Threading;
using Compze.TypeIdentifiers;

#pragma warning disable IDE1006 //Reviewed OK: Test Naming Styles

namespace Compze.Tessaging.Specifications.ExactlyOnce;

///<summary>A sender delivers its exactly-once tommands to a receiver one at a time, in the order of their sequence numbers,<br/>
/// and sends a tommand again until the receiver has acknowledged it. When its connection fails it opens another, with a<br/>
/// higher connection number, which the receiver serves in place of the first. Whatever the receiver had read from the<br/>
/// first connection by then, it handles each tommand once, in order.</summary>
///<remarks>The sender is played by hand, on the wire of the framed-connection transports, and keeps the connection it<br/>
/// replaces open: over TCP a receiver can go on holding a connection whose client has closed it, whenever the close<br/>
/// could not reach the receiver's machine.</remarks>
public abstract class When_a_client_replaces_its_framed_connection_while_delivering_exactly_once_tommands() : ExactlyOnceSenderAndReceiverSpecification(receiversRetryPolicy: null)
{
   const byte ExactlyOnceTommand = 2;
   static readonly WaitTimeout HandlingTimeout = WaitTimeout.Seconds(30);

   readonly CancellationTokenSource _patience = new();
   readonly Guid _clientInstance = Guid.NewGuid();
   readonly EndpointId _theHandPlayedSendersId = new(Guid.NewGuid());
   readonly NumberedExactlyOnceTommand _firstTommand = new(1);
   readonly NumberedExactlyOnceTommand _secondTommand = new(2);
   readonly List<(ulong Id, byte Outcome)> _outcomesOnTheReplacement = [];
   HandPlayedClientConnection _replacedConnection = null!;
   HandPlayedClientConnection _replacement = null!;
   string _tommandTypeId = null!;

   protected CancellationToken Patience => _patience.Token;

   ///<summary>What the client has said of the first tommand on the connection it then replaces.</summary>
   private protected abstract Task SayOfTheFirstTommandOnTheConnectionToBeReplacedAsync(HandPlayedClientConnection connection);

   ///<summary>The whole request frame of the first tommand, sent as exchange 1 of a connection: the first of its sender's<br/>
   /// delivery stream.</summary>
   protected ReadOnlyMemory<byte> FrameOfTheFirstTommand => FrameOf(_firstTommand, exchangeId: 1, sequenceNumber: 1);

   protected override async Task InitializeAsyncInternal()
   {
      Xunit.Assert.SkipUnless(FramedConnectionWire.IsSpokenByTheCurrentTestsTransport, "Plays a client of a framed-connection transport by hand.");
      await StartHostAsync();
      _tommandTypeId = Receiver.ServiceLocator.Resolve<ITypeMap>().GetId(typeof(NumberedExactlyOnceTommand)).CanonicalString;

      _patience.CancelAfter(TimeSpan.FromSeconds(30));
      _replacedConnection = await HandPlayedClientConnection.OpenToAsync(Receiver.Address!, Patience);
      await _replacedConnection.IntroduceAndBeAcceptedAsync(_clientInstance, connectionNumber: 1, Patience);
      await SayOfTheFirstTommandOnTheConnectionToBeReplacedAsync(_replacedConnection);

      _replacement = await HandPlayedClientConnection.OpenToAsync(Receiver.Address!, Patience);
      await _replacement.IntroduceAndBeAcceptedAsync(_clientInstance, connectionNumber: 2, Patience);
      await _replacement.Stream.WriteAsync(FrameOfTheFirstTommand, Patience);
      _outcomesOnTheReplacement.Add(await _replacement.ReadOutcomeAsync(Patience));
      await _replacement.Stream.WriteAsync(FrameOf(_secondTommand, exchangeId: 2, sequenceNumber: 2), Patience);
      _outcomesOnTheReplacement.Add(await _replacement.ReadOutcomeAsync(Patience));

      //The receiver handles its exactly-once tessages in the order it admitted them, so a first tommand admitted twice
      //would have been handled twice before the second.
      await HandledGate.AwaitPassedThroughCountEqualToAsync(2, timeout: HandlingTimeout);
   }

   protected override async Task DisposeAsyncInternal()
   {
      if(_replacement != null) await _replacement.DisposeAsync();
      if(_replacedConnection != null) await _replacedConnection.DisposeAsync();
      await base.DisposeAsyncInternal();
      _patience.Dispose();
   }

   byte[] FrameOf(NumberedExactlyOnceTommand tommand, ulong exchangeId, long sequenceNumber) =>
      FramedConnectionWire.Frame(FramedConnectionWire.RequestFrame, ExactlyOnceTommand, exchangeId, writer =>
      {
         writer.Write((ushort)0);
         FramedConnectionWire.WriteString(writer, tommand.Id.Value.ToString());
         FramedConnectionWire.WriteString(writer, _tommandTypeId);
         FramedConnectionWire.WriteString(writer, nameof(NumberedExactlyOnceTommand));
         FramedConnectionWire.WriteString(writer, JsonSerializer.Serialize(tommand));
         FramedConnectionWire.WriteString(writer, _theHandPlayedSendersId.Value.ToString());
         writer.Write(sequenceNumber);
         writer.Write(sequenceNumber - 1);
      });

   public class after_the_receiver_handled_the_first_tommand_and_the_client_never_read_its_acknowledgement : When_a_client_replaces_its_framed_connection_while_delivering_exactly_once_tommands
   {
      private protected override async Task SayOfTheFirstTommandOnTheConnectionToBeReplacedAsync(HandPlayedClientConnection connection)
      {
         await connection.Stream.WriteAsync(FrameOfTheFirstTommand, Patience);
         await HandledGate.AwaitPassedThroughCountEqualToAsync(1, timeout: HandlingTimeout);
      }

      [PCT] public void the_receiver_acknowledges_the_first_tommand_sent_again_and_then_the_second() =>
         _outcomesOnTheReplacement.Must().SequenceEqual([(1UL, FramedConnectionWire.Success), (2UL, FramedConnectionWire.Success)]);

      [PCT] public void the_receiver_handles_each_tommand_once_in_order() => HandledTommandNumbers.Must().SequenceEqual([1, 2]);
   }

   public class after_the_client_wrote_only_half_of_the_first_tommands_frame : When_a_client_replaces_its_framed_connection_while_delivering_exactly_once_tommands
   {
      private protected override async Task SayOfTheFirstTommandOnTheConnectionToBeReplacedAsync(HandPlayedClientConnection connection) =>
         await connection.Stream.WriteAsync(FrameOfTheFirstTommand[..(FrameOfTheFirstTommand.Length / 2)], Patience);

      [PCT] public void the_receiver_acknowledges_the_first_tommand_and_then_the_second() =>
         _outcomesOnTheReplacement.Must().SequenceEqual([(1UL, FramedConnectionWire.Success), (2UL, FramedConnectionWire.Success)]);

      [PCT] public void the_receiver_handles_each_tommand_once_in_order() => HandledTommandNumbers.Must().SequenceEqual([1, 2]);
   }
}
