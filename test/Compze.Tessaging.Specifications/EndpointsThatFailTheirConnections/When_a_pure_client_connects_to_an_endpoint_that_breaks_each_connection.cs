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

///<summary>A pure client (<see cref="TypermediaClient"/>) connects to an <see cref="IConnectionFailingEndpoint"/> that<br/>
/// breaks each connection (<see cref="ConnectionFailure.ImmediateDisconnect"/>), on the current test's transport: it sees<br/>
/// what it sees when an endpoint's process ends as the client connects.</summary>
public abstract class When_a_pure_client_connects_to_an_endpoint_that_breaks_each_connection : UniversalTestBase
{
   static readonly TimeSpan ConnectionTimeout = TimeSpan.FromSeconds(30);

   readonly TypermediaClient _client = MatrixTypermediaClient.Build(registrar => registrar.RequireTessagingSpecificationTypeMappings());
   private protected IConnectionFailingEndpoint Endpoint { get; private set; } = null!;
   private protected Exception ConnectionFailureException { get; private set; } = null!;

   ///<summary>What the endpoint does as each client connects, before it breaks the connection.</summary>
   private protected abstract void OnClientConnected();

   ///<summary>Whatever the specification observes as the connect fails, before it asserts on it.</summary>
   private protected virtual void OnConnectionFailed() {}

   protected override async Task InitializeAsyncInternal()
   {
      Endpoint = MatrixConnectionFailingEndpoint.StartListening(ConnectionFailure.ImmediateDisconnect, onClientConnected: OnClientConnected);
      ConnectionFailureException = (await InvokingAsync(() => _client.ConnectAsync(Endpoint.Address).WaitAsync(ConnectionTimeout)).Must().ThrowAsync<Exception>()).Which;
      OnConnectionFailed();
   }

   protected override async Task DisposeAsyncInternal()
   {
      await _client.DisposeAsync();
      await Endpoint.DisposeAsync();
   }

   public class whose_onClientConnected_takes_a_while : When_a_pure_client_connects_to_an_endpoint_that_breaks_each_connection
   {
      ///<summary>Long enough that, were a connection broken while its <c>onClientConnected</c> still ran, the connect would<br/>
      /// fail before it returned.</summary>
      static readonly TimeSpan CallbackDuration = TimeSpan.FromMilliseconds(100);

      int _callbacksStarted;
      int _callbacksCompleted;
      int _callbacksStartedAtFailure;
      int _callbacksCompletedAtFailure;

      private protected override void OnClientConnected()
      {
         Interlocked.Increment(ref _callbacksStarted);
         Thread.Sleep(CallbackDuration);
         Interlocked.Increment(ref _callbacksCompleted);
      }

      private protected override void OnConnectionFailed()
      {
         _callbacksStartedAtFailure = Volatile.Read(ref _callbacksStarted);
         _callbacksCompletedAtFailure = Volatile.Read(ref _callbacksCompleted);
      }

      [PCT] public void the_connect_fails_with_TessageNotExecutedException() => ConnectionFailureException.GetType().Must().Be(typeof(TessageNotExecutedException));

      [PCT] public void onClientConnected_had_run_and_returned_for_each_connection_when_the_connect_failed() =>
         new { Began = _callbacksStartedAtFailure, Returned = _callbacksCompletedAtFailure }.Must().Satisfy(it => it.Began >= 1 && it.Returned == it.Began);
   }

   public class whose_onClientConnected_throws : When_a_pure_client_connects_to_an_endpoint_that_breaks_each_connection
   {
      readonly InvalidOperationException _callbackException = new("What the endpoint's onClientConnected threw.");
      AggregateException _endpointDisposalException = null!;

      private protected override void OnClientConnected() => throw _callbackException;

      protected override async Task InitializeAsyncInternal()
      {
         await base.InitializeAsyncInternal();
         _endpointDisposalException = (await InvokingAsync(() => Endpoint.DisposeAsync().AsTask()).Must().ThrowAsync<AggregateException>()).Which;
      }

      [PCT] public void the_connect_fails_with_TessageNotExecutedException() => ConnectionFailureException.GetType().Must().Be(typeof(TessageNotExecutedException));

      [PCT] public void disposing_the_endpoint_throws_what_onClientConnected_threw() =>
         _endpointDisposalException.InnerExceptions.Must().Satisfy(it => it.Contains(_callbackException));
   }
}
