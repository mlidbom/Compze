using Compze.Must;
using Compze.Tests.Infrastructure.XUnit;

#pragma warning disable IDE1006 //Reviewed OK: Test Naming Styles

namespace Compze.Tessaging.Specifications.FramedConnections;

///<summary>A client instance numbers the connections it opens, and an endpoint serves the highest-numbered one: a<br/>
/// connection with a higher number says that the client has given the older one up, whether or not the endpoint has<br/>
/// heard that it closed. A connection with a number that is not higher is one the client gave up before it opened<br/>
/// the one being served, however late it arrives.</summary>
///<remarks>The client is played by hand, and holds both connections open: over TCP an endpoint can go on holding a<br/>
/// connection whose client has closed it, whenever the close could not reach the endpoint's machine.</remarks>
public abstract class Given_a_client_instance_whose_connection_an_endpoint_is_serving : GreeterEndpointSpecification
{
   const ulong OriginalConnectionNumber = 5;

   readonly Guid _clientInstance = Guid.NewGuid();
   readonly ulong _newConnectionNumber;
   TestClientConnection _originalConnection = null!;
   TestClientConnection _newConnection = null!;

   protected Given_a_client_instance_whose_connection_an_endpoint_is_serving(ulong numberOfTheNewConnection) => _newConnectionNumber = numberOfTheNewConnection;

   protected override async Task InitializeAsyncInternal()
   {
      await base.InitializeAsyncInternal();
      _originalConnection = await TestClientConnection.OpenAsync(EndpointAddress, TimeoutToken);
      await _originalConnection.IntroduceAndAwaitAcceptanceAsync(_clientInstance, OriginalConnectionNumber, TimeoutToken);
      _newConnection = await TestClientConnection.OpenAsync(EndpointAddress, TimeoutToken);
      await _newConnection.IntroduceAsync(_clientInstance, _newConnectionNumber, TimeoutToken);
   }

   protected override async Task DisposeAsyncInternal()
   {
      if(_newConnection != null) await _newConnection.DisposeAsync();
      if(_originalConnection != null) await _originalConnection.DisposeAsync();
      await base.DisposeAsyncInternal();
   }

   async Task<int> CountBytesUntilOriginalConnectionClosesAsync() => await _originalConnection.CountBytesUntilDisconnectAsync(TimeoutToken);
   async Task<int> CountBytesUntilNewConnectionClosesAsync() => await _newConnection.CountBytesUntilDisconnectAsync(TimeoutToken);

   async Task<(ulong Id, byte Outcome)> QueryNewConnectionAfterAcceptanceAsync()
   {
      await _newConnection.ReadAcceptanceAsync(TimeoutToken);
      return await SendTueryAndReadOutcomeAsync(_newConnection);
   }

   async Task<(ulong Id, byte Outcome)> QueryOriginalConnectionAfterNewConnectionClosesAsync()
   {
      await _newConnection.CountBytesUntilDisconnectAsync(TimeoutToken);
      return await SendTueryAndReadOutcomeAsync(_originalConnection);
   }

   public class when_it_introduces_a_connection_with_a_higher_number() : Given_a_client_instance_whose_connection_an_endpoint_is_serving(OriginalConnectionNumber + 1)
   {
      [PCT] public async Task the_endpoint_accepts_the_new_connection_while_the_old_one_is_still_open() => await _newConnection.ReadAcceptanceAsync(TimeoutToken);
      [PCT] public async Task the_endpoint_closes_the_old_connection_without_another_word() => (await CountBytesUntilOriginalConnectionClosesAsync()).Must().Be(0);
      [PCT] public async Task the_endpoint_responds_to_a_tuery_sent_on_the_new_connection() => (await QueryNewConnectionAfterAcceptanceAsync()).Must().Be((1UL, FramedConnectionWire.Success));
   }

   public class when_it_introduces_two_connections_with_higher_numbers_one_right_after_the_other() : Given_a_client_instance_whose_connection_an_endpoint_is_serving(OriginalConnectionNumber + 1)
   {
      TestClientConnection _newestConnection = null!;

      protected override async Task InitializeAsyncInternal()
      {
         await base.InitializeAsyncInternal();
         _newestConnection = await TestClientConnection.OpenAsync(EndpointAddress, TimeoutToken);
         await _newestConnection.IntroduceAsync(_clientInstance, OriginalConnectionNumber + 2, TimeoutToken);
      }

      protected override async Task DisposeAsyncInternal()
      {
         if(_newestConnection != null) await _newestConnection.DisposeAsync();
         await base.DisposeAsyncInternal();
      }

      [PCT] public async Task the_endpoint_accepts_the_connection_with_the_highest_number() => await _newestConnection.ReadAcceptanceAsync(TimeoutToken);

      //The endpoint may have accepted the connection between the two before the newest one superseded it, or not yet.
      [PCT] public async Task the_endpoint_closes_the_connection_with_the_number_between_having_said_at_most_its_acceptance() =>
         (await CountBytesUntilNewConnectionClosesAsync()).Must().Satisfy(it => it == 0 || it == FramedConnectionWire.Preface.Length + sizeof(ushort));

      [PCT] public async Task the_endpoint_closes_the_old_connection_without_another_word() => (await CountBytesUntilOriginalConnectionClosesAsync()).Must().Be(0);
   }

   public class when_it_introduces_a_connection_with_a_lower_number() : Given_a_client_instance_whose_connection_an_endpoint_is_serving(OriginalConnectionNumber - 1)
   {
      [PCT] public async Task the_endpoint_closes_the_new_connection_without_accepting_it() => (await CountBytesUntilNewConnectionClosesAsync()).Must().Be(0);
      [PCT] public async Task the_endpoint_still_responds_to_a_tuery_sent_on_the_old_connection() => (await QueryOriginalConnectionAfterNewConnectionClosesAsync()).Must().Be((1UL, FramedConnectionWire.Success));
   }

   public class when_it_introduces_a_connection_with_the_same_number() : Given_a_client_instance_whose_connection_an_endpoint_is_serving(OriginalConnectionNumber)
   {
      [PCT] public async Task the_endpoint_closes_the_new_connection_without_accepting_it() => (await CountBytesUntilNewConnectionClosesAsync()).Must().Be(0);
      [PCT] public async Task the_endpoint_still_responds_to_a_tuery_sent_on_the_old_connection() => (await QueryOriginalConnectionAfterNewConnectionClosesAsync()).Must().Be((1UL, FramedConnectionWire.Success));
   }
}
