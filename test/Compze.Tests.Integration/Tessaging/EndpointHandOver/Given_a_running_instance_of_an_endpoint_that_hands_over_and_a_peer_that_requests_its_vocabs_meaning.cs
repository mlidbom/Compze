using Compze.Abstractions;
using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.Internals.Testing;
using Compze.Must;
using Compze.Tessaging.Endpoints;
using Compze.Tessaging.Endpoints.BestEffort;
using Compze.Tessaging.Typermedia;
using Compze.Tests.Infrastructure;
using Compze.Tests.Infrastructure.Hosting;
using Compze.Tests.Infrastructure.Matrix;
using Compze.Tests.Infrastructure.XUnit;
using Compze.Tests.Integration.Hosting;
using Compze.Threading;
using Compze.Threading.Testing;

#pragma warning disable IDE1006 //Reviewed OK: Test Naming Styles

namespace Compze.Tests.Integration.Tessaging.EndpointHandOver;

///<summary>An instance of an exactly-once endpoint that hands over between processes, and stores a vocab in its memory image state store, runs,<br/>
/// and has added the vocab, with the meaning "to eat". It takes part in a registry of the specification's own, through which a peer, a<br/>
/// best-effort endpoint (<see cref="VocabReader"/>), discovers it, and can request the vocab's meaning (<see cref="VocabMeaningTuery"/>).<br/>
/// A second instance of the endpoint, which hands over too and takes part in no registry, is built.</summary>
public abstract class Given_a_running_instance_of_an_endpoint_that_hands_over_and_a_peer_that_requests_its_vocabs_meaning : UniversalTestBase
{
   readonly IDependencyInjectionContainer _root;
   readonly TemporaryEndpointRegistry _registry = new();
   readonly EntityId _vocabId = new(Guid.NewGuid());
   readonly BestEffortEndpoint _peer;

   private protected VocabEndpointInstance First { get; }
   private protected VocabEndpointInstance Second { get; }

   protected Given_a_running_instance_of_an_endpoint_that_hands_over_and_a_peer_that_requests_its_vocabs_meaning()
   {
      var builder = TestEnv.DIContainer.CreateTestingContainerBuilder();
      builder.Registrar.RegisterMatrixDbPoolIfNeeded();
      _root = builder.Build();
      First = new VocabEndpointInstance(_root, _vocabId, WaitTimeout.Seconds(30), registry: _registry.Registry);
      Second = new VocabEndpointInstance(_root, _vocabId, WaitTimeout.Seconds(30));
      _peer = new VocabReader().Build(_root.CreateCloneContainerBuilder(), MatrixBestEffortEnvironment.WithDiscovery(_registry.Registry));
   }

   protected override async Task InitializeAsyncInternal()
   {
      await First.Endpoint.StartAsync();
      First.AddVocab(_vocabId, "taberu");
      First.ChangeMeaning(_vocabId, "to eat", onPrepare: () => {});
      await _peer.StartAsync();
      await _peer.AwaitReadinessAsync(ReadinessTypes.From(typeof(VocabMeaningTuery)));
   }

   ///<summary>Requests the vocab's meaning from the peer with a ten-second deadline.</summary>
   private protected async Task<string> GetVocabMeaningFromPeerAsync() =>
      (await _peer.ServiceLocator.Resolve<IRemotableTypermediaNavigator>().GetAsync(new VocabMeaningTuery(), deadline: RemoteCallDeadline.Seconds(10))).Meaning;

   protected override async Task DisposeAsyncInternal()
   {
      await _peer.DisposeAsync();
      await Second.DisposeAsync();
      await First.DisposeAsync();
      await _root.DisposeAsync();
      _registry.Dispose();
   }

   ///<summary>The first's handover request callback waits at a gate, held closed until the peer has requested the vocab's meaning.<br/>
   /// The second instance then starts, and requests handover from the first.</summary>
   public class when_the_second_starts_and_the_peer_requests_the_meaning_from_the_first_while_the_firsts_handover_request_callback_is_held : Given_a_running_instance_of_an_endpoint_that_hands_over_and_a_peer_that_requests_its_vocabs_meaning
   {
      readonly IThreadGate _firstHandoverGate = IThreadGate.NewClosed(WaitTimeout.Seconds(30), "the first's handover request callback");
      string _returnedMeaning = "";

      public when_the_second_starts_and_the_peer_requests_the_meaning_from_the_first_while_the_firsts_handover_request_callback_is_held() =>
         First.HandoverRequestCallback = cancellationToken => _firstHandoverGate.AwaitPassThroughAsync(cancellationToken);

      protected override async Task InitializeAsyncInternal()
      {
         await base.InitializeAsyncInternal();
         Task starting = Task.CompletedTask;
         try
         {
            starting = Second.Endpoint.StartAsync();
            await _firstHandoverGate.AwaitQueueLengthEqualToAsync(1);
            _returnedMeaning = await GetVocabMeaningFromPeerAsync();
         }
         finally
         {
            _firstHandoverGate.Open();
            await starting;
         }
      }

      [PCT] public void the_first_returns_the_meaning_while_its_handover_request_callback_runs() => _returnedMeaning.Must().Be("to eat");

      [PCT] public void the_second_runs() => Second.Endpoint.IsRunning.Must().BeTrue();
   }
}
