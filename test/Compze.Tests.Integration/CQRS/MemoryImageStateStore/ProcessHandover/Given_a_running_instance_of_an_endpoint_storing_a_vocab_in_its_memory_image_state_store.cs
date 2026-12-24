using Compze.Abstractions;
using Compze.DbPool;
using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.Internals.Testing;
using Compze.Internals.Testing.Utilities.Awaiting;
using Compze.Must;
using Compze.Tests.Infrastructure;
using Compze.Tests.Infrastructure.Matrix;
using Compze.Tests.Infrastructure.XUnit;
using Compze.Threading;
using Compze.Threading.Tasks;
using Compze.Threading.Testing;

#pragma warning disable IDE1006 //Reviewed OK: Test Naming Styles

namespace Compze.Tests.Integration.CQRS.MemoryImageStateStore.ProcessHandover;

///<summary>An instance of an exactly-once endpoint whose container stores vocabs in a memory image state store in the endpoint's domain database<br/>
/// runs, and has added a vocab, so its store holds the tables. Each instance is a container of its own, as each process of an endpoint is<br/>
/// (<see cref="VocabStorageEndpointInstance"/>), and each instance's store waits for no other to release the tables: its first load, once the<br/>
/// instance has claimed the endpoint, fails at once if another holds them. The handover itself is specified without a store, in<br/>
/// <see cref="Compze.Tests.Integration.Tessaging.ProcessHandover"/>.</summary>
public abstract partial class Given_a_running_instance_of_an_endpoint_storing_a_vocab_in_its_memory_image_state_store : UniversalTestBase
{
   readonly IDependencyInjectionContainer _root;
   readonly List<VocabStorageEndpointInstance> _instances = [];
   readonly EntityId _vocabId = new(Guid.NewGuid());

   private protected VocabStorageEndpointInstance First { get; }

   ///<param name="firstHandoverTimeout">Whether the first instance hands over between processes, and how long its start waits for it.</param>
   protected Given_a_running_instance_of_an_endpoint_storing_a_vocab_in_its_memory_image_state_store(WaitTimeout? firstHandoverTimeout)
   {
      var builder = TestEnv.DIContainer.CreateTestingContainerBuilder();
      builder.Registrar.RegisterMatrixDbPoolIfNeeded();
      _root = builder.Build();
      First = CreateInstance(firstHandoverTimeout);
   }

   ///<summary>A new instance of the endpoint, not yet started, which hands over between processes if <paramref name="handoverTimeout"/> is given.</summary>
   private protected VocabStorageEndpointInstance CreateInstance(WaitTimeout? handoverTimeout)
   {
      var instance = new VocabStorageEndpointInstance(_root, _vocabId, handoverTimeout);
      _instances.Add(instance);
      return instance;
   }

   ///<summary>The endpoint's domain database, which every instance joins.</summary>
   private protected IReservedDatabase DomainDatabase => _root.RootResolver.Resolve<IDbPool>().GetDatabase(VocabStorageEndpoint.Id.ToString());

   protected override async Task InitializeAsyncInternal()
   {
      await First.Endpoint.StartAsync();
      First.AddVocab("taberu");
   }

   protected override async Task DisposeAsyncInternal()
   {
      foreach(var instance in Enumerable.Reverse(_instances)) await instance.DisposeAsync();
      await _root.DisposeAsync();
   }

   public class that_hands_over_between_processes() : Given_a_running_instance_of_an_endpoint_storing_a_vocab_in_its_memory_image_state_store(WaitTimeout.Seconds(30))
   {
      ///<summary>The first's handover request callback changes the vocab's meaning to "to eat" in a unit of work.</summary>
      public class when_another_instance_that_hands_over_starts_and_the_firsts_handover_request_callback_changes_the_meaning : that_hands_over_between_processes
      {
         readonly VocabStorageEndpointInstance _second;

         public when_another_instance_that_hands_over_starts_and_the_firsts_handover_request_callback_changes_the_meaning()
         {
            _second = CreateInstance(WaitTimeout.Seconds(30));
            First.HandoverRequestCallback = () => First.ChangeMeaning("to eat", onPrepare: () => {});
         }

         protected override async Task InitializeAsyncInternal()
         {
            await base.InitializeAsyncInternal();
            await _second.Endpoint.StartAsync();
         }

         [PCT] public void the_seconds_first_load_when_claimed_finds_the_tables_free_and_reads_the_vocab_the_first_added() =>
            _second.QuestionReadWhenClaimed.Must().Be("taberu");

         [PCT] public void the_seconds_first_load_when_claimed_reads_the_meaning_the_firsts_callback_changed() =>
            _second.MeaningReadWhenClaimed.Must().Be("to eat");
      }

      ///<summary>A unit of work of the first changes the vocab's meaning, and its commit is held while it prepares, with the store's write under<br/>
      /// way. Another instance that hands over then starts, and once the first has begun to hand itself over, the commit goes on.</summary>
      public class when_another_instance_that_hands_over_starts_while_a_unit_of_work_of_the_first_changing_the_vocab_commits : that_hands_over_between_processes
      {
         readonly VocabStorageEndpointInstance _second;
         bool _secondStartedBeforeCommitResumed;

         public when_another_instance_that_hands_over_starts_while_a_unit_of_work_of_the_first_changing_the_vocab_commits() => _second = CreateInstance(WaitTimeout.Seconds(30));

         protected override async Task InitializeAsyncInternal()
         {
            await base.InitializeAsyncInternal();
            var committing = IThreadGate.NewClosed(WaitTimeout.Seconds(30));
            var unitOfWork = Task.RunOnDedicatedThreadAsync(() => First.ChangeMeaning("to eat", onPrepare: () => committing.AwaitPassThrough()));
            Task starting = Task.CompletedTask;
            try
            {
               await committing.AwaitQueueLengthEqualToAsync(1);
               starting = _second.Endpoint.StartAsync();
               await First.Endpoint.PollAwaitAsync(it => !it.IsRunning, timeout: WaitTimeout.Seconds(10));
               _secondStartedBeforeCommitResumed = starting.IsCompleted;
            }
            finally
            {
               committing.Open();
               await unitOfWork;
               await starting;
            }
         }

         [PCT] public void the_second_has_not_started_while_the_firsts_store_is_still_writing() => _secondStartedBeforeCommitResumed.Must().BeFalse();

         [PCT] public void the_seconds_first_load_when_claimed_reads_the_meaning_the_unit_of_work_committed() => _second.MeaningReadWhenClaimed.Must().Be("to eat");
      }
   }

   public class that_does_not_hand_over_between_processes() : Given_a_running_instance_of_an_endpoint_storing_a_vocab_in_its_memory_image_state_store(firstHandoverTimeout: null)
   {
      public class when_the_first_is_disposed_and_another_instance_starts : that_does_not_hand_over_between_processes
      {
         readonly VocabStorageEndpointInstance _second;

         public when_the_first_is_disposed_and_another_instance_starts() => _second = CreateInstance(handoverTimeout: null);

         protected override async Task InitializeAsyncInternal()
         {
            await base.InitializeAsyncInternal();
            await First.DisposeAsync();
            await _second.Endpoint.StartAsync();
         }

         [PCT] public void the_seconds_first_load_when_claimed_finds_the_tables_free_and_reads_the_vocab_the_first_added() =>
            _second.QuestionReadWhenClaimed.Must().Be("taberu");
      }
   }
}
