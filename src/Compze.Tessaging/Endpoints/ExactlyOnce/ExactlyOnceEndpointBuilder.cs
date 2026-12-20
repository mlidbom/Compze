using Compze.Tessaging.Engine.HandlerRegistration._private;
using Compze.Contracts;
using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.Tessaging._private.EndpointCatalog;
using Compze.Tessaging._private.SystemBX.ThreadingBX;
using Compze.Tessaging.TessageBus._private.Inbox;
using Compze.Tessaging.TessageBus._private.Outbox;
using Compze.Tessaging._internal.SqlLayer;
using Compze.Tessaging._private.SqlLayer;
using Compze.Tessaging.TessageBus;
using Compze.Tessaging.TessageBus.AtLeastOnce;
using Compze.Tessaging.Typermedia;
using Compze.Tessaging.TessageBus._private.AtLeastOnce;
using Compze.Tessaging.TessageBus._private;
using Compze.Tessaging.TessageTypes;
using Compze.Threading;

namespace Compze.Tessaging.Endpoints.ExactlyOnce;

///<summary>The <see cref="EndpointBuilder"/> an <see cref="ExactlyOnceEndpoint"/> is built through — everything the base<br/>
/// declares, plus the domain database this endpoint joins (<see cref="ConfigurePersistence"/>): the<br/>
/// durable vertical — inbox, outbox, durably stored known peers — lives in it, and its atomicity <em>is</em> its co-location with<br/>
/// the domain data the endpoint's executions touch. Declared through a database package's named extensions, such as<br/>
/// <c>PgSqlDomainDatabase(...)</c> and <c>PgSqlTessagingSqlLayer()</c>, which register the engine pairing — the connection pool, the<br/>
/// type-id interner, and Tessaging's sql layers for that engine.</summary>
public sealed class ExactlyOnceEndpointBuilder : EndpointBuilder
{
   Action<IComponentRegistrar>? _registerDomainDatabase;
   ExactlyOnce.RetryPolicy? _retryPolicy;
   DirectoryInfo? _folderOfTheTommandRunnerLocks;
   DirectoryInfo? _folderOfTheTommandRunnerLocksOfTests;
   WaitTimeout? _handOverWaitingAtMost;
   Func<IAtLeastOnceTessage, OrderingPartitionId?>? _orderingPartitionOf;
   readonly List<Func<IRootResolver, CancellationToken, Task>> _workWhenClaimed = [];
   readonly List<Func<IRootResolver, CancellationToken, Task>> _workWhenAskedToHandOver = [];

   ///<summary>Has a testing host store the endpoint's tommand runner locks in <paramref name="folder"/>, unless the endpoint declares a folder of<br/>
   /// its own with <see cref="StoreTommandRunnerLocksIn"/>: the host's environment configures the endpoint before the endpoint declares itself.</summary>
   internal void KeepTheTommandRunnerLocksOfTestsIn(DirectoryInfo folder)
   {
      AssertStillComposing();
      _folderOfTheTommandRunnerLocksOfTests = folder;
   }

   internal ExactlyOnceEndpointBuilder(IContainerBuilder containerBuilder, EndpointConfiguration configuration) : base(containerBuilder, configuration) {}

   ///<summary>Declares how the endpoint retries a tessage whose handling fails, and when it gives up, marks the tessage failed<br/>
   /// and goes on with the tessages behind it: see <see cref="ExactlyOnce.RetryPolicy"/>. Declared at most once; an endpoint<br/>
   /// that declares nothing gives up after 5 minutes of retrying.</summary>
   public ExactlyOnceEndpointBuilder RetryPolicy(RetryPolicy policy)
   {
      AssertStillComposing();
      State.Assert(_retryPolicy is null, () => "The endpoint already declared its retry policy — an endpoint has exactly one.");
      _retryPolicy = policy;
      return this;
   }

   ///<summary>Declares the endpoint's ordering partitioner: <paramref name="orderingPartitionOf"/> returns the ordering partition a<br/>
   /// tessage belongs to, or null to decline it. The endpoint's inbox handles the tessages of one ordering partition one at a time,<br/>
   /// in the order it admitted them, and different ordering partitions at the same time, up to 20 tessages at once. A tessage that<br/>
   /// keeps failing blocks its own ordering partition. Declared at most once; an endpoint that declares none handles every tessage<br/>
   /// that keeps its place in the handling order one at a time (<see cref="HandlingOrder.AsAdmitted"/>).</summary>
   ///<remarks>A tessage it declines keeps its place among all the others: it is handled once every tessage admitted before it<br/>
   /// that keeps its place is, alone, and those admitted after it wait for it. So declaring a partitioner gives up only the order<br/>
   /// between tessages of different ordering partitions. It isn't called for a tessage whose handlers all gave up their place<br/>
   /// (<see cref="HandlingOrder.None"/>).</remarks>
   ///<remarks>It is called for an at-least-once tommand of a non-transactional handler too<br/>
   /// (<see cref="RegisterNonTransactionalAtLeastOnceTommandHandlers"/>). One it puts in a partition keeps its place<br/>
   /// there until it is handled or marked failed, its waits between attempts included: the tessages of its partition admitted<br/>
   /// after it wait for it. Its handling attempts count against its registration's <see cref="TommandExecutionPolicy{TTommand}.MaximumConcurrentHandlingAttempts"/>,<br/>
   /// and its waits against nothing. One it declines keeps no place, as without a partitioner.</remarks>
   ///<remarks><paramref name="orderingPartitionOf"/> gets a tommand, or a tevent without its publisher's wrapper. It must return the<br/>
   /// same for the same tessage for as long as the process runs, read nothing but the tessage, and not throw: the inbox calls it<br/>
   /// once for each tessage, as the tessage takes its place in the handling order. Should it throw, it is broken, and the endpoint<br/>
   /// stops, on a fatal failure (<see cref="IEndpoint.Stopped"/>). A tessage whose body the endpoint can't read isn't given to it:<br/>
   /// it keeps the place of one declined, and is marked failed at its first handling attempt. Handlers of different ordering partitions<br/>
   /// run at the same time, so what they share in memory needs locking.</remarks>
   public ExactlyOnceEndpointBuilder PartitionTheHandlingOrderBy(Func<IAtLeastOnceTessage, OrderingPartitionId?> orderingPartitionOf)
   {
      //review-naming: PartitionTheHandlingOrderBy, and its parameter orderingPartitionOf: put to Magnus on topic
      //   7d123507fdf24e51ba7681154c449938 ("Order per key: the public API's snames").
      AssertStillComposing();
      State.Assert(_orderingPartitionOf is null, () => "The endpoint already declared its ordering partitioner: an endpoint has one, which is called for every tessage.");
      _orderingPartitionOf = orderingPartitionOf;
      return this;
   }

   ///<summary>Declares the folder in which the endpoint stores its tommand runner lock domain: the operating-system locks that let one process<br/>
   /// on the machine at a time run the endpoint's nontransactional at-least-once tommands against a store, and the domain's id, which the<br/>
   /// endpoint's database records while a process runs them. Declared at most once; an endpoint that declares nothing stores them in<br/>
   /// <c>Compze/TommandRunners</c> in the local application data folder of the account running it.</summary>
   ///<remarks>Every process that may run the same endpoint against the same store on the machine must name the same folder, or none: a process<br/>
   /// naming another is in another lock domain, and the endpoint's database denies it the tommands while the first one's generation is open.</remarks>
   ///<remarks>The folder must persist across restarts: losing it loses the domain's id, and a generation left open by a process that died can then<br/>
   /// only be closed by administrative recovery. Nothing may clean it of files in use. Name it where the account's local application data isn't<br/>
   /// on a persistent volume, or where a program gives its components the folders they store files in.</remarks>
   public ExactlyOnceEndpointBuilder StoreTommandRunnerLocksIn(DirectoryInfo folder)
   {
      AssertStillComposing();
      State.Assert(_folderOfTheTommandRunnerLocks is null, () => "The endpoint already declared the folder of its tommand runner locks: an endpoint stores them in one.");
      _folderOfTheTommandRunnerLocks = folder;
      return this;
   }

   ///<summary>Declares deferred tommand handlers through the <see cref="IDeferredTommandHandlerRegistrar"/>: handlers that never<br/>
   /// run in their sender's unit of work. The endpoint's inbox handles each tommand sent to one in a unit of work of its own,<br/>
   /// once the sender has committed, whether this endpoint sent it or another did. Only an exactly-once endpoint has them,<br/>
   /// since only it has an inbox.</summary>
   public ExactlyOnceEndpointBuilder RegisterDeferredTessageBusHandlers(Action<IDeferredTommandHandlerRegistrar> register)
   {
      //review-naming: RegisterDeferredTessageBusHandlers, after Magnus's choice of Deferred (2026-11-27).
      AssertStillComposing();
      HandlerRegistrar.RunCallback<DeferredTessageBusHandlerRegistrar>(new(HandlerRegistrations), register);
      return this;
   }

   ///<summary>Registers handlers whose outside work runs after a short committed claim. Their returned tessages commit
   /// together with the inbox outcome.</summary>
   public ExactlyOnceEndpointBuilder RegisterNonTransactionalAtLeastOnceTommandHandlers(Action<INonTransactionalAtLeastOnceTommandHandlerRegistrar> register)
   {
      AssertStillComposing();
      HandlerRegistrar.RunCallback<NonTransactionalTommandHandlerRegistrar>(new(HandlerRegistrations), register);
      return this;
   }

   ///<summary>Has the endpoint hand over between its processes, as when a new version of the application replaces the running one: a new<br/>
   /// process's start requests the endpoint from the process that runs it, and waits at most <paramref name="waitingAtMost"/> for it.<br/>
   /// Once running, the endpoint hands itself over when another process requests it: it runs the work declared with <see cref="WhenAskedToHandOver"/>,<br/>
   /// then stops, as <see cref="IEndpoint.StopAsync"/> does, disposes its container, then releases its process lock, and<br/>
   /// <see cref="IEndpoint.Stopped"/> completes. So the new process finds free whatever the old one's container held, such as a memory image<br/>
   /// state store, once its start holds the endpoint. Declared at most once.</summary>
   ///<remarks>Every process of the endpoint that should take it over, or give it up, declares it: a process that doesn't is rejected at once<br/>
   /// while another runs the endpoint, and receives no request, as it doesn't watch for one. Requesting and watching work through the endpoint's<br/>
   /// domain database, so the processes may run on different machines.</remarks>
   ///<remarks><paramref name="waitingAtMost"/> is positive and finite, and must cover the running process's whole hand-over: the work it<br/>
   /// runs when requested to hand over, its stop's 30 seconds to drain, and its container's disposal, which waits for writes still under way, with up to two<br/>
   /// minutes of its own. A start whose wait runs out first fails, with <see cref="Exceptions.EndpointAlreadyRunningInAnotherProcessException"/>,<br/>
   /// naming the process that still runs the endpoint. While another process requests the endpoint, a start waits for that request to end before<br/>
   /// it makes its own, within the same wait. Cancelling the start's token ends the wait.</remarks>
   ///<remarks>On a request, the endpoint notifies the registries of its successor as it retracts its address, as <see cref="IEndpoint.HandOverToASuccessorAsync"/><br/>
   /// does, giving it <paramref name="waitingAtMost"/> to announce the endpoint: as long as the successor waits for the endpoint. A client<br/>
   /// that looks the endpoint up meanwhile waits for the successor rather than find the endpoint gone.</remarks>
   ///<remarks>The endpoint disposes its container on a thread-pool thread. An application whose components are bound to one thread, such as<br/>
   /// a UI thread, can't have its endpoint hand over.</remarks>
   public ExactlyOnceEndpointBuilder HandsOverBetweenProcesses(WaitTimeout waitingAtMost)
   {
      //review-naming: HandsOverBetweenProcesses, and its parameter waitingAtMost (design study, topic adf313065cef41478d1a9e7dea3364ba).
      AssertStillComposing();
      State.Assert(_handOverWaitingAtMost is null, () => "The endpoint already declared that it hands over between processes: it declares it once.");
      Argument.Assert(!waitingAtMost.IsInfinite && waitingAtMost.Value > TimeSpan.Zero,
                      () => "A start that requests the endpoint waits for the process running it to stop and hand it over: as long as that process's whole stop may take, and no longer. "
                          + "So it waits some time, and not without end, which would hide a process that never hands over, such as one that doesn't declare it, and keep every other process that requests it meanwhile waiting behind it.");
      _handOverWaitingAtMost = waitingAtMost;
      return this;
   }

   ///<summary>Runs <paramref name="work"/> as the endpoint starts, once it has claimed the endpoint: work that must run while this process<br/>
   /// alone runs the endpoint, and before the endpoint handles anything or listens, such as a memory image state store's first load. Several<br/>
   /// run in the order declared. A <paramref name="work"/> that throws fails the start, which then stops the endpoint.</summary>
   ///<remarks><paramref name="work"/> gets the endpoint's resolver and the start's cancellation token, which a concurrent stop cancels too.</remarks>
   ///<remarks>It runs once the endpoint has loaded the peers it has discovered and its storage is ready, so what it publishes or sends in a unit<br/>
   /// of work is delivered as from any other: exactly once, in order, and the tommands the endpoint sends itself behind what its previous<br/>
   /// process left unhandled. But the endpoint discovers its peers anew only once it has started: a tevent the work publishes reaches the<br/>
   /// subscribers the endpoint has discovered before, and a tommand it sends binds to a handler the endpoint has discovered before, or else waits out the<br/>
   /// endpoint's handler-availability timeout and fails.</remarks>
   public ExactlyOnceEndpointBuilder WhenClaimed(Func<IRootResolver, CancellationToken, Task> work)
   {
      //review-naming: WhenClaimed, and its parameter work (design study, topic adf313065cef41478d1a9e7dea3364ba). It was OnceClaimed, which
      //   reads as "one time" as well as "as soon as" (compze-owner-rep's review, 2026-12-10). Others weighed: AfterClaiming, BeforeServing.
      AssertStillComposing();
      _workWhenClaimed.Add(work);
      return this;
   }

   ///<summary>Runs <paramref name="work"/> when another process requests the endpoint, before the endpoint stops to hand itself over<br/>
   /// (<see cref="HandsOverBetweenProcesses"/>): work that stops what the application runs through the endpoint outside its handlers, such<br/>
   /// as loops, timers or hosted services that publish or send through it. It runs while the endpoint still runs fully, so it can still publish<br/>
   /// and send. Several run in the order declared, each whatever the ones before it threw. Only an endpoint that hands over between processes<br/>
   /// declares it: building one that declares it without is rejected.</summary>
   ///<remarks><paramref name="work"/> gets the endpoint's resolver and a cancellation token, and runs on a thread-pool thread with no ambient<br/>
   /// transaction. The token is cancelled once no process requests the endpoint any more, as when the process that requested it has given up<br/>
   /// waiting, and once a stop of the endpoint that began while the work runs is forced, by a cancelled token or a fatal failure. The endpoint<br/>
   /// waits for the work to end, however long it takes: it never stops under work that may still use it.</remarks>
   ///<remarks>The work's time counts against the wait of the process that requests the endpoint, which must cover the whole hand-over. Should the work outlast<br/>
   /// it, that process's start fails, and the work's token is cancelled. Once the work has ended, the endpoint stops all the same, and the<br/>
   /// next process that claims it finds it free.</remarks>
   ///<remarks>What the work throws doesn't prevent the endpoint from handing itself over, and the stop that follows is the same:<br/>
   /// <see cref="IEndpoint.Stopped"/> then faults, with an exception that holds what it threw. Work that ends on its token without throwing<br/>
   /// reports nothing.</remarks>
   ///<remarks>A request that comes while the endpoint still starts interrupts the start without running the work: the start then throws, before<br/>
   /// the application could begin any work through the endpoint. A stop the application begins itself runs no work: stop the application's<br/>
   /// work before it, as <see cref="IEndpoint.StopAsync"/> says. Such a stop waits for work already running, so the work mustn't stop or<br/>
   /// dispose the endpoint itself: that stop would wait for the work, and the work for it.</remarks>
   public ExactlyOnceEndpointBuilder WhenAskedToHandOver(Func<IRootResolver, CancellationToken, Task> work)
   {
      //review-naming: WhenAskedToHandOver, and its parameter work: the working name of the tooling's haigent that asked for it, the
      //   counterpart of WhenClaimed (hand-over-hook, 2026-12-10).
      AssertStillComposing();
      _workWhenAskedToHandOver.Add(work);
      return this;
   }

   //todo:review: This just dealing in an IComponentRegistrar feels questionable
   ///<summary>Declares the domain database this endpoint joins — where the domain data its executions touch lives, and where<br/>
   /// its durable vertical lives with it. Declared exactly once, with a database package's named extensions, such as<br/>
   /// <c>registrar.PgSqlDomainDatabase("Accounts").PgSqlTessagingSqlLayer()</c>.</summary>
   public ExactlyOnceEndpointBuilder ConfigurePersistence(Action<IComponentRegistrar> registerDomainDatabase)
   {
      AssertStillComposing();
      State.Assert(_registerDomainDatabase is null, () => "The endpoint already declared the domain database it joins — an endpoint joins exactly one.");
      _registerDomainDatabase = registerDomainDatabase;
      return this;
   }

   private protected override void AssertTheFoundationIsDeclared()
   {
      base.AssertTheFoundationIsDeclared();
      State.Assert(_registerDomainDatabase is not null,
                   () => "The endpoint declares no domain database. An exactly-once endpoint's durable vertical — inbox, outbox, durably stored known peers — lives in the domain database it joins: declare it in the environment's ConfigureDomainDatabase, e.g. endpointBuilder.ConfigurePersistence(registrar => registrar.PgSqlDomainDatabase(...).PgSqlTessagingSqlLayer()). An endpoint that deliberately persists nothing is a best-effort endpoint instead (BestEffortEndpointDeclaration).");
      State.Assert(_workWhenAskedToHandOver.Count == 0 || _handOverWaitingAtMost != null,
                   () => $"The endpoint declares work to run when requested to hand over ({nameof(WhenAskedToHandOver)}), but not that it hands over between processes ({nameof(HandsOverBetweenProcesses)}): "
                       + "no process requests it to hand over, so the work would never run. Declare both, or neither, as in a build of the application that never gives up the endpoint.");
   }

   ///<summary>The durable vertical: the declared domain database, the endpoint's place in it (the table-set and the endpoint<br/>
   /// catalog's process lock), the inbox (receiver dedup, transactional handling and its retries), the outbox (durable rows, recovery backlog,<br/>
   /// per-peer exactly-once in-order delivery streams), the tommand senders, and the exactly-once request handling that<br/>
   /// receives arriving tessages into the inbox.</summary>
   private protected override void RegisterTheTierMachinery()
   {
      //Computed eagerly, so an endpoint name that cannot key storage fails loud at build, not at first resolution.
      _ = EndpointTableSet.For(Configuration);
      //Registered before the domain database is declared: the database's Tessaging SQL layer contributes the endpoint's tables to its schema
      //only in a container that has them, and not in one that hosts no endpoint, as a migration of the database's serialized data runs in.
      Registrar.Register(Singleton.For<EndpointTableSet>().CreatedBy((EndpointTableNumbering numbering) => numbering.TableSetFor(Configuration)));
      Registrar.Register(Singleton.For<TommandRunnerLockDomain>().Instance(new TommandRunnerLockDomain(_folderOfTheTommandRunnerLocks ?? _folderOfTheTommandRunnerLocksOfTests)),
                         Singleton.For<TommandAttemptRecorder>().CreatedBy((IIndependentLocalTypermediaNavigator navigator) =>
                            new TommandAttemptRecorder(navigator.Execute, navigator.ExecuteAsync)),
                         Singleton.For<RetryPolicy>().Instance(_retryPolicy ?? ExactlyOnce.RetryPolicy.Default),
                         Singleton.For<OrderingPartitioner>().CreatedBy((FatalFailures fatalFailures) => new OrderingPartitioner(_orderingPartitionOf, Configuration, fatalFailures)));
      _registerDomainDatabase!(Registrar);
      Registrar.EndpointProcessLock(_handOverWaitingAtMost)
               .Outbox()
               .Inbox()
               .UnitOfWorkTommandSender()
               .IndependentTommandSender()
               .ExactlyOnceTessagingRequestHandlers();
      if(_orderingPartitionOf != null) Registrar.OrderingPartitions();
   }

   internal ExactlyOnceEndpoint Build() =>
      BuildEndpoint(container =>
      {
         TakeItsPlaceInItsDomainDatabaseNow(container);
         return new ExactlyOnceEndpoint(container, Configuration, AddressAnnouncers, EndpointRegistry, [.._workWhenClaimed], [.._workWhenAskedToHandOver]);
      });

   ///<summary>Has the endpoint take its place in its domain database as it is built, rather than as it starts: its <see cref="EndpointTableSet"/>,<br/>
   /// and its <see cref="EndpointSchemaManager"/>. A test database pool then numbers the endpoints of a database (<see cref="EndpointTableNumbering"/>)<br/>
   /// in the order they are built, which a composition repeats every time, rather than in the order they happen to start; and every<br/>
   /// endpoint a test builds passes its tables to the pool before the first of them starts and reserves the database.</summary>
   static void TakeItsPlaceInItsDomainDatabaseNow(IDependencyInjectionContainer container)
   {
      container.RootResolver.Resolve<EndpointTableSet>();
      container.RootResolver.Resolve<EndpointSchemaManager>();
   }
}
