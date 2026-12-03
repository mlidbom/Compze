using System.Text.Json;
using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.Tessaging.Endpoints;
using Compze.Tessaging.Endpoints.BestEffort;
using Compze.Tessaging.Endpoints.Discovery;
using Compze.Tessaging.Hosting.Testing;
using Compze.Tessaging.Specifications.Typermedia;
using Compze.Tessaging.Typermedia;
using Compze.Tests.Infrastructure;
using Compze.Tests.Infrastructure.Matrix;
using Compze.TypeIdentifiers;

namespace Compze.Tessaging.Specifications.FramedConnections;

///<summary>A running endpoint that answers each <see cref="GreetingTuery"/> with the name it carries, for specifications<br/>
/// that play a client of it by hand. They are skipped when the current test's transport is not a framed-connection<br/>
/// transport: there is no connection to play.</summary>
public abstract class GreeterEndpointSpecification : UniversalTestBase
{
   readonly TestingEndpointHost _host = CurrentTestsEndpointHost.Create();
   readonly CancellationTokenSource _patience = new(TimeSpan.FromSeconds(15));
   BestEffortEndpoint _endpoint = null!;
   string _greetingTueryTypeId = null!;

   ///<summary>Cancelled once the specification has run for 15 seconds: what it waits for on the wire has not come.</summary>
   protected CancellationToken Patience => _patience.Token;

   ///<summary>Where the endpoint listens.</summary>
   protected EndpointAddress EndpointAddress => _endpoint.Address!;

   protected override async Task InitializeAsyncInternal()
   {
      Xunit.Assert.SkipUnless(FramedConnectionWire.IsSpokenByTheCurrentTestsTransport, "Plays a client of a framed-connection transport by hand.");
      _endpoint = _host.RegisterEndpoint(new Greeter());
      await _host.StartAsync();
      _greetingTueryTypeId = _endpoint.ServiceLocator.Resolve<ITypeMap>().GetId(typeof(GreetingTuery)).CanonicalString;
   }

   protected override async Task DisposeAsyncInternal()
   {
      await _host.DisposeAsync();
      _patience.Dispose();
   }

   ///<summary>Sends a <see cref="GreetingTuery"/> as exchange 1 of <paramref name="connection"/>, and answers the id and<br/>
   /// the outcome of the response the endpoint sends back.</summary>
   private protected async Task<(ulong Id, byte Outcome)> OutcomeOfATuerySentOnAsync(HandPlayedClientConnection connection)
   {
      var tuery = JsonSerializer.Serialize(new GreetingTuery { Name = "anyone" });
      await connection.Stream.WriteAsync(FramedConnectionWire.TueryFrame(exchangeId: 1, _greetingTueryTypeId, nameof(GreetingTuery), tuery), Patience);
      return await connection.ReadOutcomeAsync(Patience);
   }

   sealed class Greeter : BestEffortEndpointDeclaration<Greeter>, IEndpointIdentity
   {
      public static string Name => nameof(Greeter);
      public static EndpointId Id { get; } = new(Guid.Parse("5b0f7d0e-2c43-4c1a-9a57-3f1d6e8b4a92"));

      protected override void RegisterComponents(IComponentRegistrar registrar) => registrar.RequireTessagingSpecificationTypeMappings();

      protected override void RegisterTueryHandlers(ITueryHandlerRegistrar handle) =>
         handle.ForTuery<GreetingTuery, Greeting>((tuery, _) => Task.FromResult(new Greeting { Message = tuery.Name }));
   }
}
