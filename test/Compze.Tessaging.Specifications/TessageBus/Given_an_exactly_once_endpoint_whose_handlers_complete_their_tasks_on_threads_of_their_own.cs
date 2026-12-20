using Compze.Tests.Infrastructure.Matrix;
using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.Must;
using Compze.Tessaging.Endpoints;
using Compze.Tessaging.Endpoints.ExactlyOnce;
using Compze.Tessaging.Hosting.Testing;
using Compze.Tessaging.TessageBus;
using Compze.Tessaging.TessageTypes;
using Compze.Tests.Infrastructure;
using Compze.Tests.Infrastructure.XUnit;
using Compze.Threading;
using Compze.Threading.Testing;
using Compze.UnitOfWork;

#pragma warning disable IDE1006 //Reviewed OK: Test Naming Styles

namespace Compze.Tessaging.Specifications.TessageBus;

///<summary>An exactly-once endpoint whose handlers run blocking work on a thread of their own and await it, so that they complete<br/>
/// their tasks on that thread, and another exactly-once endpoint that publishes to it. What the endpoint does after such a handler,<br/>
/// the next handler and the commit of the handling's unit of work, runs on the thread pool, not on the thread the handler<br/>
/// completed on: such a thread may end meanwhile, and Windows cancels the I/O a thread began when it ends.</summary>
///<remarks>The blocking work takes a tenth of a second, so that the handler's await has registered its continuation before the<br/>
/// work's task completes, and the handler resumes on the work's thread. The work's thread is started as code outside Compze may start<br/>
/// one, through the BCL, whose task runs its continuations on that thread: <see cref="Task.RunOnDedicatedThreadAsync(Action)"/>'s<br/>
/// task runs them on the thread pool, and the handler would complete its task there.</remarks>
public abstract class Given_an_exactly_once_endpoint_whose_handlers_complete_their_tasks_on_threads_of_their_own : UniversalTestBase
{
   static readonly WaitTimeout HandlingTimeout = WaitTimeout.Seconds(30);
   static readonly TimeSpan HowLongTheBlockingWorkTakes = TimeSpan.FromMilliseconds(100);

   readonly TestingEndpointHost _host = CurrentTestsEndpointHost.Create();
   readonly ExactlyOnceEndpoint _endpoint;
   readonly ExactlyOnceEndpoint _otherEndpoint;

   protected Given_an_exactly_once_endpoint_whose_handlers_complete_their_tasks_on_threads_of_their_own()
   {
      _endpoint = _host.RegisterEndpoint(new TheEndpoint(this));
      _otherEndpoint = _host.RegisterEndpoint(new TheOtherEndpoint());
   }

   ///<summary>Passed through once by each tessage handled, as its handling's unit of work commits.</summary>
   IThreadGate HandledGate { get; } = IThreadGate.NewOpen(HandlingTimeout, nameof(HandledGate));

   protected bool? TheHandlingCommittedOnAThreadPoolThread { get; private set; }
   protected bool? TheSecondHandlerRanOnAThreadPoolThread { get; private set; }

   protected override async Task InitializeAsyncInternal()
   {
      await _host.StartAsync();
      await _host.AwaitEndpointsHaveDiscoveredEachOtherAsync();
   }

   protected override async Task DisposeAsyncInternal() => await _host.DisposeAsync();

   protected async Task SendInAUnitOfWorkAsync(IExactlyOnceTommand tommand) =>
      await _endpoint.ServiceLocator.Resolve<IScopeFactory>().ExecuteUnitOfWorkAsync(async unitOfWork =>
         await unitOfWork.Resolve<IUnitOfWorkTommandSender>().SendAsync(tommand, CancellationToken.None));

   protected async Task PublishFromTheOtherEndpointAsync(IExactlyOnceTevent tevent) =>
      await _otherEndpoint.ServiceLocator.Resolve<IIndependentTeventPublisher>().PublishAsync(tevent);

   protected async Task AwaitHandledAsync() => await HandledGate.AwaitPassedThroughCountEqualToAsync(1, timeout: HandlingTimeout);

   async Task CompleteOnAThreadOfItsOwnAsync(IUnitOfWorkResolver unitOfWork)
   {
      unitOfWork.OnCommittedSuccessfully(() =>
      {
         TheHandlingCommittedOnAThreadPoolThread = Thread.CurrentThread.IsThreadPoolThread;
         HandledGate.AwaitPassThrough();
      });
      await Task.Factory.StartNew(() => Thread.Sleep(HowLongTheBlockingWorkTakes), CancellationToken.None, TaskCreationOptions.LongRunning, TaskScheduler.Default);
   }

   Task RecordTheThreadOfTheSecondHandler()
   {
      TheSecondHandlerRanOnAThreadPoolThread = Thread.CurrentThread.IsThreadPoolThread;
      return Task.CompletedTask;
   }

   public class when_a_unit_of_work_sends_it_a_step_whose_deferred_handler_completes_on_a_thread_of_its_own
      : Given_an_exactly_once_endpoint_whose_handlers_complete_their_tasks_on_threads_of_their_own
   {
      protected override async Task InitializeAsyncInternal()
      {
         await base.InitializeAsyncInternal();
         await SendInAUnitOfWorkAsync(new StepWhoseHandlerCompletesOnAThreadOfItsOwn());
         await AwaitHandledAsync();
      }

      [PCT] public void the_handling_commits_on_a_thread_pool_thread() => TheHandlingCommittedOnAThreadPoolThread.Must().Be(true);
   }

   public class when_the_other_endpoint_publishes_a_tevent_whose_first_handler_completes_on_a_thread_of_its_own
      : Given_an_exactly_once_endpoint_whose_handlers_complete_their_tasks_on_threads_of_their_own
   {
      protected override async Task InitializeAsyncInternal()
      {
         await base.InitializeAsyncInternal();
         await PublishFromTheOtherEndpointAsync(new TeventWhoseFirstHandlerCompletesOnAThreadOfItsOwn());
         await AwaitHandledAsync();
      }

      [PCT] public void the_second_handler_runs_on_a_thread_pool_thread() => TheSecondHandlerRanOnAThreadPoolThread.Must().Be(true);
      [PCT] public void the_handling_commits_on_a_thread_pool_thread() => TheHandlingCommittedOnAThreadPoolThread.Must().Be(true);
   }

   class TheOtherEndpoint : ExactlyOnceEndpointDeclaration<TheOtherEndpoint>, IEndpointIdentity
   {
      public static string Name => "OwnThreadHandlersPublisher";
      public static EndpointId Id => new(Guid.Parse("1A4D2313-FE38-4DC9-BB5C-4B481F5DF09F"));

      protected override void RegisterComponents(IComponentRegistrar registrar) => registrar.RequireTessagingSpecificationTypeMappings();
   }

   class TheEndpoint : ExactlyOnceEndpointDeclaration<TheEndpoint>, IEndpointIdentity
   {
      public static string Name => "OwnThreadHandlers";
      public static EndpointId Id => new(Guid.Parse("FE4DF9FD-0C49-4B88-B91D-173037817A56"));

      readonly Given_an_exactly_once_endpoint_whose_handlers_complete_their_tasks_on_threads_of_their_own _specification;
      internal TheEndpoint(Given_an_exactly_once_endpoint_whose_handlers_complete_their_tasks_on_threads_of_their_own specification) => _specification = specification;

      protected override void RegisterComponents(IComponentRegistrar registrar) => registrar.RequireTessagingSpecificationTypeMappings();

      protected override void RegisterDeferredTommandHandlers(IDeferredTommandHandlerRegistrar handle) => handle
         .ForTommand((StepWhoseHandlerCompletesOnAThreadOfItsOwn _, IUnitOfWorkResolver unitOfWork) => _specification.CompleteOnAThreadOfItsOwnAsync(unitOfWork));

      protected override void RegisterExactlyOnceTeventHandlers(IExactlyOnceTeventHandlerRegistrar handle) => handle
         .ForTevent((ITaskCompletionTevent.WhoseFirstHandlerCompletesOnAThreadOfItsOwn _, IUnitOfWorkResolver unitOfWork) => _specification.CompleteOnAThreadOfItsOwnAsync(unitOfWork))
         .ForTevent((ITaskCompletionTevent.WhoseFirstHandlerCompletesOnAThreadOfItsOwn _, IUnitOfWorkResolver _) => _specification.RecordTheThreadOfTheSecondHandler());
   }
}
