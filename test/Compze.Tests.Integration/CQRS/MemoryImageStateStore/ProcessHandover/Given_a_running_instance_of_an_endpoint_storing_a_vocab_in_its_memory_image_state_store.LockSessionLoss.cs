using Compze.Must;
using Compze.Tests.Infrastructure;
using Compze.Tests.Infrastructure.Sql;
using Compze.Tests.Infrastructure.XUnit;
using Compze.Tests.Integration.Tessaging.EndpointLifecycle;

#pragma warning disable IDE1006 //Reviewed OK: Test Naming Styles

namespace Compze.Tests.Integration.CQRS.MemoryImageStateStore.ProcessHandover;

public partial class Given_a_running_instance_of_an_endpoint_storing_a_vocab_in_its_memory_image_state_store
{
   ///<summary>The database server ends the sessions that hold the first's locks, as an administrator may: its process lock's, and its store's<br/>
   /// lock's on the tables. Each lock ended with its session, so disposing the first has nothing left to release, and throws nothing.</summary>
   public class when_the_database_server_ends_the_sessions_holding_the_firsts_locks() : Given_a_running_instance_of_an_endpoint_storing_a_vocab_in_its_memory_image_state_store(firstHandoverTimeout: null)
   {
      private protected Exception? FirstDisposalException;

      protected override async Task InitializeAsyncInternal()
      {
         await base.InitializeAsyncInternal();
         ServerDatabaseSessions.EndProcessLockSessions(DomainDatabase);
      }

      ///<summary>Before the first's keepalives find the sessions ended: the release of each lock is what finds it.</summary>
      public class and_the_first_is_disposed_at_once : when_the_database_server_ends_the_sessions_holding_the_firsts_locks
      {
         protected override async Task InitializeAsyncInternal()
         {
            await base.InitializeAsyncInternal();
            FirstDisposalException = await First.DisposeAndCaptureFailureAsync();
         }

         [PCT] public void the_disposal_throws_nothing() => (FirstDisposalException?.ToString()).Must().BeNull();
      }

      ///<summary>The first's clock is advanced 30 seconds, to the next ping of the keepalives of its locks: its process lock's finds its session<br/>
      /// ended, and the endpoint stops on that fatal failure. Its store's lock's ping, in the same advance, may find its session ended before the<br/>
      /// endpoint's container is disposed, or not.</summary>
      public class and_the_first_stops_on_the_loss_of_its_process_lock_and_is_then_disposed : when_the_database_server_ends_the_sessions_holding_the_firsts_locks
      {
         static readonly TimeSpan KeepaliveInterval = TimeSpan.FromSeconds(30);
         string? _firstStopFailure;

         protected override async Task InitializeAsyncInternal()
         {
            await base.InitializeAsyncInternal();
            First.Clock.Advance(KeepaliveInterval);
            await First.Endpoint.Stopped.AwaitCompletionWithinAsync(TimeSpan.FromSeconds(30));
            _firstStopFailure = First.Endpoint.Stopped.Exception?.ToString();
            FirstDisposalException = await First.DisposeAndCaptureFailureAsync();
         }

         [PCT] public void its_Stopped_faults_saying_the_session_holding_its_process_lock_died() =>
            _firstStopFailure.Must().Contain($"The database session holding the process lock for endpoint '{VocabStorageEndpoint.Name}'");

         [PCT] public void the_disposal_throws_nothing() => (FirstDisposalException?.ToString()).Must().BeNull();
      }
   }
}
