using Compze.Abstractions;
using Compze.DependencyInjection.Abstractions;
using Compze.Internals.Testing;
using Compze.Must;
using Compze.Tests.Infrastructure;
using Compze.Tests.Infrastructure.Matrix;
using Compze.Tests.Infrastructure.XUnit;
using Compze.Threading;
using static Compze.Must.MustActions;

#pragma warning disable IDE1006 //Reviewed OK: Test Naming Styles

namespace Compze.Tests.Integration.Tessaging.EndpointHandOver;

///<summary>Building an exactly-once endpoint whose declaration says it hands over between processes, waiting the time each specification gives,<br/>
/// or declares work to run when asked to hand over.</summary>
public class Declaring_that_an_endpoint_hands_over_between_processes : UniversalTestBase
{
   readonly IDependencyInjectionContainer _root;

   public Declaring_that_an_endpoint_hands_over_between_processes()
   {
      var builder = TestEnv.DIContainer.CreateTestingContainerBuilder();
      builder.Registrar.CurrentTestsDbPoolIfNotCloneContainer();
      _root = builder.Build();
   }

   protected override async Task DisposeAsyncInternal() => await _root.DisposeAsync();

   [PCT] public void waiting_without_end_is_refused() =>
      Invoking(() => new VocabKeeperInstance(_root, new EntityId(Guid.NewGuid()), WaitTimeout.Infinite)).Must().Throw<ArgumentException>();

   [PCT] public void waiting_no_time_is_refused() =>
      Invoking(() => new VocabKeeperInstance(_root, new EntityId(Guid.NewGuid()), WaitTimeout.Zero)).Must().Throw<ArgumentException>();

   [PCT] public void declaring_work_when_asked_to_hand_over_without_handing_over_between_processes_is_refused_as_the_endpoint_is_built() =>
      Invoking(() => new VocabKeeperInstance(_root, new EntityId(Guid.NewGuid()), handOverWaitingAtMost: null, declaresWorkWhenAskedToHandOverWithoutHandingOver: true))
        .Must().Throw<InvalidOperationException>().Which.Message.Must().Contain("would never run");
}
