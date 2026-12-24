using System.Diagnostics;
using Compze.Tessaging.TessageBus.AtLeastOnce;
using System.Globalization;
using System.IO.Pipes;
using System.Net;
using System.Runtime.Loader;
using Compze.Internals.Contracts;
using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.DependencyInjection.Microsoft;
using Compze.Hosting;
using Compze.Hosting.AcrossMachines;
using Compze.Internals.Logging;
using Compze.Hosting.SameMachine;
using Compze.Tessaging.Endpoints;
using Compze.Tessaging.TessageBus;
using Compze.Tessaging.Endpoints.BestEffort;
using Compze.Tessaging.Endpoints.ExactlyOnce;
using Compze.Tessaging.Hosting.Testing;
using Compze.Tessaging.Typermedia;
using Compze.DbPool;
using Compze.Sql.MicrosoftSql.Testing;
using Compze.Sql.MicrosoftSql.Wiring;
using Compze.Sql.MySql.Testing;
using Compze.Sql.MySql.Wiring;
using Compze.Sql.PostgreSql.Testing;
using Compze.Sql.PostgreSql.Wiring;
using Compze.Tessaging.MicrosoftSql.Wiring;
using Compze.Tessaging.MySql.Wiring;
using Compze.Tessaging.PostgreSql.Wiring;
using Compze.Tessaging.Transport.NamedPipes;
using Compze.Tessaging.Transport.Tcp;
using Compze.TypeIdentifiers.DependencyInjection;

namespace Compze.Tests.SameMachine.EndpointHostProcess;

///<summary>A standalone process hosting one endpoint, discovered through an<br/>
/// <see cref="InterprocessEndpointRegistry"/> — the counterpart process the multi-process specifications converse with — or,<br/>
/// given <see cref="RegistryServerMode"/>, a registry server of the registry across machines, or, given<br/>
/// <see cref="TestingHostProcessMode"/>, a test process of a consumer of Compze.Tessaging.Hosting.Testing. What<br/>
/// the endpoint speaks is the parent specification's choice, passed as the composition argument:<br/>
/// <see cref="ExactlyOnceTessagingComposition"/> handles <see cref="HostProcessTommand"/> by sending<br/>
/// <see cref="SpecificationReplyTommand"/> — proving discovery, exactly-once delivery, and reply across real process<br/>
/// boundaries with no web stack, in a database the parent specification reserves; <see cref="DatabaselessComposition"/> handles<br/>
/// <see cref="ISpecificationProcessTevent.Published"/> by publishing<br/>
/// <see cref="HostProcessReplyTevent"/> and handles <see cref="HostEndpointIdentityTuery"/> —<br/>
/// the guarantee-free conversation in both communication styles, with no database anywhere. Both compositions are declarations<br/>
/// building under the one shared <see cref="EndpointHostProcessEndpointIdentity"/>, each in its composition's environment. The<br/>
/// endpoint speaks the parent specification's transport, passed as the last argument, and Compze's serializer.</summary>
public static class Program
{
   ///<summary>A receiver for nontransactional tommands exercising crash recovery and process handover.</summary>
   public const string OutsideWorkComposition = "OutsideWork";

   ///<summary>The environment variable holding the reservation of the database the exactly-once compositions store their endpoint's tables<br/>
   /// in, as its <see cref="SharedReservation.ToString"/> writes it: one the parent specification's pool reserves and shares, which every<br/>
   /// process it starts joins through a pool of its own.</summary>
   public const string SharedReservationVariable = "COMPZE_SPECIFICATION_SHARED_RESERVATION";

   ///<summary>The environment variable naming the sql layer of the database <see cref="SharedReservationVariable"/> shares: MsSql, PgSql or<br/>
   /// MySql, as the specifications' sql layers are named.</summary>
   public const string SharedReservationSqlLayerVariable = "COMPZE_SPECIFICATION_SHARED_RESERVATION_SQL_LAYER";

   ///<summary>The environment variable holding, if set, the driver's settings for this process's connections to the database<br/>
   /// <see cref="SharedReservationVariable"/> shares, as a connection string writes them, such as <c>Application Name=worker;Max Pool Size=1</c>.</summary>
   public const string ConnectionSettingsVariable = "COMPZE_SPECIFICATION_CONNECTION_SETTINGS";

   ///<summary>The endpoint delays its address announcement until the specification sends a tommand and grants permission.</summary>
   public const string ExactlyOnceWithDelayedAnnouncement = "ExactlyOnceWithDelayedAnnouncement";

   public const string ExactlyOnceTessagingComposition = "ExactlyOnceTessaging";

   ///<summary>The composition argument selecting the database-less endpoint: guarantee-free distributed Tessaging plus distributed<br/>
   /// Typermedia — the best-effort tevent conversation and the tuery conversation, with nothing persisted anywhere.</summary>
   public const string DatabaselessComposition = "Databaseless";

   ///<summary>The composition argument selecting the database-less endpoint of <see cref="DatabaselessComposition"/>, stopped when the<br/>
   /// specification says so on the process's standard input: <see cref="HandOverToSuccessorCommand"/> and a number of milliseconds hands it<br/>
   /// over to a successor that announces it within that time; <see cref="StopWithoutSuccessorCommand"/> stops it. Either way, the process then<br/>
   /// exits, with exit code 0 when the stop succeeded.</summary>
   public const string StopOnRequestComposition = "StoppedWhenTold";

   ///<summary>The start of the line that has a <see cref="StopOnRequestComposition"/> hand its endpoint over to a successor, followed by the<br/>
   /// number of milliseconds the successor has to announce it.</summary>
   public const string HandOverToSuccessorCommand = "hand-over-to-a-successor-within ";

   ///<summary>The line that has a <see cref="StopOnRequestComposition"/> stop its endpoint with no successor.</summary>
   public const string StopWithoutSuccessorCommand = "stop-without-a-successor";

   ///<summary>The composition argument selecting a best-effort endpoint that publishes a<br/>
   /// <see cref="NumberedHostProcessTevent"/> each time the specification writes <see cref="Publish"/> and the<br/>
   /// tevent's number to its standard input, and then writes <see cref="Published"/> and the number. It only discovers endpoints<br/>
   /// through the registry, and announces itself to none, so that two such processes run side by side without discovering each other: two<br/>
   /// instances of one publisher, as in a handover. It writes <see cref="SpecificationEndpointDiscovered"/> once it has discovered the<br/>
   /// specification's endpoint.</summary>
   public const string BestEffortPublisherComposition = "BestEffortPublisher";

   ///<summary>The start of the line that has a <see cref="BestEffortPublisherComposition"/> publish, followed by the tevent's number.</summary>
   public const string Publish = "publish ";

   ///<summary>The start of the line a <see cref="BestEffortPublisherComposition"/> writes once a publish has committed, followed by the tevent's number.</summary>
   public const string Published = "published ";

   ///<summary>The line a <see cref="BestEffortPublisherComposition"/> writes once it has discovered the specification's endpoint.</summary>
   public const string SpecificationEndpointDiscovered = "Met the specification's endpoint";

   ///<summary>The transport argument selecting named pipes: the name of the testing <c>Transport</c> it is.</summary>
   public const string NamedPipesTransport = "NamedPipes";

   ///<summary>The transport argument selecting TCP, on the loopback address: the name of the testing <c>Transport</c> it is.</summary>
   public const string TcpTransport = "Tcp";

   ///<summary>The first argument that has the process host an <see cref="EndpointRegistryServer"/> rather than an endpoint, followed by<br/>
   /// the work directory and the parent specification's process id, and, on Linux, optionally by <see cref="EnableAcceptRestriction"/>:<br/>
   /// see <see cref="ServeRegistryUntilSpecificationExitAsync"/>.</summary>
   public const string RegistryServerMode = "registry-server";

   ///<summary>The file in the work directory that the registry server's address, such as <c>127.0.0.1:50123</c>, is written to<br/>
   /// once it listens.</summary>
   public const string RegistryServerAddressFileName = "registry-server-address";

   ///<summary>The start of the line the process writes when its registry server stopped on a failure: the line goes on with the<br/>
   /// full name of the type of what <see cref="EndpointRegistryServer.Stopped"/> failed with.</summary>
   public const string RegistryServerFailure = "The registry server stopped on a failure: ";

   ///<summary>The last argument that has a process hosting a registry server forbid itself to accept connections once the<br/>
   /// specification requests it, with <see cref="ForbidAccepting"/>: only on Linux, see <see cref="ConnectionAcceptanceFilter"/>.</summary>
   public const string EnableAcceptRestriction = "can-be-forbidden-to-accept";

   ///<summary>The line the specification writes to the standard input of a process hosting a registry server that<br/>
   /// <see cref="EnableAcceptRestriction"/>, to have it forbid itself to accept connections.</summary>
   public const string ForbidAccepting = "forbid-accepting";

   ///<summary>The line a process hosting a registry server writes once it has forbidden itself to accept connections.</summary>
   public const string AcceptingForbidden = "Accepting forbidden";

   /// <summary>The line the outside worker writes once its endpoint has started and announced itself.</summary>
   public const string OutsideWorkerStarted = "Outside worker started";

   ///<summary>The start of the line the process writes once its endpoint has started, followed by the address the endpoint listens at.</summary>
   public const string EndpointStartedAt = "The endpoint started at ";

   ///<summary>The start of the line the process writes when its endpoint stopped on a failure, before the specification process<br/>
   /// ended, followed by the messages of what it stopped on, on one line.</summary>
   public const string EndpointFailure = "The endpoint stopped on a failure: ";

   ///<summary>The first argument that has the process stand in for a test process of a consumer of Compze.Tessaging.Hosting.Testing: it<br/>
   /// makes a <see cref="TestingEndpointHost"/>, writes <see cref="TestingHostCreated"/>, and exits once its standard input ends, as a test<br/>
   /// process does once its tests have run, disposing the host first unless an argument after it is <see cref="SkipHostDisposal"/>.<br/>
   /// With <see cref="UseEndpointDatabase"/> after it, the host runs an endpoint meanwhile.</summary>
   public const string TestingHostProcessMode = "test-process-with-a-testing-host";

   ///<summary>The argument after <see cref="TestingHostProcessMode"/> that has the process exit without disposing its testing host,<br/>
   /// as a test process does whose test never disposed it.</summary>
   public const string SkipHostDisposal = "leaving-the-testing-host-undisposed";

   ///<summary>The argument after <see cref="TestingHostProcessMode"/> that has the testing host run an exactly-once endpoint<br/>
   /// with a tommand runner, in an environment of the test's own that binds the endpoint's database, rather than the host binding<br/>
   /// it: the database the parent specification shares (<see cref="SharedReservationVariable"/>). Once the endpoint has started,<br/>
   /// the process writes <see cref="EndpointStartedAt"/> and its address.</summary>
   public const string UseEndpointDatabase = "hosting-an-endpoint-that-binds-its-own-database";

   ///<summary>The line a process in <see cref="TestingHostProcessMode"/> writes once it has made its testing host.</summary>
   public const string TestingHostCreated = "The testing host is made";

   public static async Task<int> Main(string[] args)
   {
      try { return await RunAsync(args); }
      catch(AggregateException exception)
      {
         await Console.Error.WriteLineAsync(exception.ToString());
         return 1;
      }
   }

   static async Task<int> RunAsync(string[] args)
   {
      EnableNCrunchDependencyResolution();

      //The parent captures console output. Include delivery attempts, failures and backoff in its diagnostics.
      CompzeLogger.LogLevel = LogLevel.Debug;

      if(args is [TestingHostProcessMode, .. var testingHostOptions])
         return await RunTestingHostProcessAsync(skipDisposal: testingHostOptions.Contains(SkipHostDisposal),
                                                                  useEndpointDatabase: testingHostOptions.Contains(UseEndpointDatabase));

      if(args is [RegistryServerMode, var serverWorkDirectory, var parentProcessId, .. var options])
         return await ServeRegistryUntilSpecificationExitAsync(new DirectoryInfo(serverWorkDirectory),
                                                                          int.Parse(parentProcessId, CultureInfo.InvariantCulture),
                                                                          enableAcceptRestriction: options is [EnableAcceptRestriction]);

      var registryName = args[0];
      var workDirectory = new DirectoryInfo(args[1]); //Holds the registry's backing file.
      var specificationProcessId = int.Parse(args[2], CultureInfo.InvariantCulture);
      var composition = args[3];
      var configureTransport = GetTransportConfiguration(args[4]);

      using var registry = InterprocessEndpointRegistry.OpenOrCreate(registryName, workDirectory);
      //The shared database's pool on a root that outlives the endpoint, as the test databases' packages say: an exactly-once endpoint
      //releases its process lock after its container's disposal, on a session the pool opened.
      var rootBuilder = new MicrosoftContainerBuilder();
      if(composition is ExactlyOnceTessagingComposition or ExactlyOnceWithDelayedAnnouncement or OutsideWorkComposition) SharedDatabase.JoinPool(rootBuilder.Registrar);
      await using IDependencyInjectionContainer root = rootBuilder.Build();
      var host = EndpointHost.Production.Create(() => root.CreateCloneContainerBuilder());
      await using(host)
      {
         var delayAnnouncement = composition == ExactlyOnceWithDelayedAnnouncement;
         var exactlyOnceEnvironment = new ExactlyOnceTessagingEnvironment(configureTransport,
                                                                         delayAnnouncement ? it => it.DiscoverEndpointsThrough(registry) : it => it.ParticipateIn(registry));
         Endpoint endpoint = composition switch
         {
            ExactlyOnceTessagingComposition or ExactlyOnceWithDelayedAnnouncement => host.RegisterEndpoint(new ExactlyOnceTessagingEndpointDeclaration(), exactlyOnceEnvironment),
            OutsideWorkComposition => host.RegisterEndpoint(new OutsideWorkEndpoint(workDirectory), exactlyOnceEnvironment),
            DatabaselessComposition or StopOnRequestComposition => host.RegisterEndpoint(new DatabaselessEndpointDeclaration(), new DatabaselessEnvironment(registry, configureTransport)),
            BestEffortPublisherComposition => host.RegisterEndpoint(new BestEffortPublisherDeclaration(), new DiscoveringEnvironment(registry, configureTransport)),
            _ => throw new ArgumentOutOfRangeException(nameof(args), composition, $"Unknown composition argument. Pass {ExactlyOnceTessagingComposition}, {ExactlyOnceWithDelayedAnnouncement}, {OutsideWorkComposition}, {DatabaselessComposition}, {StopOnRequestComposition} or {BestEffortPublisherComposition}.")
         };

         await host.StartAsync();
         await Console.Out.WriteLineAsync(EndpointStartedAt + endpoint.Address._assert().NotNull().Uri);
         using var announcement = delayAnnouncement
                                     ? await EndpointHostProcessAnnouncement.PublishWhenRequestedAsync(registry, workDirectory, endpoint.Address._assert().NotNull())
                                     : null;

         //The specification process owns this process's lifetime: it exits (or is killed) when the specifications are done,
         //and we follow — so a crashed test run leaves no orphaned endpoint host processes behind.
         using var specificationProcess = Process.GetProcessById(specificationProcessId);
         if(composition == BestEffortPublisherComposition) await PublishOnRequestAsync(endpoint);
         else if(composition == StopOnRequestComposition) await StopOnRequestAsync(endpoint);
         else if(composition != OutsideWorkComposition) await RunUntilSpecificationExitAsync(endpoint, specificationProcess);
         else
         {
            await Console.Out.WriteLineAsync(OutsideWorkerStarted);
            //An application can outlive a reported fatal endpoint stop while a handler is joining.
            Task? stopping = null;
            while(await Console.In.ReadLineAsync() == "begin-stop") stopping ??= endpoint.StopAsync();
            if(stopping != null) await stopping;
         }
      }

      return 0;
   }

   ///<summary>Makes a <see cref="TestingEndpointHost"/>, as a test does, and once standard input ends, exits, as a test process does once<br/>
   /// its tests have run: with the host disposed, or, when <paramref name="skipDisposal"/>, with the host still open, as a test<br/>
   /// process does whose test never disposed its host. When <paramref name="useEndpointDatabase"/>, the host runs an<br/>
   /// endpoint meanwhile: see <see cref="UseEndpointDatabase"/>.</summary>
   ///<remarks>The host's endpoints speak TCP on the loopback address. A named pipe on Linux is a socket file in the temp folder, and<br/>
   /// the specifications give this process a temp folder of their own, whose path makes the socket's longer than a socket's may be.</remarks>
   static async Task<int> RunTestingHostProcessAsync(bool skipDisposal, bool useEndpointDatabase)
   {
      var rootBuilder = new MicrosoftContainerBuilder();
      if(useEndpointDatabase) SharedDatabase.JoinPool(rootBuilder.Registrar);
      await using var host = TestingEndpointHost.Create(rootBuilder, registrar => registrar.TcpEndpointTransport(listenAddress: IPAddress.Loopback));
      await Console.Out.WriteLineAsync(TestingHostCreated);
      if(useEndpointDatabase)
      {
         var endpoint = host.RegisterEndpoint(new TommandRunnerEndpoint(), new SharedDatabaseEnvironment(host.Environment));
         await host.StartAsync();
         await Console.Out.WriteLineAsync(EndpointStartedAt + endpoint.Address._assert().NotNull().Uri);
      }
      while(await Console.In.ReadLineAsync() != null) {}
      if(skipDisposal) Environment.Exit(0);
      return 0;
   }

   ///<summary>What a <see cref="StopOnRequestComposition"/> does once its endpoint has started: stops it as the first line of its standard<br/>
   /// input says, <see cref="HandOverToSuccessorCommand"/> or <see cref="StopWithoutSuccessorCommand"/>.</summary>
   static async Task StopOnRequestAsync(Endpoint endpoint)
   {
      var line = await Console.In.ReadLineAsync() ?? throw new InvalidOperationException("The specification ended this process's standard input without saying how to stop its endpoint.");
      if(line.StartsWith(HandOverToSuccessorCommand, StringComparison.Ordinal))
         await endpoint.HandOverToSuccessorAsync(TimeSpan.FromMilliseconds(int.Parse(line[HandOverToSuccessorCommand.Length..], CultureInfo.InvariantCulture)));
      else if(line == StopWithoutSuccessorCommand)
         await endpoint.StopAsync();
      else
         throw new InvalidOperationException($"Expected {HandOverToSuccessorCommand}<milliseconds> or {StopWithoutSuccessorCommand}, not {line}.");
   }

   ///<summary>Waits until <paramref name="specificationProcess"/> ends. When <paramref name="endpoint"/> stops on a failure before<br/>
   /// that, writes <see cref="EndpointFailure"/> and the messages of what it stopped on, and goes on waiting, so that the<br/>
   /// specification sees what happened while this process is still there.</summary>
   static async Task RunUntilSpecificationExitAsync(Endpoint endpoint, Process specificationProcess)
   {
      var specificationExit = specificationProcess.WaitForExitAsync();
      await Task.WhenAny(specificationExit, endpoint.Stopped);
      if(endpoint.Stopped.Exception is {} failure)
         await Console.Out.WriteLineAsync(EndpointFailure + string.Join(" | ", failure.Flatten().InnerExceptions.Select(it => it.Message.ReplaceLineEndings(" "))));
      await specificationExit;
   }

   ///<summary>Reports discovery of the specification endpoint, then publishes numbered tevents on request<br/>
   /// until standard input closes.</summary>
   static async Task PublishOnRequestAsync(Endpoint endpoint)
   {
      using var discoveryCancellation = new CancellationTokenSource(TimeSpan.FromSeconds(60));
      await endpoint.AwaitReadinessAsync(ReadinessTypes.From(typeof(SpecificationReadinessTuery)), discoveryCancellation.Token);
      await Console.Out.WriteLineAsync(SpecificationEndpointDiscovered);
      while(await Console.In.ReadLineAsync() is {} line)
      {
         if(!line.StartsWith(Publish, StringComparison.Ordinal)) throw new InvalidOperationException($"Expected a line starting with {Publish}, not {line}.");
         var number = int.Parse(line[Publish.Length..], CultureInfo.InvariantCulture);
         await endpoint.ServiceLocator.Resolve<IIndependentTeventPublisher>().PublishAsync(new NumberedHostProcessTevent(number));
         await Console.Out.WriteLineAsync(Published + number.ToString(CultureInfo.InvariantCulture));
      }
   }

   ///<summary>Hosts an <see cref="EndpointRegistryServer"/> on the loopback address, at a port the operating system picks, and writes<br/>
   /// the address it listens at to <see cref="RegistryServerAddressFileName"/> in <paramref name="workDirectory"/>: for a<br/>
   /// specification whose registry server must be served by another process's thread pool than its own, such as one that holds<br/>
   /// every thread of its own pool, or by a process that the specification can have forbid itself to accept connections<br/>
   /// (<paramref name="enableAcceptRestriction"/>: see <see cref="DisableAcceptOnRequestAsync"/>). Serves until the specification<br/>
   /// process ends. When the server stops on a failure before that, writes <see cref="RegistryServerFailure"/> and goes on<br/>
   /// until the specification process ends, so that the specification sees what the stopped server does while its process is still there.</summary>
   static async Task<int> ServeRegistryUntilSpecificationExitAsync(DirectoryInfo workDirectory, int specificationProcessId, bool enableAcceptRestriction)
   {
      using var specificationProcess = Process.GetProcessById(specificationProcessId);
      var specificationExit = specificationProcess.WaitForExitAsync();
      var server = EndpointRegistryServer.StartListeningAt(new IPEndPoint(IPAddress.Loopback, port: 0));
      //Written whole under another name and then renamed, so that the specification never reads half of it.
      var temporaryAddressFile = Path.Combine(workDirectory.FullName, RegistryServerAddressFileName + ".being-written");
      await File.WriteAllTextAsync(temporaryAddressFile, server.Address.ToString());
      File.Move(temporaryAddressFile, Path.Combine(workDirectory.FullName, RegistryServerAddressFileName));

      if(enableAcceptRestriction) await DisableAcceptOnRequestAsync();
      await Task.WhenAny(server.Stopped, specificationExit);
      if(server.Stopped.Exception is {} failure)
      {
         await Console.Out.WriteLineAsync(RegistryServerFailure + failure.InnerException?.GetType().FullName);
         await Console.Error.WriteLineAsync(failure.ToString());
         await specificationExit;
         return 0; //The server has stopped, and its disposal would throw the failure again.
      }

      await specificationExit;
      await server.DisposeAsync();
      return 0;
   }

   ///<summary>Waits for the specification to write <see cref="ForbidAccepting"/> to this process's standard input, then forbids this<br/>
   /// process to accept connections, and writes <see cref="AcceptingForbidden"/>.</summary>
   static async Task DisableAcceptOnRequestAsync()
   {
      var request = await Console.In.ReadLineAsync();
      if(request != ForbidAccepting) throw new InvalidOperationException($"Expected the line {ForbidAccepting} on standard input, not {request ?? "its end"}.");
      if(!OperatingSystem.IsLinux()) throw new PlatformNotSupportedException("Only on Linux can this process forbid itself to accept connections.");
      ConnectionAcceptanceFilter.DisableAccept();
      await Console.Out.WriteLineAsync(AcceptingForbidden);
   }

   ///<summary>The exactly-once composition (<see cref="ExactlyOnceTessagingComposition"/>): handles<br/>
   /// <see cref="HostProcessTommand"/> by sending <see cref="SpecificationReplyTommand"/>.</summary>
   class ExactlyOnceTessagingEndpointDeclaration : ExactlyOnceEndpointDeclaration<EndpointHostProcessEndpointIdentity>
   {
      protected override void RegisterComponents(IComponentRegistrar registrar) => registrar.RequireMappedTypesFromAssemblyContaining<HostProcessTommand>();

      protected override void RegisterExactlyOnceTommandHandlers(IExactlyOnceTommandHandlerRegistrar handle) => handle
         .ForTommand(async (HostProcessTommand _, IUnitOfWorkTommandSender unitOfWorkTommandSender) =>
                        await unitOfWorkTommandSender.SendAsync(new SpecificationReplyTommand()))
         .ForTommand((ScheduleDeadline schedule, IUnitOfWorkTeventPublisher publisher) => publisher.PublishAtAsync(schedule.Deadline, DateTime.UnixEpoch));

      protected override void RegisterExactlyOnceTeventHandlers(IExactlyOnceTeventHandlerRegistrar handle) => handle
         .ForTevent<IDeadlineTevent.Elapsed>(AwaitPublicationPermissionAsync);

      static async Task AwaitPublicationPermissionAsync(IDeadlineTevent.Elapsed deadline)
      {
         using var pipe = new NamedPipeClientStream(".", ((ScheduledDeadline)deadline).PublicationGateName, PipeDirection.In, PipeOptions.Asynchronous);
         using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(60));
         await pipe.ConnectAsync(timeout.Token);
         await pipe.ReadExactlyAsync(new byte[1], timeout.Token);
      }
   }

   sealed class OutsideWorkEndpoint(DirectoryInfo workDirectory) : ExactlyOnceTessagingEndpointDeclaration
   {
      readonly DirectoryInfo _workDirectory = workDirectory;
      protected override void RegisterNonTransactionalAtLeastOnceTommandHandlers(INonTransactionalAtLeastOnceTommandHandlerRegistrar registrar) =>
         registrar.ForTommand<ExternalStepTommand, ITommandHandlingAttempt>(GetReceipt, new TommandExecutionPolicy<ExternalStepTommand>
         {
            HandlingAttemptTimeout = TimeSpan.FromMinutes(2),
            MaximumConcurrentHandlingAttempts = 1,
            RetryPolicy = RetryPolicy.GiveUpAfter(TimeSpan.Zero)
         });

      TommandHandlerResult GetReceipt(ExternalStepTommand step, ITommandHandlingAttempt attempt)
      {
         //The external resource is shared by the old worker and its replacement. Overlap fails the handling attempt.
         using var externalResource = new FileStream(Path.Combine(_workDirectory.FullName, $"{step.Id}.external"), FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);
         using var pipe = new NamedPipeClientStream(".", step.ReceiptPipe, PipeDirection.InOut);
         pipe.Connect(30_000);
         using var writer = new BinaryWriter(pipe, System.Text.Encoding.UTF8, leaveOpen: true);
         writer.Write(attempt.Id.Number);
         writer.Write(attempt.PreviousAttemptWithoutOutcome?.Number ?? 0);
         writer.Flush();
         using var cancellationRegistration = attempt.CancellationToken.Register(() =>
            File.WriteAllText(Path.Combine(_workDirectory.FullName, $"{step.Id}.stopping"), "cancelled"));
         //The external host can store a receipt for this stable request even if this process dies here.
         if(pipe.ReadByte() != 1) throw new IOException("The external host did not confirm the step.");
         return new TommandHandlerResult(new SpecificationReplyTommand());
      }
   }

   ///<summary>The endpoint a testing host runs for <see cref="Program.UseEndpointDatabase"/>: it has a handler of tommands<br/>
   /// run outside a transaction, and so a tommand runner, which takes its lock as the endpoint starts. No tommand is sent to it.</summary>
   sealed class TommandRunnerEndpoint : ExactlyOnceEndpointDeclaration<EndpointHostProcessEndpointIdentity>
   {
      protected override void RegisterComponents(IComponentRegistrar registrar) => registrar.RequireMappedTypesFromAssemblyContaining<HostProcessTommand>();

      protected override void RegisterNonTransactionalAtLeastOnceTommandHandlers(INonTransactionalAtLeastOnceTommandHandlerRegistrar registrar) =>
         registrar.ForTommand<ExternalStepTommand, ITommandHandlingAttempt>((_, _) => new TommandHandlerResult(), new TommandExecutionPolicy<ExternalStepTommand>
         {
            HandlingAttemptTimeout = TimeSpan.FromMinutes(1),
            MaximumConcurrentHandlingAttempts = 1,
            RetryPolicy = RetryPolicy.GiveUpAfter(TimeSpan.Zero)
         });
   }

   ///<summary>The environment of <see cref="TommandRunnerEndpoint"/>: its testing host's, with Compze's serializer, and the binding of<br/>
   /// the endpoint's database, which the host was given none of: the database the parent specification shares, whose pool the host's<br/>
   /// root joins. As a test's environment that binds each endpoint's own database does, it has the host do what it does for the<br/>
   /// database first.</summary>
   sealed class SharedDatabaseEnvironment : IEndpointEnvironment
   {
      readonly IEndpointEnvironment _hostEnvironment;

      internal SharedDatabaseEnvironment(IEndpointEnvironment hostEnvironment) => _hostEnvironment = hostEnvironment;

      public void Configure(EndpointBuilder endpointBuilder)
      {
         _hostEnvironment.Configure(endpointBuilder);
      }

      public void ConfigureDomainDatabase(ExactlyOnceEndpointBuilder endpointBuilder)
      {
         _hostEnvironment.ConfigureDomainDatabase(endpointBuilder);
         endpointBuilder.ConfigurePersistence(registrar => SharedDatabase.DeclareDomainDatabase(registrar));
      }
   }

   ///<summary>The database the parent specification shares (<see cref="SharedReservationVariable"/>), on its sql layer<br/>
   /// (<see cref="SharedReservationSqlLayerVariable"/>), which this process joins through a pool of its own, its connections opened with<br/>
   /// the settings of <see cref="ConnectionSettingsVariable"/>, if any.</summary>
   static class SharedDatabase
   {
      const string Name = "shared-database";
      static SharedReservation Reservation => SharedReservation.Parse(Environment.GetEnvironmentVariable(SharedReservationVariable)._assert().NotNull());
      static string? SqlLayer => Environment.GetEnvironmentVariable(SharedReservationSqlLayerVariable);
      static string ConnectionSettings => Environment.GetEnvironmentVariable(ConnectionSettingsVariable) ?? "";

      ///<summary>Has the root of <paramref name="rootRegistrar"/> and its clones join it, through a pool of their own.</summary>
      internal static IComponentRegistrar JoinPool(IComponentRegistrar rootRegistrar) => SqlLayer switch
      {
         "MsSql" => rootRegistrar.MsSqlTestDatabaseSharedByAnotherProcess(Name, Reservation, it => it.ConnectionString = ConnectionSettings),
         "PgSql" => rootRegistrar.PgSqlTestDatabaseSharedByAnotherProcess(Name, Reservation, it => it.ConnectionString = ConnectionSettings),
         "MySql" => rootRegistrar.MySqlTestDatabaseSharedByAnotherProcess(Name, Reservation, it => it.ConnectionString = ConnectionSettings),
         _ => throw UnknownSqlLayer()
      };

      ///<summary>Declares it the domain database of an endpoint whose container, or its root, joined its pool (<see cref="JoinPool"/>).</summary>
      internal static IComponentRegistrar DeclareDomainDatabase(IComponentRegistrar registrar) => SqlLayer switch
      {
         "MsSql" => registrar.MsSqlDomainDatabase(Name).MsSqlTessagingSqlLayer(),
         "PgSql" => registrar.PgSqlDomainDatabase(Name).PgSqlTessagingSqlLayer(),
         "MySql" => registrar.MySqlDomainDatabase(Name).MySqlTessagingSqlLayer(),
         _ => throw UnknownSqlLayer()
      };

      static ArgumentOutOfRangeException UnknownSqlLayer() =>
         new(SharedReservationSqlLayerVariable, SqlLayer, $"Unknown sql layer in {SharedReservationSqlLayerVariable}. Pass MsSql, PgSql or MySql.");
   }

   ///<summary>The database-less composition (<see cref="DatabaselessComposition"/>): guarantee-free distributed Tessaging plus<br/>
   /// distributed Typermedia — handles <see cref="ISpecificationProcessTevent.Published"/> by publishing<br/>
   /// <see cref="HostProcessReplyTevent"/>, handles <see cref="HostEndpointIdentityTuery"/>, and<br/>
   /// executes the typermedia tommands the specification process posts.</summary>
   class DatabaselessEndpointDeclaration : BestEffortEndpointDeclaration<EndpointHostProcessEndpointIdentity>
   {
      protected override void RegisterComponents(IComponentRegistrar registrar) => registrar.RequireMappedTypesFromAssemblyContaining<HostProcessTommand>();

      ///<summary>Requiring the specification's endpoint makes the reply leg deterministic: the reply is published while handling<br/>
      /// the specification's tevent, which can happen before this process's own reconciliation has discovered the specification's<br/>
      /// endpoint — held for the required peer, it delivers on first contact instead of vanishing into the discovery race.</summary>
      protected override IReadOnlyList<EndpointId> RequiredPeers => [SpecificationProcessEndpointIdentity.Id];

      protected override void RegisterBestEffortTeventHandlers(IBestEffortTeventHandlerRegistrar handle) => handle
         .ForTevent((ISpecificationProcessTevent.Published _, IUnitOfWorkTeventPublisher teventPublisher) =>
                       teventPublisher.Publish(new HostProcessReplyTevent()));

      protected override void RegisterTueryHandlers(ITueryHandlerRegistrar handle) => handle
         .ForTuery((HostEndpointIdentityTuery _) => new ResponderIdentity(answeredBy: EndpointHostProcessEndpointIdentity.Name))
         .ForTuery((RespondingProcessTuery _) => new ResponderIdentity(answeredBy: CurrentProcessIdentity))
         .ForTuery((ProcessKillingTuery tuery) =>
         {
            if(tuery.ProcessToKill == Environment.ProcessId) Process.GetCurrentProcess().Kill();
            return new ResponderIdentity(answeredBy: CurrentProcessIdentity);
         })
         .ForTuery(async (NonRespondingHostTuery _, IRemoteTypermediaCall call) =>
         {
            await Task.Delay(Timeout.InfiniteTimeSpan, call.CancellationToken);
            return new ResponderIdentity(answeredBy: EndpointHostProcessEndpointIdentity.Name);
         });

      protected override void RegisterTypermediaTommandHandlers(ITypermediaTommandHandlerRegistrar handle) => handle
         .ForTommand((HostProcessResultTommand _) => new HostProcessTommandResult(executedBy: EndpointHostProcessEndpointIdentity.Name))
         .ForTommand((HostProcessVoidTommand _) => {});
   }

   ///<summary>The response to <see cref="RespondingProcessTuery"/> and <see cref="ProcessKillingTuery"/> from the process whose id is <paramref name="processId"/>.</summary>
   public static string FormatProcessIdentity(int processId) => $"process {processId.ToString(CultureInfo.InvariantCulture)}";

   static string CurrentProcessIdentity => FormatProcessIdentity(Environment.ProcessId);

   ///<summary>The best-effort publisher composition (<see cref="BestEffortPublisherComposition"/>): it handles nothing, and<br/>
   /// requires the specification's endpoint, so that what it publishes before discovering that endpoint is held for it.</summary>
   class BestEffortPublisherDeclaration : BestEffortEndpointDeclaration<EndpointHostProcessEndpointIdentity>
   {
      protected override void RegisterComponents(IComponentRegistrar registrar) => registrar.RequireMappedTypesFromAssemblyContaining<HostProcessTommand>();
      protected override IReadOnlyList<EndpointId> RequiredPeers => [SpecificationProcessEndpointIdentity.Id];
   }

   ///<summary>Declares the transport the transport argument names: the one the parent specification runs on, since both<br/>
   /// sides of a conversation must speak the same.</summary>
   static Action<EndpointBuilder> GetTransportConfiguration(string transport) => transport switch
   {
      NamedPipesTransport => endpointBuilder => endpointBuilder.NamedPipeEndpointTransport(),
      TcpTransport => endpointBuilder => endpointBuilder.TcpEndpointTransport(listenAddress: IPAddress.Loopback),
      _ => throw new ArgumentOutOfRangeException(nameof(transport), transport, $"Unknown transport argument. Pass {NamedPipesTransport} or {TcpTransport}.")
   };

   ///<summary>The exactly-once composition uses the specification's transport, discovers peers through the shared registry,<br/>
   /// and stores its tables in the database the specification's pool shares, which its own pool joins: see <see cref="SharedReservationVariable"/>.<br/>
   /// The late-discovery specification controls publication through <see cref="EndpointHostProcessAnnouncement"/>.</summary>
   class ExactlyOnceTessagingEnvironment : IEndpointEnvironment
   {
      readonly Action<EndpointBuilder> _declareDiscovery;
      readonly Action<EndpointBuilder> _configureTransport;

      internal ExactlyOnceTessagingEnvironment(Action<EndpointBuilder> configureTransport, Action<EndpointBuilder> declareDiscovery)
      {
         _declareDiscovery = declareDiscovery;
         _configureTransport = configureTransport;
      }

      public void Configure(EndpointBuilder endpointBuilder)
      {
         _configureTransport(endpointBuilder);
         _declareDiscovery(endpointBuilder);
      }

      public void ConfigureDomainDatabase(ExactlyOnceEndpointBuilder endpointBuilder) =>
         endpointBuilder.ConfigurePersistence(registrar => SharedDatabase.DeclareDomainDatabase(registrar));
   }

   ///<summary>The environment of the database-less composition: the specification's transport, and participation in<br/>
   /// the shared registry — no database, no configuration, nothing persisted anywhere in this process.</summary>
   class DatabaselessEnvironment : IEndpointEnvironment
   {
      readonly InterprocessEndpointRegistry _registry;
      readonly Action<EndpointBuilder> _configureTransport;

      internal DatabaselessEnvironment(InterprocessEndpointRegistry registry, Action<EndpointBuilder> configureTransport)
      {
         _registry = registry;
         _configureTransport = configureTransport;
      }

      public void Configure(EndpointBuilder endpointBuilder)
      {
         _configureTransport(endpointBuilder);
         endpointBuilder.ParticipateIn(_registry);
      }

      public void ConfigureDomainDatabase(ExactlyOnceEndpointBuilder endpointBuilder) {}
   }

   ///<summary>The environment of the best-effort publisher composition: the specification's transport, and discovery through the<br/>
   /// shared registry without announcing itself in it, so that two processes of it never discover each other.</summary>
   class DiscoveringEnvironment : IEndpointEnvironment
   {
      readonly InterprocessEndpointRegistry _registry;
      readonly Action<EndpointBuilder> _configureTransport;

      internal DiscoveringEnvironment(InterprocessEndpointRegistry registry, Action<EndpointBuilder> configureTransport)
      {
         _registry = registry;
         _configureTransport = configureTransport;
      }

      public void Configure(EndpointBuilder endpointBuilder)
      {
         _configureTransport(endpointBuilder);
         endpointBuilder.DiscoverEndpointsThrough(_registry);
      }

      public void ConfigureDomainDatabase(ExactlyOnceEndpointBuilder endpointBuilder) {}
   }

   ///<summary>The name of the environment variable through which the specification that starts this process passes the directory<br/>
   /// holding the NCrunch runtime assemblies — its own base directory. Set only when the specification runs under NCrunch.</summary>
   public const string NCrunchRuntimeAssemblyDirectoryVariableName = "COMPZE_NCRUNCH_RUNTIME_ASSEMBLY_DIRECTORY";

   ///<summary>NCrunch coverage-instruments the assemblies it builds, making their code call into NCrunch runtime assemblies — which are<br/>
   /// not part of this process's dependency closure, so the first instrumented dependency to execute would die failing to load them.<br/>
   /// The specification that starts this process passes the directory holding those assemblies through<br/>
   /// <see cref="NCrunchRuntimeAssemblyDirectoryVariableName"/>; outside NCrunch the variable is absent and this method installs nothing.</summary>
   static void EnableNCrunchDependencyResolution()
   {
      var nCrunchRuntimeAssemblyDirectory = Environment.GetEnvironmentVariable(NCrunchRuntimeAssemblyDirectoryVariableName);
      if(nCrunchRuntimeAssemblyDirectory == null) return;
      AssemblyLoadContext.Default.Resolving += (loadContext, assemblyName) =>
      {
         var candidate = Path.Combine(nCrunchRuntimeAssemblyDirectory, assemblyName.Name + ".dll");
         return File.Exists(candidate) ? loadContext.LoadFromAssemblyPath(candidate) : null;
      };
   }
}
