using Compze.Contracts;
using Microsoft.Extensions.Time.Testing;
using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.Must;
using Compze.Tessaging.Administration;
using Compze.Tessaging.Endpoints;
using Compze.Tessaging.Endpoints.ExactlyOnce;
using Compze.Tessaging.Hosting.Testing;
using Compze.Tessaging.Specifications.ExactlyOnce;
using Compze.Tessaging.Specifications.TessageBus;
using Compze.Tessaging.TessageBus;
using Compze.Tessaging.TessageTypes;
using Compze.Tests.Infrastructure;
using Compze.Internals.Testing;
using Compze.Underscore;
using Compze.Tests.Infrastructure.Matrix;
using Compze.Tests.Infrastructure.XUnit;
using Compze.Threading;
using Compze.Threading.Testing;
using Compze.Threading.ResourceAccess;
using static Compze.Must.MustActions;
using Compze.UnitOfWork;

#pragma warning disable IDE1006 //Reviewed OK: Test Naming Styles

namespace Compze.Tessaging.Specifications.Administration;

public class Given_an_inbox_whose_deferred_tommands_fail : UniversalTestBase
{
   static readonly WaitTimeout ObservationTimeout = WaitTimeout.Seconds(60);
   static readonly DateTimeOffset FirstMark = new(2026, 1, 1, 12, 0, 0, TimeSpan.Zero);
   readonly IAwaitableThreadShared<HashSet<(TessageId, DateTimeOffset)>> _observedMarks = IAwaitableThreadShared.New(new HashSet<(TessageId, DateTimeOffset)>());
   readonly FakeTimeProvider _clock = new(FirstMark);
   readonly IThreadGate _observer = IThreadGate.NewOpen(ObservationTimeout);
   readonly TaskCompletionSource<DateTimeOffset> _readFrom = new(TaskCreationOptions.RunContinuationsAsynchronously);
   TaskCompletionSource<ITessageMarkedFailed> _firstMark = new(TaskCreationOptions.RunContinuationsAsynchronously);
   readonly TaskCompletionSource<DateTimeOffset> _noticeForAnyObserver = new(TaskCreationOptions.RunContinuationsAsynchronously);
   readonly IDependencyInjectionContainer _rootContainer = TestEnv.DIContainer.CreateTestingContainerBuilder()
                                                                 ._mutate(it => it.Registrar.CurrentTestsDbPoolIfNotCloneContainer())
                                                                 .Build();
   TestingEndpointHost? _host;
   Type _expectedFailure = typeof(IntentionalHandlerFailureException);
   ExactlyOnceEndpoint _endpoint = null!;

   IAdministrationNavigator Administration => _endpoint.ServiceLocator.Resolve<ITessagingAdministration>().Navigator;

   async Task StartAsync(int? queueCapacity = null)
   {
      _firstMark = new(TaskCreationOptions.RunContinuationsAsynchronously);
      _observedMarks.Update(it => it.Clear());
      _host = CurrentTestsEndpointHost.Create(_rootContainer);
      _endpoint = _host.RegisterEndpoint(new Declaration(this, queueCapacity));
      await _host.StartAsync();
   }

   [PCT] public async Task pages_preserve_tied_marks_in_admission_order_and_a_refailed_row_can_reappear_at_its_new_time()
   {
      await StartAsync();
      var steps = Enumerable.Range(1, 101).Select(it => new DeferredStep(it)).ToArray();
      var other = new NumberedExactlyOnceTommand(44);
      await SendTogetherAsync([other, ..steps]);
      await AwaitMarkAsync(steps[^1].Id);

      //Admit the oldest mark last, so ordering by inbox row alone gives a different order.
      _clock.AdjustTime(FirstMark.AddMinutes(-1));
      var oldest = new DeferredStep(0);
      await SendTogetherAsync([oldest]);
      await AwaitMarkAsync(oldest.Id);

      var all = await Administration.GetAsync(EndpointAdministration.FailedTessages);
      all.FailedTessages.Select(it => it.Id).Must().SequenceEqual([oldest.Id, other.Id, ..steps.Take(98).Select(it => it.Id)]);
      var rest = await Administration.GetAsync(all.Next!);
      rest.FailedTessages.Select(it => it.Id).Must().SequenceEqual(steps.Skip(98).Select(it => it.Id));
      rest.Next.Must().BeNull();

      var typed = await Administration.GetAsync(EndpointAdministration.FailedTessagesOf<DeferredStep>());
      typed.FailedTessages.Select(it => it.Tessage.Number).Must().SequenceEqual(Enumerable.Range(0, 100));

      _clock.SetUtcNow(FirstMark.AddMinutes(1));
      await Administration.PostAsync(typed.FailedTessages[0].Retry._assert().NotNull());
      await AwaitMarkAsync(oldest.Id);
      var next = await Administration.GetAsync(typed.Next!);
      next.FailedTessages.Select(it => it.Tessage.Number).Must().SequenceEqual([100, 101, 0]);
      next.FailedTessages[^1].MarkedFailedAt.Must().Be(_clock.GetUtcNow());
      next.Next.Must().BeNull();
   }

   [PCT] public async Task an_observer_whose_queue_also_dropped_the_notices_can_read_from_its_earliest_dropped_mark()
   {
      //Wait for the restart to republish its one previous mark before filling the queue with live marks.
      //Otherwise the startup scan can republish one of the new marks and occupy a slot this scenario needs.
      await StartAsync();
      var previous = new NumberedExactlyOnceTommand(0);
      await SendTogetherAsync([previous]);
      await AwaitMarkAsync(previous.Id);
      await DisposeHostWithFailedHandlingAttemptsAsync();
      await StartAsync(queueCapacity: 3);
      (await _firstMark.Task.WaitAsync(TimeSpan.FromSeconds(30))).TessageId.Must().Be(previous.Id);
      await AwaitMarkAsync(previous.Id);
      _observer.Close();
      await SendAndObserveFailedStepAsync(1);
      await _observer.AwaitQueueLengthEqualToAsync(1, timeout: ObservationTimeout);

      //The observer is processing the first handling attempt failure. The first mark and both tevents of the second step fill its three slots.
      await SendAndObserveFailedStepAsync(2);
      _clock.SetUtcNow(FirstMark.AddMinutes(2));
      await SendAndObserveFailedStepAsync(3);
      //The later drop represents an earlier mark, as can happen when a restart republishes old marks.
      _clock.AdjustTime(FirstMark.AddMinutes(1));
      await SendAndObserveFailedStepAsync(4);
      _clock.SetUtcNow(FirstMark.AddDays(1));
      _observer.Open();

      var readFrom = await _readFrom.Task.WaitAsync(TimeSpan.FromSeconds(30));
      readFrom.Must().Be(FirstMark.AddMinutes(1));
      var recoveredTessages = await Administration.GetAsync(EndpointAdministration.FailedTessagesOf<DeferredStep>(readFrom));
      recoveredTessages.FailedTessages.Select(it => it.Tessage.Number).Must().SequenceEqual([4, 3]);
   }

   [PCT] public async Task a_dropped_mark_republished_on_restart_retains_the_original_mark_time()
   {
      await StartAsync();
      var steps = Enumerable.Range(1, 4).Select(it => new DeferredStep(it)).ToArray();
      await SendTogetherAsync(steps);
      await AwaitMarkAsync(steps[^1].Id);
      await DisposeHostWithFailedHandlingAttemptsAsync();

      _clock.SetUtcNow(FirstMark.AddYears(1));
      _observer.Close();
      await using var restarted = CurrentTestsEndpointHost.Create(_rootContainer);
      restarted.RegisterEndpoint(new Declaration(this, queueCapacity: 1));
      try
      {
         await restarted.StartAsync();
         var recoveryTime = await _noticeForAnyObserver.Task.WaitAsync(TimeSpan.FromSeconds(30));
         recoveryTime.Must().Be(FirstMark);
      }
      finally
      {
         _observer.Open();
      }
   }

   [PCT] public async Task a_mark_carries_no_tommand_when_reading_its_identity_failed_during_validation()
   {
      await StartAsync();
      _expectedFailure = typeof(InvalidOperationException);
      var tommand = TommandWhoseDeserializedIdentityCannotBeRead.Create();
      await SendTogetherAsync([tommand]);
      var marked = await _firstMark.Task.WaitAsync(TimeSpan.FromSeconds(30));
      marked.TessageId.Must().Be(tommand.Id);
      marked.LastFailure.Message.Must().Be(TommandWhoseDeserializedIdentityCannotBeRead.FailureMessage);
      marked.Must().Satisfy(it => it is not ITessageMarkedFailed<TommandWhoseDeserializedIdentityCannotBeRead>);
      (await InvokingAsync(() => Administration.GetAsync(EndpointAdministration.FailedTessageWithId<TommandWhoseDeserializedIdentityCannotBeRead>(tommand.Id))).Must().ThrowAsync<InvalidOperationException>())
         .Which.Message.Must().Be(TommandWhoseDeserializedIdentityCannotBeRead.FailureMessage);
      (await InvokingAsync(() => Administration.GetAsync(EndpointAdministration.FailedTessagesOf<TommandWhoseDeserializedIdentityCannotBeRead>())).Must().ThrowAsync<InvalidOperationException>())
         .Which.Message.Must().Be(TommandWhoseDeserializedIdentityCannotBeRead.FailureMessage);
      (await Administration.GetAsync(EndpointAdministration.FailedTessages)).FailedTessages.Single().Id.Must().Be(tommand.Id);
   }

   [PCT] public async Task an_unstarted_reader_finds_a_new_type_marked_by_the_running_owner_after_its_first_read()
   {
      await StartAsync();
      await using var otherHost = CurrentTestsEndpointHost.Create(_rootContainer);
      var otherEndpoint = otherHost.RegisterEndpoint(new Declaration(this, queueCapacity: null));
      var reader = otherEndpoint.ServiceLocator.Resolve<ITessagingAdministration>().Navigator;
      var tuery = EndpointAdministration.FailedTessagesOf<IExactlyOnceTommand>();
      (await reader.GetAsync(tuery)).FailedTessages.Must().BeEmpty();

      var step = new DeferredStep(1);
      await SendTogetherAsync([step]);
      await AwaitMarkAsync(step.Id);
      (await reader.GetAsync(tuery)).FailedTessages.Select(it => it.Id).Must().SequenceEqual([step.Id]);
   }

   async Task SendAndObserveFailedStepAsync(int number)
   {
      var step = new DeferredStep(number);
      await SendTogetherAsync([step]);
      await AwaitMarkAsync(step.Id);
   }

   Task AwaitMarkAsync(TessageId id) => _observedMarks.AwaitAsync(it => it.Contains((id, _clock.GetUtcNow())), timeout: ObservationTimeout);

   Task SendTogetherAsync(IReadOnlyList<IExactlyOnceTommand> tommands) =>
      _endpoint.ServiceLocator.Resolve<IScopeFactory>().ExecuteUnitOfWorkAsync(async unitOfWork =>
      {
         var sender = unitOfWork.Resolve<IUnitOfWorkTommandSender>();
         foreach(var tommand in tommands) await sender.SendAsync(tommand);
      });

   async Task ObserveAsync(IAdministrationTevent tevent)
   {
      await _observer.AwaitPassThroughAsync();
      if(tevent is ITessageMarkedFailed marked)
      {
         _firstMark.TrySetResult(marked);
      }
      if(tevent is IAdministrationTeventsDropped dropped) _readFrom.TrySetResult(dropped.EarliestDroppedAt);
   }

   protected override async Task DisposeAsyncInternal()
   {
      _observer.Open();
      try
      {
         if(_host != null) await DisposeHostWithFailedHandlingAttemptsAsync();
      }
      finally
      {
         await _rootContainer.DisposeAsync();
      }
   }

   async Task DisposeHostWithFailedHandlingAttemptsAsync()
   {
      var host = _host!;
      _host = null;
      var failure = (await InvokingAsync(() => host.DisposeAsync().AsTask()).Must().ThrowAsync<AggregateException>()).Which;
      failure.Flatten().InnerExceptions.Select(it => it.GetType()).Distinct().Must().SequenceEqual([_expectedFailure]);
   }

   sealed class Declaration(Given_an_inbox_whose_deferred_tommands_fail specification, int? queueCapacity)
      : ExactlyOnceEndpointDeclaration<Declaration>, IEndpointIdentity
   {
      readonly Given_an_inbox_whose_deferred_tommands_fail _specification = specification;
      readonly int? _queueCapacity = queueCapacity;
      public static string Name => "DeferredFailures";
      public static EndpointId Id { get; } = new(Guid.Parse("b3bb904d-b62a-49e4-a6aa-18d285aba6d0"));
      protected override RetryPolicy RetryPolicy => RetryPolicy.GiveUpAfter(TimeSpan.Zero);

      protected override void Declare(ExactlyOnceEndpointBuilder endpoint)
      {
         endpoint.Registrar.Register(Singleton.For<TimeProvider>().Instance(_specification._clock));
         if(_queueCapacity is {} capacity) endpoint.LimitAdministrationTeventQueuesTo(capacity);
      }

      protected override void RegisterComponents(IComponentRegistrar registrar) => registrar.RequireTessagingSpecificationTypeMappings();

      protected override void RegisterDeferredTommandHandlers(IDeferredTommandHandlerRegistrar handle) => handle
         .ForTommand<TommandWhoseDeserializedIdentityCannotBeRead>((_, _) => Task.CompletedTask)
         .ForTommand<DeferredStep>((step, _) => throw new IntentionalHandlerFailureException(step.Number, 1))
         .ForTommand<NumberedExactlyOnceTommand>((tommand, _) => throw new IntentionalHandlerFailureException(tommand.Number, 1));

      protected override void ObserveAdministrationTevents(IAdministrationTeventObservationRegistrar observe) => observe
         .ForTevent((IAdministrationTevent tevent, IScopeResolver _) => _specification.ObserveAsync(tevent))
         .ForTevent((IAdministrationTeventsDropped dropped, IScopeResolver _) =>
         {
            _specification._noticeForAnyObserver.TrySetResult(dropped.EarliestDroppedAt);
            return Task.CompletedTask;
         })
         .ForTevent((ITessageMarkedFailed<IExactlyOnceTommand> mark, IScopeResolver _) =>
         {
            _specification._observedMarks.Update(it => it.Add((mark.TessageId, mark.MarkedFailedAt)));
            return Task.CompletedTask;
         });
   }
}
