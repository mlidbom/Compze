using Compze.Must;
using Compze.Tessaging.Specifications.Typermedia;
using Compze.Tessaging.Typermedia.Client;
using Compze.Tests.Infrastructure.Matrix;
using Compze.Tests.Infrastructure.XUnit;

#pragma warning disable IDE1006 //Reviewed OK: Test Naming Styles

namespace Compze.Tessaging.Specifications.FramedConnections;

///<summary>Many clients, each of its own, connect to one endpoint at the same moment, and then each sends it a tuery of its<br/>
/// own. Each client opens a connection of its own, so the endpoint accepts a burst of connections at once.</summary>
public class When_many_clients_connect_to_an_endpoint_at_the_same_moment : GreeterEndpointSpecification
{
   const int NumberOfClients = 32;

   readonly string[] _namesTheClientsSend = [..Enumerable.Range(1, NumberOfClients).Select(client => $"client-{client}")];
   TypermediaClient[] _clients = [];
   string[] _greetingsTheClientsReceive = [];

   protected override async Task InitializeAsyncInternal()
   {
      await base.InitializeAsyncInternal();
      _clients = [..Enumerable.Range(0, NumberOfClients).Select(_ => CurrentTestsTypermediaClient.Build(registrar => registrar.RequireTessagingSpecificationTypeMappings()))];

      await Task.WhenAll(_clients.Select(client => client.ConnectAsync(EndpointAddress, Patience)));
      var greetings = await Task.WhenAll(_clients.Select((client, index) => client.Navigator.GetAsync(new GreetingTuery { Name = _namesTheClientsSend[index] }))).WaitAsync(Patience);
      _greetingsTheClientsReceive = [..greetings.Select(greeting => greeting.Message)];
   }

   protected override async Task DisposeAsyncInternal()
   {
      foreach(var client in _clients) await client.DisposeAsync();
      await base.DisposeAsyncInternal();
   }

   [PCT] public void every_client_receives_the_answer_to_its_own_tuery() => _greetingsTheClientsReceive.Must().SequenceEqual(_namesTheClientsSend);
}
