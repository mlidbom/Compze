using Microsoft.Extensions.Time.Testing;
using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.Internals.Testing;
using Compze.Must;
using Compze.Tessaging.Endpoints;
using Compze.Tessaging.Endpoints.ExactlyOnce;
using Compze.Tessaging.Hosting.Testing;
using Compze.Tessaging.TessageBus;
using Compze.Tessaging.TessageBus.AtLeastOnce;
using Compze.Tests.Infrastructure;
using Compze.Tests.Infrastructure.Matrix;
using Compze.Tests.Infrastructure.XUnit;
using Compze.Underscore;

#pragma warning disable IDE1006 //Reviewed OK: Test Naming Styles

namespace Compze.Tessaging.Specifications.AtLeastOnce;

///<summary>A nontransactional handler's only try fails, and the retry policy gives up at once, so the endpoint hands the tommand to<br/>
/// <see cref="TommandExecutionPolicy{TTommand}.OnGivingUp"/>, which keeps the <see cref="IGivingUpContext"/> it is handed.</summary>
public class When_an_endpoint_whose_container_registers_a_FakeTimeProvider_gives_up_on_a_tommand : UniversalTestBase
{
   const string TheTrysFailure = "The outside step failed.";
   static readonly TimeSpan Patience = TimeSpan.FromSeconds(30);
   readonly FakeTimeProvider _clock = new(new DateTimeOffset(2041, 1, 1, 0, 0, 0, TimeSpan.Zero));
   readonly IDependencyInjectionContainer _root = TestEnv.DIContainer.CreateTestingContainerBuilder()
      ._mutate(it => it.Registrar.CurrentTestsDbPoolWithOneConnectionPerDatabase()).Build();
   readonly TaskCompletionSource<IGivingUpContext> _givingUp = new(TaskCreationOptions.RunContinuationsAsynchronously);
   TestingEndpointHost? _host;
   IGivingUpContext _theContextOnGivingUpWasHanded = null!;

   protected override async Task InitializeAsyncInternal()
   {
      _host = CurrentTestsEndpointHost.Create(_root);
      var worker = _host.RegisterEndpoint(new Worker(this));
      await _host.StartAsync();
      await worker.ServiceLocator.Resolve<IIndependentTommandSender>().SendAsync(new OutsideStep(1));
      _theContextOnGivingUpWasHanded = await _givingUp.Task.WaitAsync(Patience);
      await _host.AwaitHandlingFailureOfAsync<OutsideStep>();
   }

   protected override async Task DisposeAsyncInternal()
   {
      try { if(_host != null) await _host.DisposeAsync(); }
      finally { await _root.DisposeAsync(); }
   }

   [PCT] public void OnGivingUp_is_handed_that_FakeTimeProvider_as_the_endpoints_clock() =>
      _theContextOnGivingUpWasHanded.TimeProvider.Must().ReferenceEqual(_clock);

   [PCT] public void OnGivingUp_is_handed_the_failure_of_the_tommands_last_try() =>
      _theContextOnGivingUpWasHanded.Failure.Message.Must().Be(TheTrysFailure);

   static TommandHandlerResult Fail(OutsideStep _) => throw new InvalidOperationException(TheTrysFailure);

   TommandHandlerResult KeepTheContext(OutsideStep _, IGivingUpContext givingUp)
   {
      _givingUp.TrySetResult(givingUp);
      return new TommandHandlerResult();
   }

   sealed class Worker(When_an_endpoint_whose_container_registers_a_FakeTimeProvider_gives_up_on_a_tommand specification) : ExactlyOnceEndpointDeclaration<Worker>, IEndpointIdentity
   {
      readonly When_an_endpoint_whose_container_registers_a_FakeTimeProvider_gives_up_on_a_tommand _specification = specification;
      public static string Name => "GivingUpOnOutsideSteps";
      public static EndpointId Id { get; } = new(Guid.Parse("5b0e2f4c-7a19-4d63-9c8e-1f3a6d27b845"));

      protected override void Declare(ExactlyOnceEndpointBuilder endpoint) => endpoint.Registrar.Register(Singleton.For<TimeProvider>().Instance(_specification._clock));
      protected override void RegisterComponents(IComponentRegistrar registrar) => registrar.RequireTessagingSpecificationTypeMappings();

      protected override void RegisterNonTransactionalAtLeastOnceTommandHandlers(INonTransactionalAtLeastOnceTommandHandlerRegistrar registrar) =>
         registrar.ForTommand(Fail, new TommandExecutionPolicy<OutsideStep>
         {
            CancelHandlingAttemptAfter = TimeSpan.FromMinutes(2), MaximumConcurrentHandlingAttempts = 1, RetryPolicy = RetryPolicy.GiveUpAfter(TimeSpan.Zero),
            OnGivingUp = _specification.KeepTheContext
         });
   }
}
