using System.Collections.Concurrent;
using System.Threading.Channels;
using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.Internals.SystemBX.ReflectionBX;
using Compze.Internals.Testing;
using Compze.Must;
using Compze.Tessaging.Administration;
using Compze.Tessaging.Endpoints;
using Compze.Tessaging.Endpoints.ExactlyOnce;
using Compze.Tessaging.Hosting.Testing;
using Compze.Tessaging.Specifications.ExactlyOnce;
using Compze.Tessaging.TessageBus;
using Compze.Tessaging.TessageBus.AtLeastOnce;
using Compze.Tests.Infrastructure;
using Compze.Tests.Infrastructure.Matrix;
using Compze.Tests.Infrastructure.XUnit;
using Compze.Threading;
using Compze.Threading.Testing;
using Compze.Underscore;

#pragma warning disable IDE1006 //Reviewed OK: Test Naming Styles

namespace Compze.Tessaging.Specifications.AtLeastOnce;

///<summary>An endpoint receives an <see cref="OutsideStep"/> it cannot deserialize. Retrying with the same<br/>
/// deployment cannot resolve the failure.</summary>
public abstract class When_an_endpoint_cannot_deserialize_an_at_least_once_tommand : UniversalTestBase
{
   static readonly TimeSpan TestTimeout = TimeSpan.FromSeconds(30);
   readonly IDependencyInjectionContainer _root = TestEnv.DIContainer.CreateTestingContainerBuilder()
      ._mutate(it => it.Registrar.CurrentTestsDbPoolWithOneConnectionPerDatabase()).Build();
   readonly Channel<int> _handled = Channel.CreateUnbounded<int>();
   readonly ConcurrentQueue<IAdministrationTevent> _administrationTevents = new();
   bool _onGivingUpRan;

   ///<summary>Passed through once by each administration tevent the endpoint's observer of every administration tevent observes.</summary>
   protected IThreadGate AdministrationTeventsGate { get; } = IThreadGate.NewOpen(WaitTimeout.Seconds(30), nameof(AdministrationTeventsGate));

   protected TestingEndpointHost Host { get; private set; } = null!;
   protected ExactlyOnceEndpoint Worker { get; private set; } = null!;
   protected OutsideStep UndeserializableStep { get; } = OutsideStep.CreateUndeserializable(1);

   ///<summary>The retry policy of the endpoint's handler of <see cref="OutsideStep"/>.</summary>
   protected abstract RetryPolicy RetryPolicy { get; }

   ///<summary>Whether the handler's <see cref="TommandExecutionPolicy{TTommand}.OnGivingUp"/> ran.</summary>
   protected bool OnGivingUpRan => _onGivingUpRan;

   ///<summary>The kind of each administration tevent the endpoint's observer of every administration tevent observed, in order:<br/>
   /// <c>ITessageHandlingAttemptFailed</c>, <c>ITessageMarkedFailed</c>, or else the tevent's class.</summary>
   protected IReadOnlyList<string> ObservedAdministrationTeventKinds =>
      [.._administrationTevents.Select(it => it switch
      {
         ITessageHandlingAttemptFailed => nameof(ITessageHandlingAttemptFailed),
         ITessageMarkedFailed => nameof(ITessageMarkedFailed),
         _ => it.GetType().Name
      })];

   protected async Task StartAndSendUndeserializableStepAsync()
   {
      Host = CurrentTestsEndpointHost.Create(_root);
      Worker = Host.RegisterEndpoint(new WorkerDeclaration(this));
      await Host.StartAsync();
      await SendAsync(UndeserializableStep);
   }

   protected async Task SendAsync(OutsideStep step) => await Worker.ServiceLocator.Resolve<IIndependentTommandSender>().SendAsync(step);

   protected Task<int> NextStepHandledAsync() => _handled.Reader.ReadAsync().AsTask().WaitAsync(TestTimeout);

   protected override async Task DisposeAsyncInternal()
   {
      try { await Host.DisposeWithoutAwaitingTessagesInFlightAsync(); }
      finally { await _root.DisposeAsync(); }
   }

   ///<summary>The retry policy gives up after five minutes. Deserialization fails permanently, so the endpoint marks the<br/>
   /// step failed on the first handling attempt and handles the next step.</summary>
   public class whose_retry_policy_gives_up_after_five_minutes : When_an_endpoint_cannot_deserialize_an_at_least_once_tommand
   {
      protected override RetryPolicy RetryPolicy => RetryPolicy.GiveUpAfter(TimeSpan.FromMinutes(5));

      FailedTessage _failedStep = null!;
      string _recordedFailureMessage = null!;
      int _nextHandledStep;

      protected override async Task InitializeAsyncInternal()
      {
         await StartAndSendUndeserializableStepAsync();
         _recordedFailureMessage = (await Host.AwaitHandlingFailureOfAsync<OutsideStep>(TestTimeout)).Exception.Message;
         _failedStep = (await Worker.ServiceLocator.Resolve<ITessagingAdministration>().ThisEndpoint.GetAsync(EndpointAdministration.FailedTessages)).FailedTessages.Single();
         await SendAsync(new OutsideStep(2));
         _nextHandledStep = await NextStepHandledAsync();
      }

      [PCT] public void the_endpoint_lists_the_step_failed() => _failedStep.Id.Must().Be(UndeserializableStep.Id);
      [PCT] public void after_one_failed_handling_attempt() => _failedStep.FailedHandlingAttempts.Must().Be(1);
      [PCT] public void whose_failure_is_the_deserializations() =>
         _failedStep.LastFailure.ExceptionType.Must().Be(typeof(IntentionalDeserializationFailureException).GetFullNameCompilable());
      [PCT] public void the_endpoint_marks_it_failed_with_the_failure_of_its_deserialization() =>
         _recordedFailureMessage.Must().Be(IntentionalDeserializationFailureException.OfATommandNoEndpointCanDeserialize().Message);
      [PCT] public void the_endpoints_observer_of_every_administration_tevent_observes_a_failed_handling_attempt_and_then_a_mark() =>
         ObservedAdministrationTeventKinds.Must().SequenceEqual([nameof(ITessageHandlingAttemptFailed), nameof(ITessageMarkedFailed)]);
      [PCT] public void OnGivingUp_does_not_run_as_there_is_no_step_to_pass_to_it() => OnGivingUpRan.Must().BeFalse();
      [PCT] public void the_endpoint_handles_a_step_sent_after() => _nextHandledStep.Must().Be(2);
   }

   ///<summary>With <see cref="RetryPolicy.RetryForever"/> the endpoint retries until a deployment can read the step.</summary>
   public class whose_retry_policy_retries_forever : When_an_endpoint_cannot_deserialize_an_at_least_once_tommand
   {
      protected override RetryPolicy RetryPolicy => RetryPolicy.RetryForever;

      IReadOnlyList<string> _observedAdministrationTeventKinds = [];

      protected override async Task InitializeAsyncInternal()
      {
         await StartAndSendUndeserializableStepAsync();
         await AdministrationTeventsGate.AwaitPassedThroughCountEqualToAsync(2, timeout: WaitTimeout.Seconds(30));
         _observedAdministrationTeventKinds = ObservedAdministrationTeventKinds;
      }

      [PCT] public void the_endpoint_retries_it_without_marking_it_failed() =>
         _observedAdministrationTeventKinds.Must().SequenceEqual([nameof(ITessageHandlingAttemptFailed), nameof(ITessageHandlingAttemptFailed)]);
   }

   TommandHandlerResult Handle(OutsideStep step)
   {
      _handled.Writer.TryWrite(step.Number);
      return new TommandHandlerResult();
   }

   TommandHandlerResult RecordOnGivingUpInvocation(OutsideStep _, IGivingUpContext __)
   {
      _onGivingUpRan = true;
      return new TommandHandlerResult();
   }

   async Task ObserveAdministrationTeventAsync(IAdministrationTevent tevent)
   {
      _administrationTevents.Enqueue(tevent);
      await AdministrationTeventsGate.AwaitPassThroughAsync();
   }

   sealed class WorkerDeclaration : ExactlyOnceEndpointDeclaration<WorkerDeclaration>, IEndpointIdentity
   {
      readonly When_an_endpoint_cannot_deserialize_an_at_least_once_tommand _specification;
      internal WorkerDeclaration(When_an_endpoint_cannot_deserialize_an_at_least_once_tommand specification) => _specification = specification;

      public static string Name => "StepsItCannotRead";
      public static EndpointId Id { get; } = new(Guid.Parse("8d3f6a21-4c7e-4b09-a5d2-e91f07c38b64"));

      protected override void RegisterComponents(IComponentRegistrar registrar) => registrar.RequireTessagingSpecificationTypeMappings();

      protected override void RegisterNonTransactionalAtLeastOnceTommandHandlers(INonTransactionalAtLeastOnceTommandHandlerRegistrar registrar) =>
         registrar.ForTommand(_specification.Handle, new TommandExecutionPolicy<OutsideStep>
         {
            CancelHandlingAttemptAfter = TimeSpan.FromMinutes(2), MaximumConcurrentHandlingAttempts = 1, RetryPolicy = _specification.RetryPolicy,
            OnGivingUp = _specification.RecordOnGivingUpInvocation
         });

      protected override void ObserveAdministrationTevents(IAdministrationTeventObservationRegistrar observe) => observe
         .ForTevent((IAdministrationTevent tevent, IScopeResolver _) => _specification.ObserveAdministrationTeventAsync(tevent));
   }
}
