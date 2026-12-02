using Compze.Abstractions.Time.Testing;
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

#pragma warning disable IDE1006 //Reviewed OK: Test Naming Styles

namespace Compze.Tessaging.Specifications.Administration;

public class Given_an_inbox_whose_deferred_tommands_fail : UniversalTestBase
{
   static readonly WaitTimeout Patience = WaitTimeout.Seconds(60);
   static readonly DateTime FirstMark = new(2026, 1, 1, 12, 0, 0, DateTimeKind.Utc);
   readonly IAwaitableThreadShared<HashSet<(TessageId, DateTime)>> _observedMarks = IAwaitableThreadShared.New(new HashSet<(TessageId, DateTime)>());
   readonly ManualUtcTimeSource _clock = new(FirstMark);
   readonly IThreadGate _marks = IThreadGate.NewOpen(Patience);
   readonly IThreadGate _observer = IThreadGate.NewOpen(Patience);
   readonly TaskCompletionSource<DateTime> _readFrom = new(TaskCreationOptions.RunContinuationsAsynchronously);
   readonly TaskCompletionSource<ITessageMarkedFailed> _firstMark = new(TaskCreationOptions.RunContinuationsAsynchronously);
   readonly TaskCompletionSource<DateTime> _noticeForAnyObserver = new(TaskCreationOptions.RunContinuationsAsynchronously);
   readonly IDependencyInjectionContainer _rootContainer = TestEnv.DIContainer.CreateTestingContainerBuilder()
                                                                 ._mutate(it => it.Registrar.CurrentTestsDbPoolIfNotCloneContainer())
                                                                 .Build();
   TestingEndpointHost? _host;
   Type _expectedFailure = typeof(IntentionalHandlerFailureException);
   ExactlyOnceEndpoint _endpoint = null!;

   IAdministrationNavigator Administration => _endpoint.ServiceLocator.Resolve<ITessagingAdministration>().ThisEndpoint;

   async Task StartAsync(int? queueCapacity = null)
   {
      _host = CurrentTestsEndpointHost.Create(_rootContainer);
      _endpoint = _host.RegisterEndpoint(new Declaration(this, queueCapacity));
      await _host.StartAsync();
   }

   [PCT] public async Task pages_keep_tied_marks_in_admission_order_and_a_refailed_row_can_reappear_at_its_new_time()
   {
      await StartAsync();
      var steps = Enumerable.Range(1, 101).Select(it => new DeferredStep(it)).ToArray();
      var other = new NumberedExactlyOnceTommand(44);
      await SendTogetherAsync([other, ..steps]);
      await _observedMarks.AwaitAsync(it => it.Contains((steps[^1].Id, FirstMark)), timeout: Patience);

      //Admit the oldest mark last, so ordering by inbox row alone gives a different answer.
      _clock.UtcNow = FirstMark.AddMinutes(-1);
      var oldest = new DeferredStep(0);
      await SendTogetherAsync([oldest]);
      await _observedMarks.AwaitAsync(it => it.Contains((oldest.Id, _clock.UtcNow)), timeout: Patience);

      var all = await Administration.GetAsync(EndpointAdministration.FailedTessages);
      all.FailedTessages.Select(it => it.Id).Must().SequenceEqual([oldest.Id, other.Id, ..steps.Take(98).Select(it => it.Id)]);
      var rest = await Administration.GetAsync(all.Next!);
      rest.FailedTessages.Select(it => it.Id).Must().SequenceEqual(steps.Skip(98).Select(it => it.Id));
      rest.Next.Must().BeNull();

      var typed = await Administration.GetAsync(EndpointAdministration.FailedTessagesOf<DeferredStep>());
      typed.FailedTessages.Select(it => it.Tessage.Number).Must().SequenceEqual(Enumerable.Range(0, 100));

      _clock.UtcNow = FirstMark.AddMinutes(1);
      await Administration.PostAsync(typed.FailedTessages[0].Retry);
      await _observedMarks.AwaitAsync(it => it.Contains((oldest.Id, _clock.UtcNow)), timeout: Patience);
      var next = await Administration.GetAsync(typed.Next!);
      next.FailedTessages.Select(it => it.Tessage.Number).Must().SequenceEqual([100, 101, 0]);
      next.FailedTessages[^1].MarkedFailedUtc.Must().Be(_clock.UtcNow);
      next.Next.Must().BeNull();
   }

   [PCT] public async Task an_observer_whose_queue_also_dropped_the_notices_can_read_from_its_earliest_missed_mark()
   {
      await StartAsync(queueCapacity: 3);
      _observer.Close();
      await SendTogetherAsync([new DeferredStep(1)]);
      await _observer.AwaitQueueLengthEqualToAsync(1, Patience);
      await _marks.AwaitPassedThroughCountEqualToAsync(1, Patience);

      //The first try is in the observer. The first mark and both tevents of the second step fill its three slots.
      await SendTogetherAsync([new DeferredStep(2)]);
      await _marks.AwaitPassedThroughCountEqualToAsync(2, Patience);
      _clock.UtcNow = FirstMark.AddMinutes(2);
      await SendTogetherAsync([new DeferredStep(3)]);
      await _marks.AwaitPassedThroughCountEqualToAsync(3, Patience);
      //The later drop represents an earlier mark, as can happen when a restart republishes old marks.
      _clock.UtcNow = FirstMark.AddMinutes(1);
      await SendTogetherAsync([new DeferredStep(4)]);
      await _marks.AwaitPassedThroughCountEqualToAsync(4, Patience);
      _clock.UtcNow = FirstMark.AddDays(1);
      _observer.Open();

      var readFrom = await _readFrom.Task.WaitAsync(TimeSpan.FromSeconds(30));
      readFrom.Must().Be(FirstMark.AddMinutes(1));
      var missed = await Administration.GetAsync(EndpointAdministration.FailedTessagesOf<DeferredStep>(readFrom));
      missed.FailedTessages.Select(it => it.Tessage.Number).Must().SequenceEqual([4, 3]);
   }

   [PCT] public async Task a_dropped_mark_republished_on_restart_retains_the_original_mark_time()
   {
      await StartAsync();
      await SendTogetherAsync([new DeferredStep(1), new DeferredStep(2), new DeferredStep(3), new DeferredStep(4)]);
      await _marks.AwaitPassedThroughCountEqualToAsync(4, Patience);
      await DisposeHostWithFailedTriesAsync();

      _clock.UtcNow = FirstMark.AddYears(1);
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
      var reader = otherEndpoint.ServiceLocator.Resolve<ITessagingAdministration>().ThisEndpoint;
      var tuery = EndpointAdministration.FailedTessagesOf<IExactlyOnceTommand>();
      (await reader.GetAsync(tuery)).FailedTessages.Must().BeEmpty();

      var step = new DeferredStep(1);
      await SendTogetherAsync([step]);
      await _marks.AwaitPassedThroughCountEqualToAsync(1, Patience);
      (await reader.GetAsync(tuery)).FailedTessages.Select(it => it.Id).Must().SequenceEqual([step.Id]);
   }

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
         _observedMarks.Update(it => it.Add((marked.TessageId, marked.MarkedFailedUtc)));
         _firstMark.TrySetResult(marked);
      }
      if(tevent is IAdministrationTeventsMayHaveBeenMissed missed) _readFrom.TrySetResult(missed.ReadFailedTessagesFromUtc);
   }

   protected override async Task DisposeAsyncInternal()
   {
      _observer.Open();
      try
      {
         if(_host != null) await DisposeHostWithFailedTriesAsync();
      }
      finally
      {
         await _rootContainer.DisposeAsync();
      }
   }

   async Task DisposeHostWithFailedTriesAsync()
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
         endpoint.UseFailureMarkTimeSource(_specification._clock);
         if(_queueCapacity is {} capacity) endpoint.LimitAdministrationTeventQueuesTo(capacity);
      }

      protected override void RegisterComponents(IComponentRegistrar registrar) => registrar.RequireTessagingSpecificationTypeMappings();

      protected override void RegisterDeferredTommandHandlers(IDeferredTommandHandlerRegistrar handle) => handle
         .ForTommand<TommandWhoseDeserializedIdentityCannotBeRead>((_, _) => Task.CompletedTask)
         .ForTommand<DeferredStep>((step, _) => throw new IntentionalHandlerFailureException(step.Number, 1))
         .ForTommand<NumberedExactlyOnceTommand>((tommand, _) => throw new IntentionalHandlerFailureException(tommand.Number, 1));

      protected override void ObserveAdministrationTevents(IAdministrationTeventObservationRegistrar observe) => observe
         .ForTevent((IAdministrationTevent tevent, IScopeResolver _) => _specification.ObserveAsync(tevent))
         .ForTevent((IAdministrationTeventsMayHaveBeenMissed missed, IScopeResolver _) =>
         {
            _specification._noticeForAnyObserver.TrySetResult(missed.ReadFailedTessagesFromUtc);
            return Task.CompletedTask;
         })
         .ForTevent((ITessageMarkedFailed<IExactlyOnceTommand> _, IScopeResolver _) => _specification._marks.AwaitPassThroughAsync());
   }
}
