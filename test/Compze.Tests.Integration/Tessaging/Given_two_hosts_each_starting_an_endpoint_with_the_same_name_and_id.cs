using Compze.Tessaging.Endpoints;
using Compze.DbPool;
using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.Tests.Infrastructure.Matrix;
using Compze.Internals.Testing;
using Compze.Must;
using Compze.Tessaging.Endpoints.ExactlyOnce;
using Compze.Tessaging.Endpoints.Exceptions;
using Compze.Tessaging.Hosting.Testing;
using Compze.Tests.Infrastructure;
using Compze.Tests.Infrastructure.Sql;
using Compze.Tests.Infrastructure.XUnit;
using static Compze.Must.MustActions;

#pragma warning disable IDE1006 //Reviewed OK: Test Naming Styles

namespace Compze.Tests.Integration.Tessaging;

///<summary>An endpoint runs in exactly one process at a time, enforced by the endpoint catalog's process lock in the domain<br/>
/// database: the lock is exclusivity a live holder holds — never a time-bounded lease — so while an instance runs, a second<br/>
/// instance claiming the same endpoint is refused immediately and loudly at startup, naming the endpoint and the holder<br/>
/// (<see cref="EndpointAlreadyRunningInAnotherProcessException"/>), under any load: no pause or slowdown can make the<br/>
/// holder look dead. The endpoints share one domain database because the testing host keys the database by the<br/>
/// <see cref="EndpointId"/>. The first host has started the endpoint.</summary>
public abstract class Given_two_hosts_each_starting_an_endpoint_with_the_same_name_and_id : UniversalTestBase
{
   readonly IDependencyInjectionContainer _rootContainer;
   readonly TestingEndpointHost _firstHost;
   readonly ExactlyOnceEndpoint _runningEndpoint;

   protected Given_two_hosts_each_starting_an_endpoint_with_the_same_name_and_id()
   {
      //One root container shared by both hosts: the database pool lives in it, so both endpoints' declarations resolve the
      //endpoint id's connection string to the one domain database the lock is contested in - the host-rebuild idiom's setup.
      _rootContainer = TestEnv.DIContainer.CreateTestingContainerBuilder()
                              ._mutate(it => it.Registrar.CurrentTestsDbPoolIfNotCloneContainer())
                              .Build();
      _firstHost = CurrentTestsEndpointHost.Create(_rootContainer);
      _runningEndpoint = RegisterTheContestedEndpointWith(_firstHost);
   }

   static ExactlyOnceEndpoint RegisterTheContestedEndpointWith(TestingEndpointHost host) =>
      host.RegisterEndpoint(new ContestedEndpointDeclaration());

   class ContestedEndpointDeclaration : ExactlyOnceEndpointDeclaration<ContestedEndpointDeclaration>, IEndpointIdentity
   {
      public static string Name => "Contested";
      public static EndpointId Id => new(Guid.Parse("7D4B2E19-8A6C-4F53-9B07-E12A85C4D3F6"));

      protected override void RegisterComponents(IComponentRegistrar registrar) => registrar.RequireIntegrationTestTypeMappings();
   }

   protected override async Task InitializeAsyncInternal() => await _firstHost.StartAsync();

   protected override async Task DisposeAsyncInternal()
   {
      await _firstHost.DisposeAsync();
      await _rootContainer.DisposeAsync();
   }

   ///<summary>The second host starts the endpoint, which the first host runs. The host reports its endpoints' start failures as one<br/>
   /// <see cref="AggregateException"/>, since several endpoints can fail one start phase: its one inner exception is the refusal.</summary>
   public class when_the_second_host_starts : Given_two_hosts_each_starting_an_endpoint_with_the_same_name_and_id
   {
      readonly TestingEndpointHost _secondHost;
      Exception _refusal = null!;

      public when_the_second_host_starts()
      {
         _secondHost = CurrentTestsEndpointHost.Create(_rootContainer);
         RegisterTheContestedEndpointWith(_secondHost);
      }

      protected override async Task InitializeAsyncInternal()
      {
         await base.InitializeAsyncInternal();
         var startFailure = (await InvokingAsync(async () => await _secondHost.StartAsync()).Must().ThrowAsync<AggregateException>()).Which;
         _refusal = startFailure.Flatten().InnerExceptions.Single();
      }

      protected override async Task DisposeAsyncInternal()
      {
         await _secondHost.DisposeAsync();
         await base.DisposeAsyncInternal();
      }

      ///<summary>The domain database the endpoints share, and its server, as a connection to it names them.</summary>
      string TheDomainDatabase => _rootContainer.RootResolver.Resolve<IDbPool>().DatabaseFor(ContestedEndpointDeclaration.Id.ToString()).NameOnItsServer();

      [PCT] public void its_start_fails_with_an_EndpointAlreadyRunningInAnotherProcessException() =>
         _refusal.Must().BeAssignableTo<EndpointAlreadyRunningInAnotherProcessException>();

      [PCT] public void the_refusal_says_the_endpoint_named_is_already_running_in_another_process() =>
         _refusal.Message.Must().Contain($"Endpoint '{ContestedEndpointDeclaration.Name}' ({ContestedEndpointDeclaration.Id}) is already running in another process");

      [PCT] public void the_refusal_names_the_domain_database_holding_the_endpoints_process_lock_and_its_server_as_a_connection_to_it_names_them() =>
         _refusal.Message.Must().Contain($"its process lock in the domain database {TheDomainDatabase} is held for running the endpoint");

      [PCT] public void the_refusal_names_the_live_holder_its_process_its_machine_and_since_when() =>
         _refusal.Message.Must().Contain($"held for running the endpoint {ContestedEndpointDeclaration.Name}, by process {Environment.ProcessId}")
                 .Contain($"on {Environment.MachineName}, since");

      [PCT] public void the_running_endpoint_runs_on() => _runningEndpoint.IsRunning.Must().BeTrue();

      ///<summary>The second host, whose endpoint never took anything, is then disposed. The running endpoint's own clean disposal in teardown,<br/>
      /// with no exception of a lost lock, is the proof that the lock stayed with its live holder.</summary>
      public class and_the_second_host_is_then_disposed : when_the_second_host_starts
      {
         protected override async Task InitializeAsyncInternal()
         {
            await base.InitializeAsyncInternal();
            await _secondHost.DisposeAsync();
         }

         [PCT] public void the_running_endpoint_runs_on_undisturbed() => _runningEndpoint.IsRunning.Must().BeTrue();
      }
   }
}
