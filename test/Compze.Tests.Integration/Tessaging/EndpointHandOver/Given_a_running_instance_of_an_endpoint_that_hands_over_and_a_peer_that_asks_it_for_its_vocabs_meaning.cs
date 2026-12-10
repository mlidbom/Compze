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

///<summary>An instance of an exactly-once endpoint that hands over between processes, and keeps a vocab in its memory image state store, runs,<br/>
/// and has added the vocab, with the meaning "to eat". It takes part in a registry of the specification's own, through which a peer, a<br/>
/// best-effort endpoint (<see cref="VocabReader"/>), discovers it, and can ask it for the vocab's meaning (<see cref="TheMeaningOfTheVocab"/>).<br/>
/// A second instance of the endpoint, which hands over too and takes part in no registry, is built.</summary>
public abstract class Given_a_running_instance_of_an_endpoint_that_hands_over_and_a_peer_that_asks_it_for_its_vocabs_meaning : UniversalTestBase
{
   readonly IDependencyInjectionContainer _root;
   readonly EndpointRegistryInATemporaryDirectory _registry = new();
   readonly EntityId _vocabId = new(Guid.NewGuid());
   readonly BestEffortEndpoint _thePeer;

   private protected VocabKeeperInstance TheFirst { get; }
   private protected VocabKeeperInstance TheSecond { get; }

   protected Given_a_running_instance_of_an_endpoint_that_hands_over_and_a_peer_that_asks_it_for_its_vocabs_meaning()
   {
      var builder = TestEnv.DIContainer.CreateTestingContainerBuilder();
      builder.Registrar.CurrentTestsDbPoolIfNotCloneContainer();
      _root = builder.Build();
      TheFirst = new VocabKeeperInstance(_root, _vocabId, WaitTimeout.Seconds(30), participatesIn: _registry.Registry);
      TheSecond = new VocabKeeperInstance(_root, _vocabId, WaitTimeout.Seconds(30));
      _thePeer = new VocabReader().Build(_root.CreateCloneContainerBuilder(), CurrentTestsBestEffortEnvironment.DiscoveringEndpointsThrough(_registry.Registry));
   }

   protected override async Task InitializeAsyncInternal()
   {
      await TheFirst.Endpoint.StartAsync();
      TheFirst.AddAVocab(_vocabId, "taberu");
      TheFirst.ChangeTheMeaning(_vocabId, "to eat", whilePreparingTheCommit: () => {});
      await _thePeer.StartAsync();
      await _thePeer.AwaitReadinessAsync(ReadinessTypes.These(typeof(TheMeaningOfTheVocab)));
   }

   ///<summary>Asks, from the peer, for the vocab's meaning, giving the call ten seconds.</summary>
   private protected async Task<string> ThePeerAsksForTheVocabsMeaningAsync() =>
      (await _thePeer.ServiceLocator.Resolve<IRemotableTypermediaNavigator>().GetAsync(new TheMeaningOfTheVocab(), deadline: RemoteCallDeadline.Seconds(10))).Meaning;

   protected override async Task DisposeAsyncInternal()
   {
      await _thePeer.DisposeAsync();
      await TheSecond.DisposeAsync();
      await TheFirst.DisposeAsync();
      await _root.DisposeAsync();
      _registry.Dispose();
   }

   ///<summary>The first's work when asked to hand over waits at a gate, held closed until the peer has asked the first for the vocab's meaning.<br/>
   /// The second instance then starts, and asks the first for the endpoint.</summary>
   public class when_the_second_starts_and_the_peer_asks_the_first_for_the_meaning_while_the_firsts_work_when_asked_to_hand_over_is_held : Given_a_running_instance_of_an_endpoint_that_hands_over_and_a_peer_that_asks_it_for_its_vocabs_meaning
   {
      readonly IThreadGate _theFirstsWork = IThreadGate.NewClosed(WaitTimeout.Seconds(30), "the first's work when asked to hand over");
      string _theMeaningTheFirstAnswered = "";

      public when_the_second_starts_and_the_peer_asks_the_first_for_the_meaning_while_the_firsts_work_when_asked_to_hand_over_is_held() =>
         TheFirst.WorkWhenAskedToHandOver = cancellationToken => _theFirstsWork.AwaitPassThroughAsync(cancellationToken);

      protected override async Task InitializeAsyncInternal()
      {
         await base.InitializeAsyncInternal();
         Task starting = Task.CompletedTask;
         try
         {
            starting = TheSecond.Endpoint.StartAsync();
            await _theFirstsWork.AwaitQueueLengthEqualToAsync(1);
            _theMeaningTheFirstAnswered = await ThePeerAsksForTheVocabsMeaningAsync();
         }
         finally
         {
            _theFirstsWork.Open();
            await starting;
         }
      }

      [PCT] public void the_first_answers_the_peer_with_the_meaning_while_its_work_when_asked_to_hand_over_runs() => _theMeaningTheFirstAnswered.Must().Be("to eat");

      [PCT] public void the_second_runs() => TheSecond.Endpoint.IsRunning.Must().BeTrue();
   }
}
