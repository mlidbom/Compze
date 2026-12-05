using System.Diagnostics;
using Compze.Tessaging.TessageBus.AtLeastOnce;
using System.Globalization;
using System.IO.Pipes;
using System.Net;
using System.Runtime.Loader;
using Compze.Contracts;
using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.DependencyInjection.Microsoft;
using Compze.DependencyInjection.Microsoft.Extensions.Hosting;
using Compze.Hosting;
using Compze.Hosting.AcrossMachines;
using Compze.Internals.Logging;
using Compze.Hosting.SameMachine;
using Compze.Serialization.Newtonsoft.Wiring;
using Compze.Serialization.SystemTextJson.Wiring;
using Compze.Tessaging.Endpoints;
using Compze.Tessaging.TessageBus;
using Compze.Tessaging.Endpoints.BestEffort;
using Compze.Tessaging.Endpoints.ExactlyOnce;
using Compze.Tessaging.Typermedia;
using Compze.Tessaging.Sqlite.Wiring;
using Compze.Abstractions.Configuration;
using Compze.Sql.PostgreSql.Wiring;
using Compze.Tessaging.PostgreSql.Wiring;
using Compze.Tessaging.Transport.AspNetCore;
using Compze.Tessaging.Transport.NamedPipes;
using Compze.Tessaging.Transport.Tcp;
using Compze.TypeIdentifiers.DependencyInjection;

namespace Compze.Tests.SameMachine.EndpointHostProcess;

///<summary>A standalone process hosting one endpoint, discovered through an<br/>
/// <see cref="InterprocessEndpointRegistry"/> — the counterpart process the multi-process specifications converse with — or,<br/>
/// given <see cref="RegistryServerMode"/>, a registry server of the registry across machines. What<br/>
/// the endpoint speaks is the launching specification's choice, passed as the composition argument:<br/>
/// <see cref="ExactlyOnceTessagingComposition"/> handles <see cref="TommandSentToTheEndpointHostProcess"/> by sending<br/>
/// <see cref="TommandSentBackToTheSpecificationProcess"/> — proving discovery, exactly-once delivery, and reply across real process<br/>
/// boundaries with no web stack and no database server; <see cref="DatabaselessComposition"/> handles<br/>
/// <see cref="IBestEffortTeventPublishedByTheSpecificationProcess"/> by publishing<br/>
/// <see cref="BestEffortTeventPublishedByTheEndpointHostProcess"/> and answers <see cref="TueryAskedByTheSpecificationProcess"/> —<br/>
/// the guarantee-free conversation in both communication styles, with no database anywhere. Both compositions are declarations<br/>
/// building under the one shared <see cref="EndpointHostProcessEndpointIdentity"/>, each in its composition's environment. The<br/>
/// endpoint speaks the launching specification's transport and serializer, passed as the last two arguments.</summary>
public static class Program
{
   ///<summary>A receiver for nontransactional tommands exercising crash recovery and process hand-over.</summary>
   public const string OutsideWorkComposition = "OutsideWork";
   public const string ReservedPostgresDatabaseVariable = "COMPZE_SPECIFICATION_RESERVED_POSTGRES_DATABASE";

   ///<summary>An exactly-once endpoint whose address the specification asks it to publish after sending a tommand.</summary>
   public const string ExactlyOnceWithDelayedAnnouncement = "ExactlyOnceWithDelayedAnnouncement";

   public const string ExactlyOnceTessagingComposition = "ExactlyOnceTessaging";

   ///<summary>The composition argument selecting the database-less endpoint: guarantee-free distributed Tessaging plus distributed<br/>
   /// Typermedia — the best-effort tevent conversation and the tuery conversation, with nothing persisted anywhere.</summary>
   public const string DatabaselessComposition = "Databaseless";

   ///<summary>The serializer argument selecting Compze's Newtonsoft serializer: the name of the testing <c>Serializer</c> it is.</summary>
   public const string NewtonsoftSerializer = "Newtonsoft";

   ///<summary>The serializer argument selecting Compze's System.Text.Json serializer: the name of the testing <c>Serializer</c> it is.</summary>
   public const string SystemTextJsonSerializer = "SystemTextJson";

   ///<summary>The transport argument selecting named pipes: the name of the testing <c>Transport</c> it is.</summary>
   public const string NamedPipesTransport = "NamedPipes";

   ///<summary>The transport argument selecting TCP, on the loopback address: the name of the testing <c>Transport</c> it is.</summary>
   public const string TcpTransport = "Tcp";

   ///<summary>The transport argument selecting HTTP, served by ASP.NET Core: the name of the testing <c>Transport</c> it is.</summary>
   public const string AspNetCoreTransport = "AspNetCore";

   ///<summary>The first argument that has the process host an <see cref="EndpointRegistryServer"/> rather than an endpoint, followed by<br/>
   /// the work directory and the launching specification's process id: see <see cref="ServeARegistryUntilTheSpecificationProcessEndsAsync"/>.</summary>
   public const string RegistryServerMode = "registry-server";

   ///<summary>The file in the work directory that the registry server's address, such as <c>127.0.0.1:50123</c>, is written to<br/>
   /// once it listens.</summary>
   public const string RegistryServerAddressFileName = "registry-server-address";

   /// <summary>The line the outside worker writes once its endpoint has started and announced itself.</summary>
   public const string OutsideWorkerStarted = "Outside worker started";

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
      MakeNCrunchInstrumentedDependenciesLoadable();
      WriteSQLitesLogToStandardError();

      //Everything this process logs goes to the console the launching specification captures, and Debug is where the delivery
      //machinery narrates itself - each delivery, failure, and backoff - so a cross-process failure report tells this side's
      //whole story.
      CompzeLogger.LogLevel = LogLevel.Debug;

      if(args is [RegistryServerMode, var workDirectoryOfTheServer, var processIdOfTheSpecification])
         return await ServeARegistryUntilTheSpecificationProcessEndsAsync(new DirectoryInfo(workDirectoryOfTheServer), int.Parse(processIdOfTheSpecification, CultureInfo.InvariantCulture));

      var registryName = args[0];
      var workDirectory = new DirectoryInfo(args[1]); //Holds the registry's backing file and, for the exactly-once composition, this process's sqlite database files.
      var specificationProcessId = int.Parse(args[2], CultureInfo.InvariantCulture);
      var composition = args[3];
      var declareTheSerializer = TheSerializerDeclarationFor(args[4]);
      var declareTheTransport = TheTransportDeclarationFor(args[5]);

      using var registry = InterprocessEndpointRegistry.OpenOrCreateSessionLocal(registryName, workDirectory);
      var host = EndpointHost.Production.Create(ContainerBuilderWithTheGenericHostsIntegration);
      await using(host)
      {
         var delayAnnouncement = composition == ExactlyOnceWithDelayedAnnouncement;
         var exactlyOnceEnvironment = new ExactlyOnceTessagingEnvironment(workDirectory, declareTheSerializer, declareTheTransport,
                                                                         delayAnnouncement ? it => it.DiscoverEndpointsThrough(registry) : it => it.ParticipateIn(registry));
         Endpoint endpoint = composition switch
         {
            ExactlyOnceTessagingComposition or ExactlyOnceWithDelayedAnnouncement => host.RegisterEndpoint(new ExactlyOnceTessagingEndpointDeclaration(), exactlyOnceEnvironment),
            OutsideWorkComposition => host.RegisterEndpoint(new OutsideWorkEndpoint(workDirectory), exactlyOnceEnvironment),
            DatabaselessComposition => host.RegisterEndpoint(new DatabaselessEndpointDeclaration(), new DatabaselessEnvironment(registry, declareTheSerializer, declareTheTransport)),
            _ => throw new ArgumentOutOfRangeException(nameof(args), composition, $"Unknown composition argument. Pass {ExactlyOnceTessagingComposition}, {ExactlyOnceWithDelayedAnnouncement}, {OutsideWorkComposition} or {DatabaselessComposition}.")
         };

         await host.StartAsync();
         using var announcement = delayAnnouncement
                                     ? await EndpointHostProcessAnnouncement.PublishWhenRequestedAsync(registry, workDirectory, endpoint.Address._assert().NotNull())
                                     : null;

         //The specification process owns this process's lifetime: it exits (or is killed) when the specifications are done,
         //and we follow — so a crashed test run leaves no orphaned endpoint host processes behind.
         using var specificationProcess = Process.GetProcessById(specificationProcessId);
         if(composition != OutsideWorkComposition) await specificationProcess.WaitForExitAsync();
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

   ///<summary>Hosts an <see cref="EndpointRegistryServer"/> on the loopback address, at a port the operating system picks, and writes<br/>
   /// the address it listens at to <see cref="RegistryServerAddressFileName"/> in <paramref name="workDirectory"/>: for a<br/>
   /// specification whose registry server must be served by another process's thread pool than its own, such as one that holds<br/>
   /// every thread of its own pool. Serves until the specification process ends.</summary>
   static async Task<int> ServeARegistryUntilTheSpecificationProcessEndsAsync(DirectoryInfo workDirectory, int specificationProcessId)
   {
      await using var server = EndpointRegistryServer.StartListeningAt(new IPEndPoint(IPAddress.Loopback, port: 0));
      //Written whole under another name and then renamed, so that the specification never reads half of it.
      var beingWritten = Path.Combine(workDirectory.FullName, RegistryServerAddressFileName + ".being-written");
      await File.WriteAllTextAsync(beingWritten, server.ListensAt.ToString());
      File.Move(beingWritten, Path.Combine(workDirectory.FullName, RegistryServerAddressFileName));

      using var specificationProcess = Process.GetProcessById(specificationProcessId);
      await specificationProcess.WaitForExitAsync();
      return 0;
   }

   ///<summary>A container builder that can also build the child container of a generic host, which the ASP.NET Core transport's<br/>
   /// server runs in.</summary>
   static MicrosoftContainerBuilder ContainerBuilderWithTheGenericHostsIntegration()
   {
      var containerBuilder = new MicrosoftContainerBuilder(new ComponentRegistrar());
      MicrosoftChildContainerHostIntegration.RegisterWith(containerBuilder.Registrar);
      return containerBuilder;
   }

   ///<summary>The exactly-once composition (<see cref="ExactlyOnceTessagingComposition"/>): handles<br/>
   /// <see cref="TommandSentToTheEndpointHostProcess"/> by sending <see cref="TommandSentBackToTheSpecificationProcess"/>.</summary>
   class ExactlyOnceTessagingEndpointDeclaration : ExactlyOnceEndpointDeclaration<EndpointHostProcessEndpointIdentity>
   {
      protected override void RegisterComponents(IComponentRegistrar registrar) => registrar.RequireMappedTypesFromAssemblyContaining<TommandSentToTheEndpointHostProcess>();

      protected override void RegisterExactlyOnceTommandHandlers(IExactlyOnceTommandHandlerRegistrar handle) => handle
         .ForTommand(async (TommandSentToTheEndpointHostProcess _, IUnitOfWorkTommandSender unitOfWorkTommandSender) =>
                        await unitOfWorkTommandSender.SendAsync(new TommandSentBackToTheSpecificationProcess()))
         .ForTommand((ScheduleDeadline schedule, IUnitOfWorkTeventPublisher publisher) => publisher.PublishAtAsync(schedule.Deadline, DateTime.UnixEpoch));

      protected override void RegisterExactlyOnceTeventHandlers(IExactlyOnceTeventHandlerRegistrar handle) => handle
         .ForTevent<IScheduledDeadline>(WaitForTheSpecificationToAllowPublicationAsync);

      static async Task WaitForTheSpecificationToAllowPublicationAsync(IScheduledDeadline deadline)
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
         registrar.ForTommand<ExternalStepInTheHostProcess, ITommandAttempt>(GetReceipt, new TommandExecutionPolicy<ExternalStepInTheHostProcess>
         {
            CancelTryAfter = TimeSpan.FromMinutes(2),
            MaximumConcurrentTries = 1,
            RetryPolicy = RetryPolicy.GiveUpAfter(TimeSpan.Zero)
         });

      TommandHandlerResult GetReceipt(ExternalStepInTheHostProcess step, ITommandAttempt attempt)
      {
         //The external resource is shared by the old worker and its replacement. Overlap fails the actual try.
         using var externalResource = new FileStream(Path.Combine(_workDirectory.FullName, $"{step.Id}.external"), FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);
         using var pipe = new NamedPipeClientStream(".", step.ReceiptPipe, PipeDirection.InOut);
         pipe.Connect(30_000);
         using var writer = new BinaryWriter(pipe, System.Text.Encoding.UTF8, leaveOpen: true);
         writer.Write(attempt.Id.Number);
         writer.Write(attempt.PreviousAttemptWithoutOutcome?.Number ?? 0);
         writer.Flush();
         using var tellOfCancellation = attempt.CancellationToken.Register(() =>
            File.WriteAllText(Path.Combine(_workDirectory.FullName, $"{step.Id}.stopping"), "cancelled"));
         //The external host can keep a receipt for this stable request even if this process dies here.
         if(pipe.ReadByte() != 1) throw new IOException("The external host did not confirm the step.");
         return new TommandHandlerResult(new TommandSentBackToTheSpecificationProcess());
      }
   }

   ///<summary>The database-less composition (<see cref="DatabaselessComposition"/>): guarantee-free distributed Tessaging plus<br/>
   /// distributed Typermedia — handles <see cref="IBestEffortTeventPublishedByTheSpecificationProcess"/> by publishing<br/>
   /// <see cref="BestEffortTeventPublishedByTheEndpointHostProcess"/>, answers <see cref="TueryAskedByTheSpecificationProcess"/>, and<br/>
   /// executes the typermedia tommands the specification process posts.</summary>
   class DatabaselessEndpointDeclaration : BestEffortEndpointDeclaration<EndpointHostProcessEndpointIdentity>
   {
      protected override void RegisterComponents(IComponentRegistrar registrar) => registrar.RequireMappedTypesFromAssemblyContaining<TommandSentToTheEndpointHostProcess>();

      ///<summary>Requiring the specification's endpoint makes the reply leg deterministic: the reply is published while handling<br/>
      /// the specification's tevent, which can happen before this process's own reconciliation has met the specification's<br/>
      /// endpoint — held for the required peer, it delivers on first contact instead of vanishing into the discovery race.</summary>
      protected override IReadOnlyList<EndpointId> RequiredPeers => [SpecificationProcessEndpointIdentity.Id];

      protected override void RegisterBestEffortTeventHandlers(IBestEffortTeventHandlerRegistrar handle) => handle
         .ForTevent((IBestEffortTeventPublishedByTheSpecificationProcess _, IUnitOfWorkTeventPublisher teventPublisher) =>
                       teventPublisher.Publish(new BestEffortTeventPublishedByTheEndpointHostProcess()));

      protected override void RegisterTueryHandlers(ITueryHandlerRegistrar handle) => handle
         .ForTuery((TueryAskedByTheSpecificationProcess _) => new AnswerToTheTueryAskedByTheSpecificationProcess(answeredBy: EndpointHostProcessEndpointIdentity.Name))
         .ForTuery(async (TueryTheEndpointHostProcessNeverAnswers _, IRemoteTypermediaCall call) =>
         {
            await Task.Delay(Timeout.InfiniteTimeSpan, call.CancellationToken);
            return new AnswerToTheTueryAskedByTheSpecificationProcess(answeredBy: EndpointHostProcessEndpointIdentity.Name);
         });

      protected override void RegisterTypermediaTommandHandlers(ITypermediaTommandHandlerRegistrar handle) => handle
         .ForTommand((TommandWithAResultPostedByTheSpecificationProcess _) => new ResultOfTheTommandPostedByTheSpecificationProcess(executedBy: EndpointHostProcessEndpointIdentity.Name))
         .ForTommand((VoidTommandPostedByTheSpecificationProcess _) => {});
   }

   ///<summary>Declares the serializer the serializer argument names: the one the launching specification runs on, since both<br/>
   /// sides of a conversation must speak the same.</summary>
   static Action<EndpointBuilder> TheSerializerDeclarationFor(string serializer) => serializer switch
   {
      NewtonsoftSerializer => endpointBuilder => endpointBuilder.NewtonsoftSerializer(),
      SystemTextJsonSerializer => endpointBuilder => endpointBuilder.SystemTextJsonSerializer(),
      _ => throw new ArgumentOutOfRangeException(nameof(serializer), serializer, $"Unknown serializer argument. Pass {NewtonsoftSerializer} or {SystemTextJsonSerializer}.")
   };

   ///<summary>Declares the transport the transport argument names: the one the launching specification runs on, since both<br/>
   /// sides of a conversation must speak the same.</summary>
   static Action<EndpointBuilder> TheTransportDeclarationFor(string transport) => transport switch
   {
      NamedPipesTransport => endpointBuilder => endpointBuilder.NamedPipeEndpointTransport(),
      TcpTransport => endpointBuilder => endpointBuilder.TcpEndpointTransport(listenOn: IPAddress.Loopback),
      AspNetCoreTransport => endpointBuilder => endpointBuilder.AspNetCoreEndpointTransport(),
      _ => throw new ArgumentOutOfRangeException(nameof(transport), transport, $"Unknown transport argument. Pass {NamedPipesTransport}, {TcpTransport} or {AspNetCoreTransport}.")
   };

   ///<summary>The exactly-once composition uses the specification's transport and serializer, discovers peers through the shared registry,<br/>
   /// and uses either its SQLite file or the reserved PostgreSQL database. The late-discovery specification controls publication through <see cref="EndpointHostProcessAnnouncement"/>.</summary>
   class ExactlyOnceTessagingEnvironment : IEndpointEnvironment
   {
      readonly Action<EndpointBuilder> _declareDiscovery;
      readonly DirectoryInfo _workDirectory;
      readonly Action<EndpointBuilder> _declareTheSerializer;
      readonly Action<EndpointBuilder> _declareTheTransport;

      internal ExactlyOnceTessagingEnvironment(DirectoryInfo workDirectory, Action<EndpointBuilder> declareTheSerializer, Action<EndpointBuilder> declareTheTransport, Action<EndpointBuilder> declareDiscovery)
      {
         _declareDiscovery = declareDiscovery;
         _workDirectory = workDirectory;
         _declareTheSerializer = declareTheSerializer;
         _declareTheTransport = declareTheTransport;
      }

      public void Configure(EndpointBuilder endpointBuilder)
      {
         _declareTheTransport(endpointBuilder);
         _declareTheSerializer(endpointBuilder);
         _declareDiscovery(endpointBuilder);
      }

      public void ConfigureDomainDatabase(ExactlyOnceEndpointBuilder endpointBuilder)
      {
         if(Environment.GetEnvironmentVariable(ReservedPostgresDatabaseVariable) is {} reserved)
            endpointBuilder.ConfigurePersistence(registrar => registrar
               .Register(Singleton.For<IConfigurationParameterProvider>().Instance(new ReservedDatabase(reserved)))
               .PgSqlDomainDatabase("outside-step").PgSqlTessagingSqlLayer());
         else endpointBuilder.SqliteDomainDatabase(new FileInfo(Path.Combine(_workDirectory.FullName, EndpointHostProcessEndpointIdentity.Name + ".sqlite")));
      }

      sealed class ReservedDatabase(string connectionString) : IConfigurationParameterProvider
      {
         readonly string _connectionString = connectionString;
         public string GetString(string parameterName, string? valueIfMissing = null) => _connectionString;
      }
   }

   ///<summary>The environment of the database-less composition: the specification's transport and serializer, and participation in<br/>
   /// the shared registry — no database, no configuration, nothing persisted anywhere in this process.</summary>
   class DatabaselessEnvironment : IEndpointEnvironment
   {
      readonly InterprocessEndpointRegistry _registry;
      readonly Action<EndpointBuilder> _declareTheSerializer;
      readonly Action<EndpointBuilder> _declareTheTransport;

      internal DatabaselessEnvironment(InterprocessEndpointRegistry registry, Action<EndpointBuilder> declareTheSerializer, Action<EndpointBuilder> declareTheTransport)
      {
         _registry = registry;
         _declareTheSerializer = declareTheSerializer;
         _declareTheTransport = declareTheTransport;
      }

      public void Configure(EndpointBuilder endpointBuilder)
      {
         _declareTheTransport(endpointBuilder);
         _declareTheSerializer(endpointBuilder);
         endpointBuilder.ParticipateIn(_registry);
      }

      public void ConfigureDomainDatabase(ExactlyOnceEndpointBuilder endpointBuilder) {}
   }

   ///<summary>Has SQLite write its own log, of its errors and warnings, to standard error, which the launching specification captures: a<br/>
   /// <c>disk I/O error</c> then comes with the operating system's error behind it, and a database a killed process left behind with<br/>
   /// what SQLite recovered of it. SQLite accepts its log only before its first use, so this runs first.</summary>
   static void WriteSQLitesLogToStandardError()
   {
      SQLitePCL.Batteries_V2.Init();
      var result = SQLitePCL.raw.sqlite3_config_log((_, errorCode, message) => Console.Error.WriteLine($"SQLite log, code {errorCode}: {message}"), null);
      Contract.State.Assert(result == SQLitePCL.raw.SQLITE_OK, () => $"SQLite refused to take its log, with result code {result}.");
   }

   ///<summary>The name of the environment variable through which the specification that launches this process passes the directory<br/>
   /// holding the NCrunch runtime assemblies — its own base directory. Set only when the specification runs under NCrunch.</summary>
   public const string NCrunchRuntimeAssemblyDirectoryVariableName = "COMPZE_NCRUNCH_RUNTIME_ASSEMBLY_DIRECTORY";

   ///<summary>NCrunch coverage-instruments the assemblies it builds, making their code call into NCrunch runtime assemblies — which are<br/>
   /// not part of this process's dependency closure, so the first instrumented dependency to execute would die failing to load them.<br/>
   /// The specification that launches this process passes the directory holding those assemblies through<br/>
   /// <see cref="NCrunchRuntimeAssemblyDirectoryVariableName"/>; outside NCrunch the variable is absent and this method installs nothing.</summary>
   static void MakeNCrunchInstrumentedDependenciesLoadable()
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
