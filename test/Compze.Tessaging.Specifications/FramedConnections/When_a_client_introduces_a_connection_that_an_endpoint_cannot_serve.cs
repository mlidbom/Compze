using Compze.Must;
using Compze.Tests.Infrastructure.XUnit;

#pragma warning disable IDE1006 //Reviewed OK: Test Naming Styles

namespace Compze.Tessaging.Specifications.FramedConnections;

///<summary>An endpoint reads a client's preface and introduction before it says anything, and closes a connection whose<br/>
/// first words it cannot serve without answering it.</summary>
public abstract class When_a_client_introduces_a_connection_that_an_endpoint_cannot_serve : GreeterEndpointSpecification
{
   HandPlayedClientConnection _connection = null!;

   ///<summary>What the client says first: its preface, and its introduction when the endpoint gets as far as reading it.</summary>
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

   public class with_the_preface_of_version_2_of_the_wire : When_a_client_introduces_a_connection_that_an_endpoint_cannot_serve
   {
      //The preface alone: the endpoint closes the connection at its last byte, and a pipe fails a write whose bytes are not all read.
      protected override ReadOnlyMemory<byte> TheClientsFirstWords => (byte[])[(byte)'C', (byte)'P', (byte)'Z', (byte)'E', 2];

      [PCT] public async Task the_endpoint_closes_the_connection_without_answering() => (await BytesTheEndpointSaidBeforeItClosedTheConnectionAsync()).Must().Be(0);
   }

   public class as_connection_number_zero : When_a_client_introduces_a_connection_that_an_endpoint_cannot_serve
   {
      protected override ReadOnlyMemory<byte> TheClientsFirstWords => (byte[])[.. FramedConnectionWire.Preface, .. FramedConnectionWire.Introduction(Guid.NewGuid(), connectionNumber: 0)];

      [PCT] public async Task the_endpoint_closes_the_connection_without_answering() => (await BytesTheEndpointSaidBeforeItClosedTheConnectionAsync()).Must().Be(0);
   }
}
