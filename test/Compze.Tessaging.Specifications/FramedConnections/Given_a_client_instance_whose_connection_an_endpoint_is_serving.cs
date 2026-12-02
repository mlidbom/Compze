using Compze.Must;
using Compze.Tests.Infrastructure.XUnit;

#pragma warning disable IDE1006 //Reviewed OK: Test Naming Styles

namespace Compze.Tessaging.Specifications.FramedConnections;

///<summary>A client instance numbers the connections it opens, and an endpoint serves the highest-numbered one: a<br/>
/// connection with a higher number says that the client has given the older one up, whether or not the endpoint has<br/>
/// heard that it closed. A connection with a number that is not higher is one the client gave up before it opened<br/>
/// the one being served, however late it arrives.</summary>
///<remarks>The client is played by hand, and keeps both its connections open: over TCP an endpoint can go on holding a<br/>
/// connection whose client has closed it, whenever the close could not reach the endpoint's machine.</remarks>
public abstract class Given_a_client_instance_whose_connection_an_endpoint_is_serving : GreeterEndpointSpecification
{
   const ulong NumberOfTheConnectionBeingServed = 5;

   readonly Guid _clientInstance = Guid.NewGuid();
   readonly ulong _numberOfTheNewConnection;
   HandPlayedClientConnection _connectionBeingServed = null!;
   HandPlayedClientConnection _newConnection = null!;

   protected Given_a_client_instance_whose_connection_an_endpoint_is_serving(ulong numberOfTheNewConnection) => _numberOfTheNewConnection = numberOfTheNewConnection;

   protected override async Task InitializeAsyncInternal()
   {
      await base.InitializeAsyncInternal();
      _connectionBeingServed = await HandPlayedClientConnection.OpenToAsync(EndpointAddress, Patience);
      await _connectionBeingServed.IntroduceAndBeAcceptedAsync(_clientInstance, NumberOfTheConnectionBeingServed, Patience);
      _newConnection = await HandPlayedClientConnection.OpenToAsync(EndpointAddress, Patience);
      await _newConnection.IntroduceAsync(_clientInstance, _numberOfTheNewConnection, Patience);
   }

   protected override async Task DisposeAsyncInternal()
   {
      if(_newConnection != null) await _newConnection.DisposeAsync();
      if(_connectionBeingServed != null) await _connectionBeingServed.DisposeAsync();
      await base.DisposeAsyncInternal();
   }

   async Task<int> BytesTheEndpointSaidOnTheOldConnectionBeforeItClosedItAsync() => await _connectionBeingServed.BytesReadUntilTheEndpointClosedItAsync(Patience);
   async Task<int> BytesTheEndpointSaidOnTheNewConnectionBeforeItClosedItAsync() => await _newConnection.BytesReadUntilTheEndpointClosedItAsync(Patience);

   async Task<(ulong Id, byte Outcome)> OutcomeOfATuerySentOnTheNewConnectionOnceItIsAcceptedAsync()
   {
      await _newConnection.ReadAcceptanceAsync(Patience);
      return await OutcomeOfATuerySentOnAsync(_newConnection);
   }

   async Task<(ulong Id, byte Outcome)> OutcomeOfATuerySentOnTheOldConnectionOnceTheNewOneIsClosedAsync()
   {
      await _newConnection.BytesReadUntilTheEndpointClosedItAsync(Patience);
      return await OutcomeOfATuerySentOnAsync(_connectionBeingServed);
   }

   public class when_it_introduces_a_connection_with_a_higher_number() : Given_a_client_instance_whose_connection_an_endpoint_is_serving(NumberOfTheConnectionBeingServed + 1)
   {
      [PCT] public async Task the_endpoint_accepts_the_new_connection_while_the_old_one_is_still_open() => await _newConnection.ReadAcceptanceAsync(Patience);
      [PCT] public async Task the_endpoint_closes_the_old_connection_without_another_word() => (await BytesTheEndpointSaidOnTheOldConnectionBeforeItClosedItAsync()).Must().Be(0);
      [PCT] public async Task the_endpoint_answers_a_tuery_sent_on_the_new_connection() => (await OutcomeOfATuerySentOnTheNewConnectionOnceItIsAcceptedAsync()).Must().Be((1UL, FramedConnectionWire.Success));
   }

   public class when_it_introduces_two_connections_with_higher_numbers_one_right_after_the_other() : Given_a_client_instance_whose_connection_an_endpoint_is_serving(NumberOfTheConnectionBeingServed + 1)
   {
      HandPlayedClientConnection _newestConnection = null!;

      protected override async Task InitializeAsyncInternal()
      {
         await base.InitializeAsyncInternal();
         _newestConnection = await HandPlayedClientConnection.OpenToAsync(EndpointAddress, Patience);
         await _newestConnection.IntroduceAsync(_clientInstance, NumberOfTheConnectionBeingServed + 2, Patience);
      }

      protected override async Task DisposeAsyncInternal()
      {
         if(_newestConnection != null) await _newestConnection.DisposeAsync();
         await base.DisposeAsyncInternal();
      }

      [PCT] public async Task the_endpoint_accepts_the_connection_with_the_highest_number() => await _newestConnection.ReadAcceptanceAsync(Patience);

      //The endpoint may have accepted the connection between the two before the newest one superseded it, or not yet.
      [PCT] public async Task the_endpoint_closes_the_connection_with_the_number_between_having_said_at_most_its_acceptance() =>
         (await BytesTheEndpointSaidOnTheNewConnectionBeforeItClosedItAsync()).Must().Satisfy(it => it == 0 || it == FramedConnectionWire.Preface.Length + sizeof(ushort));

      [PCT] public async Task the_endpoint_closes_the_old_connection_without_another_word() => (await BytesTheEndpointSaidOnTheOldConnectionBeforeItClosedItAsync()).Must().Be(0);
   }

   public class when_it_introduces_a_connection_with_a_lower_number() : Given_a_client_instance_whose_connection_an_endpoint_is_serving(NumberOfTheConnectionBeingServed - 1)
   {
      [PCT] public async Task the_endpoint_closes_the_new_connection_without_accepting_it() => (await BytesTheEndpointSaidOnTheNewConnectionBeforeItClosedItAsync()).Must().Be(0);
      [PCT] public async Task the_endpoint_still_answers_a_tuery_sent_on_the_old_connection() => (await OutcomeOfATuerySentOnTheOldConnectionOnceTheNewOneIsClosedAsync()).Must().Be((1UL, FramedConnectionWire.Success));
   }

   public class when_it_introduces_a_connection_with_the_same_number() : Given_a_client_instance_whose_connection_an_endpoint_is_serving(NumberOfTheConnectionBeingServed)
   {
      [PCT] public async Task the_endpoint_closes_the_new_connection_without_accepting_it() => (await BytesTheEndpointSaidOnTheNewConnectionBeforeItClosedItAsync()).Must().Be(0);
      [PCT] public async Task the_endpoint_still_answers_a_tuery_sent_on_the_old_connection() => (await OutcomeOfATuerySentOnTheOldConnectionOnceTheNewOneIsClosedAsync()).Must().Be((1UL, FramedConnectionWire.Success));
   }
}
