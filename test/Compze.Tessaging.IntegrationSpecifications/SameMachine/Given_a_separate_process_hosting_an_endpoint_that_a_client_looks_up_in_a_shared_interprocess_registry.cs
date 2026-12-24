using Compze.Hosting.SameMachine;
using Compze.Must;
using Compze.Tessaging.Endpoints.Discovery;
using Compze.Tests.Infrastructure;
using Compze.Tests.Infrastructure.FileSystem;
using Compze.Tests.Infrastructure.XUnit;
using Compze.Tests.SameMachine.EndpointHostProcess;
//The unqualified name Program silently resolves to the entry point xUnit v3 generates into THIS test assembly, not to the endpoint host process's class.
using EndpointHostProcessProgram = Compze.Tests.SameMachine.EndpointHostProcess.Program;

#pragma warning disable IDE1006 //Reviewed OK: Test Naming Styles

namespace Compze.Tessaging.IntegrationSpecifications.SameMachine;

///<summary>A best-effort endpoint runs in an endpoint host process, announced in an interprocess registry the specification shares, and<br/>
/// stops on request from the specification (<see cref="Program.StopOnRequestComposition"/>). A client of<br/>
/// the specification's looks the endpoint up in the registry by its id, as a client that connects a typermedia client to it does.</summary>
public class Given_a_separate_process_hosting_an_endpoint_that_a_client_looks_up_in_a_shared_interprocess_registry : UniversalTestBase
{
   static readonly TimeSpan ProcessTimeout = TimeSpan.FromSeconds(60);

   readonly TemporaryDirectory _workDirectory = new();
   readonly InterprocessEndpointRegistry _registry;
   readonly List<EndpointHostProcessHandle> _processes = [];

   private protected EndpointHostProcessHandle HostProcess { get; private set; } = null!;
   private protected string InitialEndpointAddress { get; private set; } = null!;

   public Given_a_separate_process_hosting_an_endpoint_that_a_client_looks_up_in_a_shared_interprocess_registry() =>
      _registry = InterprocessEndpointRegistry.OpenOrCreate(_workDirectory.Directory.Name, _workDirectory.Directory);

   protected override async Task InitializeAsyncInternal()
   {
      HostProcess = StartHostProcess(EndpointHostProcessProgram.StopOnRequestComposition);
      InitialEndpointAddress = await AwaitEndpointAddressAsync(HostProcess);
   }

   ///<summary>Starts an endpoint host process hosting <paramref name="composition"/>, announced in the shared registry.</summary>
   private protected EndpointHostProcessHandle StartHostProcess(string composition)
   {
      var process = EndpointHostProcessHandle.Start(_workDirectory.Directory.Name, _workDirectory.Directory, composition);
      _processes.Add(process);
      return process;
   }

   private protected static async Task<string> AwaitEndpointAddressAsync(EndpointHostProcessHandle process)
   {
      using var startupCancellation = new CancellationTokenSource(ProcessTimeout);
      return await process.AwaitEndpointAddressAsync(startupCancellation.Token);
   }

   ///<summary>Has the process hand its endpoint over to a successor that announces it within <paramref name="successorAnnouncementTimeout"/>,<br/>
   /// and returns once the process has exited.</summary>
   private protected static async Task HandOverToSuccessorAsync(EndpointHostProcessHandle process, TimeSpan successorAnnouncementTimeout)
   {
      using var handoverCancellation = new CancellationTokenSource(ProcessTimeout);
      await process.HandOverToSuccessorAsync(successorAnnouncementTimeout, handoverCancellation.Token);
   }

   ///<summary>A client's lookup of the endpoint in the shared registry, begun now.</summary>
   private protected EndpointLookup StartEndpointLookup() => new(_registry.GetAddressAsync(EndpointHostProcessEndpointIdentity.Id));

   protected override async Task DisposeAsyncInternal()
   {
      foreach(var process in Enumerable.Reverse(_processes)) await process.DisposeAsync();
      _registry.Dispose();
      _workDirectory.Dispose();
   }

   ///<summary>Tracks whether the endpoint lookup completed synchronously and what address it returned.</summary>
   private protected sealed class EndpointLookup
   {
      readonly Task<EndpointAddress?> _lookupTask;

      internal EndpointLookup(Task<EndpointAddress?> lookupTask)
      {
         _lookupTask = lookupTask;
         CompletedSynchronously = lookupTask.IsCompleted;
      }

      internal bool CompletedSynchronously { get; }

      ///<summary>Returns the endpoint address as text, or null if none was listed.</summary>
      internal async Task<string?> GetAddressAsync() => (await _lookupTask)?.Uri.ToString();
   }

   public class when_a_client_looks_the_endpoint_up_while_it_runs : Given_a_separate_process_hosting_an_endpoint_that_a_client_looks_up_in_a_shared_interprocess_registry
   {
      bool _completedSynchronously;
      string? _returnedAddress;

      protected override async Task InitializeAsyncInternal()
      {
         await base.InitializeAsyncInternal();
         var lookup = StartEndpointLookup();
         _completedSynchronously = lookup.CompletedSynchronously;
         _returnedAddress = await lookup.GetAddressAsync();
      }

      [PCT] public void the_client_gets_the_address_of_the_endpoint_at_once() => (_completedSynchronously, _returnedAddress).Must().Be((true, InitialEndpointAddress));
   }

   public class that_stops_without_a_successor : Given_a_separate_process_hosting_an_endpoint_that_a_client_looks_up_in_a_shared_interprocess_registry
   {
      protected override async Task InitializeAsyncInternal()
      {
         await base.InitializeAsyncInternal();
         using var stopCancellation = new CancellationTokenSource(ProcessTimeout);
         await HostProcess.StopWithoutSuccessorAsync(stopCancellation.Token);
      }

      public class when_a_client_looks_the_endpoint_up : that_stops_without_a_successor
      {
         bool _completedSynchronously;
         string? _returnedAddress;

         protected override async Task InitializeAsyncInternal()
         {
            await base.InitializeAsyncInternal();
            var lookup = StartEndpointLookup();
            _completedSynchronously = lookup.CompletedSynchronously;
            _returnedAddress = await lookup.GetAddressAsync();
         }

         [PCT] public void the_client_gets_none_at_once() => (_completedSynchronously, _returnedAddress).Must().Be((true, (string?)null));
      }
   }

   ///<summary>The process hands its endpoint over to a successor that announces it within a minute, and exits.</summary>
   public class that_hands_over_to_a_successor_within_a_minute : Given_a_separate_process_hosting_an_endpoint_that_a_client_looks_up_in_a_shared_interprocess_registry
   {
      protected override async Task InitializeAsyncInternal()
      {
         await base.InitializeAsyncInternal();
         await HandOverToSuccessorAsync(HostProcess, TimeSpan.FromMinutes(1));
      }

      ///<summary>A client begins to look the endpoint up, and then a second endpoint host process starts a new instance of the endpoint.</summary>
      public class when_a_client_looks_the_endpoint_up_and_then_a_successor_starts : that_hands_over_to_a_successor_within_a_minute
      {
         bool _completedBeforeSuccessorStartup;
         string _successorAddress = null!;
         string? _returnedAddress;

         protected override async Task InitializeAsyncInternal()
         {
            await base.InitializeAsyncInternal();
            var lookup = StartEndpointLookup();
            _completedBeforeSuccessorStartup = lookup.CompletedSynchronously;
            _successorAddress = await AwaitEndpointAddressAsync(StartHostProcess(EndpointHostProcessProgram.DatabaselessComposition));
            _returnedAddress = await lookup.GetAddressAsync();
         }

         [PCT] public void the_client_waits_for_the_successor_and_gets_its_address() =>
            (_completedBeforeSuccessorStartup, _returnedAddress).Must().Be((false, _successorAddress));
      }
   }

   ///<summary>The process hands its endpoint over to a successor that announces it within three seconds, and exits. No successor starts.</summary>
   public class that_hands_over_to_a_successor_within_three_seconds_that_never_starts : Given_a_separate_process_hosting_an_endpoint_that_a_client_looks_up_in_a_shared_interprocess_registry
   {
      static readonly TimeSpan SuccessorAnnouncementTimeout = TimeSpan.FromSeconds(3);
      private protected DateTime HandoverStartedAt { get; private set; }
      private protected DateTime ProcessExitedAt { get; private set; }

      protected override async Task InitializeAsyncInternal()
      {
         await base.InitializeAsyncInternal();
         HandoverStartedAt = DateTime.UtcNow;
         await HandOverToSuccessorAsync(HostProcess, SuccessorAnnouncementTimeout);
         ProcessExitedAt = DateTime.UtcNow;
      }

      public class when_a_client_looks_the_endpoint_up_during_the_handover : that_hands_over_to_a_successor_within_three_seconds_that_never_starts
      {
         string? _returnedAddress;
         DateTime _lookupCompletedAt;

         protected override async Task InitializeAsyncInternal()
         {
            await base.InitializeAsyncInternal();
            _returnedAddress = await StartEndpointLookup().GetAddressAsync();
            _lookupCompletedAt = DateTime.UtcNow;
         }

         [PCT] public void the_client_gets_none() => _returnedAddress.Must().BeNull();

         [PCT] public void the_client_gets_it_no_sooner_than_three_seconds_after_the_handover_started() =>
            _lookupCompletedAt.Must().BeGreaterThanOrEqualTo(HandoverStartedAt + SuccessorAnnouncementTimeout);
      }

      ///<summary>The lookup begins once three seconds have passed since the process exited: since it retracted its endpoint's address,<br/>
      /// before it exited, the handover has ended.</summary>
      public class when_a_client_looks_the_endpoint_up_once_three_seconds_have_passed_since_the_process_exited : that_hands_over_to_a_successor_within_three_seconds_that_never_starts
      {
         bool _completedSynchronously;
         string? _returnedAddress;

         protected override async Task InitializeAsyncInternal()
         {
            await base.InitializeAsyncInternal();
            var remainingHandoverTime = ProcessExitedAt + SuccessorAnnouncementTimeout - DateTime.UtcNow;
            if(remainingHandoverTime > TimeSpan.Zero) await Task.Delay(remainingHandoverTime);
            var lookup = StartEndpointLookup();
            _completedSynchronously = lookup.CompletedSynchronously;
            _returnedAddress = await lookup.GetAddressAsync();
         }

         [PCT] public void the_client_gets_none_at_once() => (_completedSynchronously, _returnedAddress).Must().Be((true, (string?)null));
      }
   }
}
