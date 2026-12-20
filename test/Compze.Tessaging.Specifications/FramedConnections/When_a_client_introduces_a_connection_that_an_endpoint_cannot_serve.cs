using Compze.Must;
using Compze.Tests.Infrastructure.XUnit;
using Compze.Tests.Infrastructure.Matrix;

#pragma warning disable IDE1006 //Reviewed OK: Test Naming Styles

namespace Compze.Tessaging.Specifications.FramedConnections;

///<summary>A client using a different protocol version receives the endpoint's preface so it can report both<br/>
/// versions. A client using the same version but sending an invalid introduction receives no response.</summary>
public abstract class When_a_client_introduces_a_connection_that_an_endpoint_cannot_serve : GreeterEndpointSpecification
{
   TestClientConnection _connection = null!;

   ///<summary>What the client says first: its preface, and what it says after it.</summary>
   protected abstract ReadOnlyMemory<byte> ClientHandshake { get; }

   protected override async Task InitializeAsyncInternal()
   {
      await base.InitializeAsyncInternal();
      _connection = await TestClientConnection.OpenAsync(EndpointAddress, TimeoutToken);
      await _connection.Stream.WriteAsync(ClientHandshake, TimeoutToken);
   }

   protected override async Task DisposeAsyncInternal()
   {
      if(_connection != null) await _connection.DisposeAsync();
      await base.DisposeAsyncInternal();
   }

   async Task<int> CountBytesUntilDisconnectAsync() => await _connection.CountBytesUntilDisconnectAsync(TimeoutToken);
   async Task<byte[]> ReadEndpointPrefaceAsync() => await _connection.ReadPrefaceAsync(TimeoutToken);

   public class with_the_preface_of_an_earlier_version_of_the_wire : When_a_client_introduces_a_connection_that_an_endpoint_cannot_serve
   {
      protected override ReadOnlyMemory<byte> ClientHandshake => FramedConnectionWire.CreatePreface(2);

      [PCT] public async Task the_endpoint_responds_with_the_preface_of_its_own_version() => (await ReadEndpointPrefaceAsync()).Must().SequenceEqual(FramedConnectionWire.Preface);
   }

   public class with_the_preface_of_a_later_version_of_the_wire_and_an_introduction_as_that_version_might_have_it : When_a_client_introduces_a_connection_that_an_endpoint_cannot_serve
   {
      const int UnknownIntroductionLength = 40;

      protected override ReadOnlyMemory<byte> ClientHandshake => (byte[])[.. FramedConnectionWire.CreatePreface(SimulatedEndpointOfALaterProtocolVersion.VersionItSpeaks), .. new byte[UnknownIntroductionLength]];

      [PCT] public async Task the_endpoint_responds_with_the_preface_of_its_own_version() => (await ReadEndpointPrefaceAsync()).Must().SequenceEqual(FramedConnectionWire.Preface);
   }

   public class as_connection_number_zero : When_a_client_introduces_a_connection_that_an_endpoint_cannot_serve
   {
      protected override ReadOnlyMemory<byte> ClientHandshake => (byte[])[.. FramedConnectionWire.Preface, .. FramedConnectionWire.EncodeIntroduction(Guid.NewGuid(), connectionNumber: 0)];

      [PCT] public async Task the_endpoint_closes_the_connection_without_responding() => (await CountBytesUntilDisconnectAsync()).Must().Be(0);
   }
}
