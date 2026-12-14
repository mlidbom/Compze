using Compze.Must;
using Compze.Tests.Infrastructure.XUnit;
using Compze.Tests.Infrastructure.Matrix;

#pragma warning disable IDE1006 //Reviewed OK: Test Naming Styles

namespace Compze.Tessaging.Specifications.FramedConnections;

///<summary>An endpoint reads a client's preface before it says anything. A client that speaks another version of the wire<br/>
/// it answers with its own preface, which names the version it speaks, so that the client can tell its caller which<br/>
/// version each of the two speaks. A connection of its own version whose introduction it cannot serve it closes without<br/>
/// answering.</summary>
public abstract class When_a_client_introduces_a_connection_that_an_endpoint_cannot_serve : GreeterEndpointSpecification
{
   HandPlayedClientConnection _connection = null!;

   ///<summary>What the client says first: its preface, and what it says after it.</summary>
   protected abstract ReadOnlyMemory<byte> TheClientsFirstWords { get; }

   protected override async Task InitializeAsyncInternal()
   {
      await base.InitializeAsyncInternal();
      _connection = await HandPlayedClientConnection.OpenToAsync(EndpointAddress, Patience);
      await _connection.Stream.WriteAsync(TheClientsFirstWords, Patience);
   }

   protected override async Task DisposeAsyncInternal()
   {
      if(_connection != null) await _connection.DisposeAsync();
      await base.DisposeAsyncInternal();
   }

   async Task<int> BytesTheEndpointSaidBeforeItClosedTheConnectionAsync() => await _connection.BytesReadUntilTheEndpointClosedItAsync(Patience);
   async Task<byte[]> ThePrefaceTheEndpointAnswersWithAsync() => await _connection.ReadPrefaceAsync(Patience);

   public class with_the_preface_of_an_earlier_version_of_the_wire : When_a_client_introduces_a_connection_that_an_endpoint_cannot_serve
   {
      protected override ReadOnlyMemory<byte> TheClientsFirstWords => FramedConnectionWire.PrefaceOfVersion(2);

      [PCT] public async Task the_endpoint_answers_with_the_preface_of_its_own_version() => (await ThePrefaceTheEndpointAnswersWithAsync()).Must().SequenceEqual(FramedConnectionWire.Preface);
   }

   public class with_the_preface_of_a_later_version_of_the_wire_and_an_introduction_as_that_version_might_have_it : When_a_client_introduces_a_connection_that_an_endpoint_cannot_serve
   {
      const int LengthOfAnIntroductionTheEndpointKnowsNothingOf = 40;

      protected override ReadOnlyMemory<byte> TheClientsFirstWords => (byte[])[.. FramedConnectionWire.PrefaceOfVersion(SimulatedEndpointOfALaterProtocolVersion.VersionItSpeaks), .. new byte[LengthOfAnIntroductionTheEndpointKnowsNothingOf]];

      [PCT] public async Task the_endpoint_answers_with_the_preface_of_its_own_version() => (await ThePrefaceTheEndpointAnswersWithAsync()).Must().SequenceEqual(FramedConnectionWire.Preface);
   }

   public class as_connection_number_zero : When_a_client_introduces_a_connection_that_an_endpoint_cannot_serve
   {
      protected override ReadOnlyMemory<byte> TheClientsFirstWords => (byte[])[.. FramedConnectionWire.Preface, .. FramedConnectionWire.Introduction(Guid.NewGuid(), connectionNumber: 0)];

      [PCT] public async Task the_endpoint_closes_the_connection_without_answering() => (await BytesTheEndpointSaidBeforeItClosedTheConnectionAsync()).Must().Be(0);
   }
}
