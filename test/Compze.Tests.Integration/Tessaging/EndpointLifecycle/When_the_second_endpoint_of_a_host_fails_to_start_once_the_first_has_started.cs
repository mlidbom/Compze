using Compze.Hosting;
using Compze.Hosting.SameMachine;
using Compze.Internals.Testing.Utilities.Awaiting;
using Compze.Must;
using Compze.Tessaging.Endpoints;
using Compze.Tessaging.Endpoints.Discovery;
using Compze.Tessaging.Endpoints.ExactlyOnce;
using Compze.Tests.Infrastructure.XUnit;
using static Compze.Must.MustActions;

#pragma warning disable IDE1006 //Reviewed OK: Test Naming Styles

namespace Compze.Tests.Integration.Tessaging.EndpointLifecycle;

///<summary>A host (<see cref="IEndpointHost"/>) starts two exactly-once endpoints: the first, an <see cref="EndpointStartSpecification.Announcer"/>, announces<br/>
/// its address to an instance of its own of the specification's registry; the second's work when claimed<br/>
/// (<see cref="ExactlyOnceEndpointBuilder.WhenClaimed"/>) waits for the first to run, then throws an <see cref="IOException"/>. The host's start<br/>
/// stops the first, so that it leaves no endpoint running, then throws an <see cref="AggregateException"/> of the second's failure to start,<br/>
/// followed by any failure to stop the first.</summary>
public abstract class When_the_second_endpoint_of_a_host_fails_to_start_once_the_first_has_started : EndpointStartSpecification
{
   private protected readonly IEndpointHost Host;
   readonly InterprocessEndpointRegistry _registryTheFirstAnnouncesTo;
   bool _registryTheFirstAnnouncesToIsDisposed;
   private protected readonly ExactlyOnceEndpoint First;
   private protected EndpointAddress AddressOfTheFirst = null!;
   private protected IReadOnlyList<EndpointAddress> AddressesAnnouncedWhenTheSecondThrew = [];
   private protected AggregateException WhatTheStartThrew = null!;

   private protected When_the_second_endpoint_of_a_host_fails_to_start_once_the_first_has_started()
   {
      _registryTheFirstAnnouncesTo = OpenAnotherInstanceOfTheRegistry();
      Host = EndpointHost.Production.Create(() => RootContainer.CreateCloneContainerBuilder());
      First = Host.RegisterEndpoint(new Announcer(), new CurrentTestsEnvironment(it => it.AnnounceAddressTo(_registryTheFirstAnnouncesTo)));
      Host.RegisterEndpoint(new TheSecond(ThrowOnceTheFirstRunsAsync), AnnouncersEnvironment);
   }

   protected override async Task InitializeAsyncInternal() =>
      WhatTheStartThrew = (await InvokingAsync(() => Host.StartAsync()).Must().ThrowAsync<AggregateException>()).Which;

   protected override async Task DisposeAsyncInternal()
   {
      await Host.DisposeAsync(); //A second disposal, after one a specification made, does nothing.
      if(!_registryTheFirstAnnouncesToIsDisposed) _registryTheFirstAnnouncesTo.Dispose();
      await base.DisposeAsyncInternal();
   }

   ///<summary>The second's work when claimed: waits for the first to run, then does what <see cref="BeforeTheSecondThrows"/> does, then throws.</summary>
   async Task ThrowOnceTheFirstRunsAsync()
   {
      await First.PollAwaitAsync(it => it.IsRunning);
      AddressOfTheFirst = First.Address!;
      AddressesAnnouncedWhenTheSecondThrew = AddressesAnnouncedInTheRegistry;
      BeforeTheSecondThrows();
      throw new IOException(TheSecond.Failure);
   }

   ///<summary>What happens once the first runs, before the second's work when claimed throws.</summary>
   private protected virtual void BeforeTheSecondThrows() {}

   private protected void DisposeTheRegistryTheFirstAnnouncesTo()
   {
      _registryTheFirstAnnouncesTo.Dispose();
      _registryTheFirstAnnouncesToIsDisposed = true;
   }

   private protected static string WhatFailed(string endpointName, EndpointId endpointId, string act, Type failure) => $"'{endpointName}' ({endpointId}) failed to {act} with {failure.Name}";

   public class and_the_registry_the_first_announced_its_address_to_stays_open : When_the_second_endpoint_of_a_host_fails_to_start_once_the_first_has_started
   {
      [PCT] public void the_first_had_announced_its_address_when_the_second_threw() =>
         AddressesAnnouncedWhenTheSecondThrew.Must().Satisfy(it => it.Contains(AddressOfTheFirst));

      [PCT] public void the_hosts_start_throws_an_AggregateException_holding_the_IOException_of_the_second_alone() =>
         WhatTheStartThrew.InnerExceptions.Must().Satisfy(it => it is [IOException { Message: TheSecond.Failure }]);

      [PCT] public void its_message_names_the_second_failing_to_start_and_doesnt_name_the_first() =>
         WhatTheStartThrew.Message.Must().Satisfy(it => it.ContainsOrdinal(WhatFailed(TheSecond.Name, TheSecond.Id, "start", typeof(IOException)))
                                                     && !it.ContainsOrdinal($"'{Announcer.Name}'"));

      [PCT] public void the_first_is_not_running() => First.IsRunning.Must().BeFalse();

      [PCT] public void the_first_has_no_address() => First.Address.Must().BeNull();

      [PCT] public void the_firsts_Stopped_task_has_run_to_completion() => First.Stopped.Status.Must().Be(TaskStatus.RanToCompletion);

      [PCT] public void the_firsts_address_is_retracted_from_the_registry() =>
         AddressesAnnouncedInTheRegistry.Must().Satisfy(it => !it.Contains(AddressOfTheFirst));
   }

   ///<summary>The first's stop fails retracting its address, as in <see cref="Given_a_host_whose_endpoints_stop_fails_retracting_its_address"/>.</summary>
   public class and_the_registry_the_first_announced_its_address_to_is_disposed_before_the_second_throws : When_the_second_endpoint_of_a_host_fails_to_start_once_the_first_has_started
   {
      Exception _retractionFailure = null!;
      Exception? _whatTheHostsDisposalThrew;

      private protected override void BeforeTheSecondThrows() => DisposeTheRegistryTheFirstAnnouncesTo();

      protected override async Task InitializeAsyncInternal()
      {
         await base.InitializeAsyncInternal();
         _retractionFailure = (await InvokingAsync(() => First.Stopped.WaitAsync(Patience)).Must().ThrowAsync<ObjectDisposedException>()).Which;
         _whatTheHostsDisposalThrew = await Host.DisposeReturningWhatItThrowsAsync();
      }

      [PCT] public void the_hosts_start_throws_an_AggregateException_holding_the_IOException_of_the_second_followed_by_the_retraction_failure_the_firsts_stop_ended_on() =>
         WhatTheStartThrew.InnerExceptions.Must().Satisfy(it => it is [IOException { Message: TheSecond.Failure }, var stopFailure] && stopFailure == _retractionFailure);

      [PCT] public void its_message_names_the_second_failing_to_start_and_the_first_failing_to_stop() =>
         WhatTheStartThrew.Message.Must().Satisfy(it => it.ContainsOrdinal(WhatFailed(TheSecond.Name, TheSecond.Id, "start", typeof(IOException)))
                                                     && it.ContainsOrdinal(WhatFailed(Announcer.Name, Announcer.Id, "stop", typeof(ObjectDisposedException))));

      [PCT] public void the_first_is_not_running() => First.IsRunning.Must().BeFalse();

      [PCT] public void the_hosts_disposal_throws_nothing_since_the_hosts_start_threw_the_retraction_failure() => (_whatTheHostsDisposalThrew?.ToString()).Must().BeNull();
   }

   sealed class TheSecond : ExactlyOnceEndpointDeclaration<TheSecond>, IEndpointIdentity
   {
      internal const string Failure = "The second's work when claimed failed: its file is in use.";
      readonly Func<Task> _itsWorkWhenClaimed;
      internal TheSecond(Func<Task> itsWorkWhenClaimed) => _itsWorkWhenClaimed = itsWorkWhenClaimed;

      public static string Name => "SecondFailingToStart";
      public static EndpointId Id { get; } = new(Guid.Parse("4e493607-cab3-4706-bc5d-e3248ef3a448"));

      protected override void Declare(ExactlyOnceEndpointBuilder endpoint) => endpoint.WhenClaimed((_, _) => _itsWorkWhenClaimed());
   }
}
