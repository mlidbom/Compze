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

namespace Compze.Tests.Integration.SameMachine;

///<summary>A best-effort endpoint runs in an endpoint host process, announced in an interprocess registry the specification shares, and<br/>
/// stops when the specification tells the process to (<see cref="EndpointHostProcessProgram.StoppedWhenToldComposition"/>). A client of<br/>
/// the specification's looks the endpoint up in the registry by its id, as a client that connects a typermedia client to it does.</summary>
public class Given_a_separate_process_hosting_an_endpoint_that_a_client_looks_up_in_a_shared_interprocess_registry : UniversalTestBase
{
   static readonly TimeSpan Patience = TimeSpan.FromSeconds(60);

   readonly TemporaryDirectory _workDirectory = new();
   readonly InterprocessEndpointRegistry _registry;
   readonly List<EndpointHostProcessHandle> _processes = [];

   private protected EndpointHostProcessHandle TheProcess { get; private set; } = null!;
   private protected string AddressOfItsEndpoint { get; private set; } = null!;

   public Given_a_separate_process_hosting_an_endpoint_that_a_client_looks_up_in_a_shared_interprocess_registry() =>
      _registry = InterprocessEndpointRegistry.OpenOrCreate(_workDirectory.Directory.Name, _workDirectory.Directory);

   protected override async Task InitializeAsyncInternal()
   {
      TheProcess = AProcessHosting(EndpointHostProcessProgram.StoppedWhenToldComposition);
      AddressOfItsEndpoint = await AddressOfTheStartedEndpointOfAsync(TheProcess);
   }

   ///<summary>Starts an endpoint host process hosting <paramref name="composition"/>, announced in the shared registry.</summary>
   private protected EndpointHostProcessHandle AProcessHosting(string composition)
   {
      var process = EndpointHostProcessHandle.Start(_workDirectory.Directory.Name, _workDirectory.Directory, composition);
      _processes.Add(process);
      return process;
   }

   private protected static async Task<string> AddressOfTheStartedEndpointOfAsync(EndpointHostProcessHandle process)
   {
      using var patience = new CancellationTokenSource(Patience);
      return await process.AddressOfItsStartedEndpointAsync(patience.Token);
   }

   ///<summary>Has the process hand its endpoint over to a successor that announces it within <paramref name="successorAnnouncesWithin"/>,<br/>
   /// and returns once the process has exited.</summary>
   private protected static async Task TheProcessHandsItsEndpointOverToASuccessorAsync(EndpointHostProcessHandle process, TimeSpan successorAnnouncesWithin)
   {
      using var patience = new CancellationTokenSource(Patience);
      await process.HandItsEndpointOverToASuccessorAsync(successorAnnouncesWithin, patience.Token);
   }

   ///<summary>A client's look-up of the endpoint in the shared registry, begun now.</summary>
   private protected LookUpOfTheEndpoint AClientLooksTheEndpointUp() => new(_registry.GetAddressAsync(EndpointHostProcessEndpointIdentity.Id));

   protected override async Task DisposeAsyncInternal()
   {
      foreach(var process in Enumerable.Reverse(_processes)) await process.DisposeAsync();
      _registry.Dispose();
      _workDirectory.Dispose();
   }

   ///<summary>A client's look-up of the endpoint: whether it had ended when it began, waiting for nothing, and what it answers.</summary>
   private protected sealed class LookUpOfTheEndpoint
   {
      readonly Task<EndpointAddress?> _answer;

      internal LookUpOfTheEndpoint(Task<EndpointAddress?> answer)
      {
         _answer = answer;
         HadEndedWhenItBegan = answer.IsCompleted;
      }

      internal bool HadEndedWhenItBegan { get; }

      ///<summary>The address the look-up answers with, as the endpoint host process writes it: null when it answers none.</summary>
      internal async Task<string?> AnswerAsync() => (await _answer)?.Uri.ToString();
   }

   public class when_a_client_looks_the_endpoint_up_while_it_runs : Given_a_separate_process_hosting_an_endpoint_that_a_client_looks_up_in_a_shared_interprocess_registry
   {
      bool _answeredAtOnce;
      string? _answer;

      protected override async Task InitializeAsyncInternal()
      {
         await base.InitializeAsyncInternal();
         var lookUp = AClientLooksTheEndpointUp();
         _answeredAtOnce = lookUp.HadEndedWhenItBegan;
         _answer = await lookUp.AnswerAsync();
      }

      [PCT] public void the_client_gets_the_address_of_the_endpoint_at_once() => (_answeredAtOnce, _answer).Must().Be((true, AddressOfItsEndpoint));
   }

   public class that_stops_without_a_successor : Given_a_separate_process_hosting_an_endpoint_that_a_client_looks_up_in_a_shared_interprocess_registry
   {
      protected override async Task InitializeAsyncInternal()
      {
         await base.InitializeAsyncInternal();
         using var patience = new CancellationTokenSource(Patience);
         await TheProcess.StopItsEndpointWithoutASuccessorAsync(patience.Token);
      }

      public class when_a_client_looks_the_endpoint_up : that_stops_without_a_successor
      {
         bool _answeredAtOnce;
         string? _answer;

         protected override async Task InitializeAsyncInternal()
         {
            await base.InitializeAsyncInternal();
            var lookUp = AClientLooksTheEndpointUp();
            _answeredAtOnce = lookUp.HadEndedWhenItBegan;
            _answer = await lookUp.AnswerAsync();
         }

         [PCT] public void the_client_gets_none_at_once() => (_answeredAtOnce, _answer).Must().Be((true, (string?)null));
      }
   }

   ///<summary>The process hands its endpoint over to a successor that announces it within a minute, and exits.</summary>
   public class that_hands_over_to_a_successor_within_a_minute : Given_a_separate_process_hosting_an_endpoint_that_a_client_looks_up_in_a_shared_interprocess_registry
   {
      protected override async Task InitializeAsyncInternal()
      {
         await base.InitializeAsyncInternal();
         await TheProcessHandsItsEndpointOverToASuccessorAsync(TheProcess, TimeSpan.FromMinutes(1));
      }

      ///<summary>A client begins to look the endpoint up, and then a second endpoint host process starts a new instance of the endpoint.</summary>
      public class when_a_client_looks_the_endpoint_up_and_then_a_successor_starts : that_hands_over_to_a_successor_within_a_minute
      {
         bool _hadEndedBeforeTheSuccessorStarted;
         string _addressOfTheSuccessor = null!;
         string? _answer;

         protected override async Task InitializeAsyncInternal()
         {
            await base.InitializeAsyncInternal();
            var lookUp = AClientLooksTheEndpointUp();
            _hadEndedBeforeTheSuccessorStarted = lookUp.HadEndedWhenItBegan;
            _addressOfTheSuccessor = await AddressOfTheStartedEndpointOfAsync(AProcessHosting(EndpointHostProcessProgram.DatabaselessComposition));
            _answer = await lookUp.AnswerAsync();
         }

         [PCT] public void the_client_waits_for_the_successor_and_gets_its_address() =>
            (_hadEndedBeforeTheSuccessorStarted, _answer).Must().Be((false, _addressOfTheSuccessor));
      }
   }

   ///<summary>The process hands its endpoint over to a successor that announces it within three seconds, and exits. No successor starts.</summary>
   public class that_hands_over_to_a_successor_within_three_seconds_that_never_starts : Given_a_separate_process_hosting_an_endpoint_that_a_client_looks_up_in_a_shared_interprocess_registry
   {
      static readonly TimeSpan TheTimeTheSuccessorHas = TimeSpan.FromSeconds(3);
      private protected DateTime HandOverBegan { get; private set; }
      private protected DateTime TheProcessExited { get; private set; }

      protected override async Task InitializeAsyncInternal()
      {
         await base.InitializeAsyncInternal();
         HandOverBegan = DateTime.UtcNow;
         await TheProcessHandsItsEndpointOverToASuccessorAsync(TheProcess, TheTimeTheSuccessorHas);
         TheProcessExited = DateTime.UtcNow;
      }

      public class when_a_client_looks_the_endpoint_up_during_the_hand_over : that_hands_over_to_a_successor_within_three_seconds_that_never_starts
      {
         string? _answer;
         DateTime _theLookUpEnded;

         protected override async Task InitializeAsyncInternal()
         {
            await base.InitializeAsyncInternal();
            _answer = await AClientLooksTheEndpointUp().AnswerAsync();
            _theLookUpEnded = DateTime.UtcNow;
         }

         [PCT] public void the_client_gets_none() => _answer.Must().BeNull();

         [PCT] public void the_client_gets_it_no_sooner_than_three_seconds_after_the_hand_over_began() =>
            _theLookUpEnded.Must().BeGreaterThanOrEqualTo(HandOverBegan + TheTimeTheSuccessorHas);
      }

      ///<summary>The look-up begins once three seconds have passed since the process exited: since it retracted its endpoint's address,<br/>
      /// before it exited, the hand-over has ended.</summary>
      public class when_a_client_looks_the_endpoint_up_once_three_seconds_have_passed_since_the_process_exited : that_hands_over_to_a_successor_within_three_seconds_that_never_starts
      {
         bool _answeredAtOnce;
         string? _answer;

         protected override async Task InitializeAsyncInternal()
         {
            await base.InitializeAsyncInternal();
            var theHandOverHasEnded = TheProcessExited + TheTimeTheSuccessorHas - DateTime.UtcNow;
            if(theHandOverHasEnded > TimeSpan.Zero) await Task.Delay(theHandOverHasEnded);
            var lookUp = AClientLooksTheEndpointUp();
            _answeredAtOnce = lookUp.HadEndedWhenItBegan;
            _answer = await lookUp.AnswerAsync();
         }

         [PCT] public void the_client_gets_none_at_once() => (_answeredAtOnce, _answer).Must().Be((true, (string?)null));
      }
   }
}
