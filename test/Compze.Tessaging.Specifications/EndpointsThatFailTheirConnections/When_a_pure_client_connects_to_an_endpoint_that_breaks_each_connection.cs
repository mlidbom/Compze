using Compze.Must;
using Compze.Tessaging.Hosting.Testing;
using Compze.Tessaging.Typermedia;
using Compze.Tessaging.Typermedia.Client;
using Compze.Tests.Infrastructure;
using Compze.Tests.Infrastructure.Matrix;
using Compze.Tests.Infrastructure.XUnit;
using static Compze.Must.MustActions;

#pragma warning disable IDE1006 //Reviewed OK: Test Naming Styles

namespace Compze.Tessaging.Specifications.EndpointsThatFailTheirConnections;

///<summary>A pure client (<see cref="TypermediaClient"/>) connects to an <see cref="IEndpointThatFailsItsConnections"/> that<br/>
/// breaks each connection (<see cref="ConnectionFailure.BreakEachConnection"/>), on the current test's transport: it sees<br/>
/// what it sees when an endpoint's process ends as the client connects.</summary>
public abstract class When_a_pure_client_connects_to_an_endpoint_that_breaks_each_connection : UniversalTestBase
{
   static readonly TimeSpan Patience = TimeSpan.FromSeconds(30);

   readonly TypermediaClient _client = CurrentTestsTypermediaClient.Build(registrar => registrar.RequireTessagingSpecificationTypeMappings());
   private protected IEndpointThatFailsItsConnections Endpoint { get; private set; } = null!;
   private protected Exception FailureOfTheConnect { get; private set; } = null!;

   ///<summary>What the endpoint does as each client connects, before it breaks the connection.</summary>
   private protected abstract void AsEachClientConnects();

   ///<summary>Whatever the specification observes as the connect fails, before it asserts on it.</summary>
   private protected virtual void AsTheConnectFails() {}

   protected override async Task InitializeAsyncInternal()
   {
      Endpoint = CurrentTestsEndpointThatFailsItsConnections.Listening(ConnectionFailure.BreakEachConnection, asEachClientConnects: AsEachClientConnects);
      FailureOfTheConnect = (await InvokingAsync(() => _client.ConnectAsync(Endpoint.Address).WaitAsync(Patience)).Must().ThrowAsync<Exception>()).Which;
      AsTheConnectFails();
   }

   protected override async Task DisposeAsyncInternal()
   {
      await _client.DisposeAsync();
      await Endpoint.DisposeAsync();
   }

   public class whose_asEachClientConnects_takes_a_while : When_a_pure_client_connects_to_an_endpoint_that_breaks_each_connection
   {
      ///<summary>Long enough that, were a connection broken while its <c>asEachClientConnects</c> still ran, the connect would<br/>
      /// fail before it returned.</summary>
      static readonly TimeSpan HowLongItTakes = TimeSpan.FromMilliseconds(100);

      int _timesItBegan;
      int _timesItReturned;
      int _timesItBeganWhenTheConnectFailed;
      int _timesItReturnedWhenTheConnectFailed;

      private protected override void AsEachClientConnects()
      {
         Interlocked.Increment(ref _timesItBegan);
         Thread.Sleep(HowLongItTakes);
         Interlocked.Increment(ref _timesItReturned);
      }

      private protected override void AsTheConnectFails()
      {
         _timesItBeganWhenTheConnectFailed = Volatile.Read(ref _timesItBegan);
         _timesItReturnedWhenTheConnectFailed = Volatile.Read(ref _timesItReturned);
      }

      [PCT] public void the_connect_fails_with_TessageNotExecutedException() => FailureOfTheConnect.GetType().Must().Be(typeof(TessageNotExecutedException));

      [PCT] public void asEachClientConnects_had_run_and_returned_for_each_connection_when_the_connect_failed() =>
         new { Began = _timesItBeganWhenTheConnectFailed, Returned = _timesItReturnedWhenTheConnectFailed }.Must().Satisfy(it => it.Began >= 1 && it.Returned == it.Began);
   }

   public class whose_asEachClientConnects_throws : When_a_pure_client_connects_to_an_endpoint_that_breaks_each_connection
   {
      readonly InvalidOperationException _whatItThrows = new("What the endpoint's asEachClientConnects threw.");
      AggregateException _whatDisposingTheEndpointThrew = null!;

      private protected override void AsEachClientConnects() => throw _whatItThrows;

      protected override async Task InitializeAsyncInternal()
      {
         await base.InitializeAsyncInternal();
         _whatDisposingTheEndpointThrew = (await InvokingAsync(() => Endpoint.DisposeAsync().AsTask()).Must().ThrowAsync<AggregateException>()).Which;
      }

      [PCT] public void the_connect_fails_with_TessageNotExecutedException() => FailureOfTheConnect.GetType().Must().Be(typeof(TessageNotExecutedException));

      [PCT] public void disposing_the_endpoint_throws_what_asEachClientConnects_threw() =>
         _whatDisposingTheEndpointThrew.InnerExceptions.Must().Satisfy(it => it.Contains(_whatItThrows));
   }
}
