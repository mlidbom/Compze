using System.Diagnostics;
using Compze.Abstractions;
using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.Hosting.SameMachine;
using Compze.Internals.SystemCE.TransactionsCE;
using Compze.Internals.Testing;
using Compze.Tessaging.Endpoints;
using Compze.Tessaging.Endpoints.ExactlyOnce;
using Compze.Tessaging.TessageBus;
using Compze.Teventive.MemoryImageStateStore.MicrosoftSql.Wiring;
using Compze.Teventive.MemoryImageStateStore.MySql.Wiring;
using Compze.Teventive.MemoryImageStateStore.PostgreSql.Wiring;
using Compze.Teventive.TaggregateStores;
using Compze.Tests.Infrastructure.Matrix;
using Compze.Tests.Integration.CQRS.MemoryImageStateStore;
using Compze.Threading;
using Compze.Threading.Testing;

namespace Compze.Tests.Integration.Tessaging.EndpointHandOver;

///<summary>An instance of the <see cref="VocabKeeper"/> endpoint, in a container of its own, cloned from a root whose test database pool every<br/>
/// instance shares: so every instance joins one domain database, and contends for the endpoint's process lock and the store's tables as<br/>
/// processes do. The locks aren't reentrant, so two containers in one process contend for them as two processes would.</summary>
sealed class VocabKeeperInstance : IAsyncDisposable
{
   readonly VocabKeeper _declaration;
   int _runsOfTheWorkWhenAskedToHandOver;

   ///<param name="handOverWaitingAtMost">Whether the instance hands over between processes, and how long its start waits for it. One that does<br/>
   /// declares work to run when asked to hand over too: <see cref="WorkWhenAskedToHandOver"/>.</param>
   ///<param name="declaresWorkWhenAskedToHandOverWithoutHandingOver">Whether it declares that work even when it doesn't hand over.</param>
   ///<param name="participatesIn">The registry the instance announces itself to, and discovers its peers through, if any.</param>
   internal VocabKeeperInstance(IDependencyInjectionContainer root, EntityId vocabId, WaitTimeout? handOverWaitingAtMost, bool declaresWorkWhenAskedToHandOverWithoutHandingOver = false, InterprocessEndpointRegistry? participatesIn = null)
   {
      var declaresWorkWhenAskedToHandOver = handOverWaitingAtMost != null || declaresWorkWhenAskedToHandOverWithoutHandingOver;
      _declaration = new VocabKeeper(vocabId, handOverWaitingAtMost, ContainerDisposal, TriesToAppend, () => FailsEveryTryToAppend, () => NumbersToSendItselfAnAppendOfWhenClaimed, WorkWhenClaimed,
                                     declaresWorkWhenAskedToHandOver ? RunTheWorkWhenAskedToHandOverAsync : null);
      Endpoint = _declaration.Build(root.CreateCloneContainerBuilder(), new Environment(participatesIn));
   }

   internal ExactlyOnceEndpoint Endpoint { get; }

   ///<summary>The work the endpoint runs when asked to hand over, given the cancellation token the endpoint gives it: nothing, unless a<br/>
   /// specification sets it.</summary>
   internal Func<CancellationToken, Task> WorkWhenAskedToHandOver { get; set; } = _ => Task.CompletedTask;

   ///<summary>How many times the endpoint has run its work when asked to hand over (<see cref="WorkWhenAskedToHandOver"/>).</summary>
   internal int RunsOfTheWorkWhenAskedToHandOver => Volatile.Read(ref _runsOfTheWorkWhenAskedToHandOver);

   Task RunTheWorkWhenAskedToHandOverAsync(IRootResolver resolver, CancellationToken cancellationToken)
   {
      Interlocked.Increment(ref _runsOfTheWorkWhenAskedToHandOver);
      return WorkWhenAskedToHandOver(cancellationToken);
   }

   ///<summary>The gate the disposal of the endpoint's container waits to pass through: open, unless a specification closes it to hold that disposal.</summary>
   internal IThreadGate ContainerDisposal { get; } = IThreadGate.NewOpen(WaitTimeout.Seconds(60), "the disposal of a VocabKeeper's container");

   ///<summary>The gate each try of the endpoint's handler of <see cref="AppendToTheMeaning"/> passes through: open, so it counts the tries.</summary>
   internal IThreadGate TriesToAppend { get; } = IThreadGate.NewOpen(WaitTimeout.Seconds(30), "the tries of a VocabKeeper to append to the meaning");

   ///<summary>The gate the endpoint's work when claimed passes through last, unless its start is interrupted first: open, unless a<br/>
   /// specification closes it to hold the start in that work.</summary>
   internal IThreadGate WorkWhenClaimed { get; } = IThreadGate.NewOpen(WaitTimeout.Seconds(30), "the work of a VocabKeeper when claimed");

   ///<summary>Whether every try of the endpoint's handler of <see cref="AppendToTheMeaning"/> fails: false unless a specification sets it.</summary>
   internal bool FailsEveryTryToAppend { get; set; }

   ///<summary>The numbers the endpoint sends itself an <see cref="AppendToTheMeaning"/> of when claimed, in one unit of work: none unless a<br/>
   /// specification sets them.</summary>
   internal IReadOnlyList<int> NumbersToSendItselfAnAppendOfWhenClaimed { get; set; } = [];

   ///<inheritdoc cref="VocabKeeper.QuestionReadWhenClaimed"/>
   internal string? QuestionReadWhenClaimed => _declaration.QuestionReadWhenClaimed;

   ///<inheritdoc cref="VocabKeeper.MeaningReadWhenClaimed"/>
   internal string? MeaningReadWhenClaimed => _declaration.MeaningReadWhenClaimed;

   ///<summary>Adds a vocab with <paramref name="vocabId"/> and <paramref name="question"/>, in a unit of work of the endpoint's own.</summary>
   internal void AddAVocab(EntityId vocabId, string question) =>
      Endpoint.ServiceLocator.Resolve<IScopeFactory>().ExecuteUnitOfWork(unitOfWork => StoredVocab.Create(unitOfWork.Resolve<ITaggregateStoreUpdater>(), vocabId, question));

   ///<summary>Changes the meaning of the vocab with <paramref name="vocabId"/> to <paramref name="meaning"/>, in a unit of work of the endpoint's<br/>
   /// own, which runs <paramref name="whilePreparingTheCommit"/> as its transaction prepares to commit: while the store's write is under way.</summary>
   internal void ChangeTheMeaning(EntityId vocabId, string meaning, Action whilePreparingTheCommit) =>
      Endpoint.ServiceLocator.Resolve<IScopeFactory>().ExecuteUnitOfWork(unitOfWork =>
      {
         unitOfWork.Resolve<ITaggregateStoreUpdater>().GetForUpdate<StoredVocab>(vocabId).ChangeMeaning(meaning);
         new VolatileLambdaTransactionParticipant(onPrepare: whilePreparingTheCommit).EnsureEnlistedInAnyAmbientTransaction();
      });

   ///<summary>Sends the endpoint itself an <see cref="AppendToTheMeaning"/> of each of <paramref name="numbers"/>, in that order, in one unit of work.</summary>
   internal Task SendItselfAnAppendOfEachAsync(IReadOnlyList<int> numbers) => VocabKeeper.SendItselfAnAppendOfEachAsync(Endpoint.ServiceLocator, numbers);

   ///<summary>The meaning of the vocab with <paramref name="vocabId"/>, as the endpoint's store holds it.</summary>
   internal string TheMeaningOf(EntityId vocabId) => Endpoint.ServiceLocator.Resolve<ITaggregateStoreReader>().Get<StoredVocab>(vocabId).Meaning;

   public ValueTask DisposeAsync() => Endpoint.DisposeAsync();

   ///<summary>The current test's transport and serializer, and its persistence layer's domain database, named for the endpoint, with the<br/>
   /// memory image state store's tables in it; and a place in <paramref name="participatesIn"/>, if given.</summary>
   sealed class Environment(InterprocessEndpointRegistry? participatesIn) : IEndpointEnvironment
   {
      readonly InterprocessEndpointRegistry? _participatesIn = participatesIn;

      public void Configure(EndpointBuilder builder)
      {
         builder.TransportProtocol(registrar => registrar.CurrentTestsEndpointTransport());
         builder.Serializer(registrar => registrar.CurrentTestsSerializersIfNotClonedContainer());
         if(_participatesIn is {} registry) builder.ParticipateIn(registry);
      }

      public void ConfigureDomainDatabase(ExactlyOnceEndpointBuilder builder) =>
         builder.ConfigurePersistence(registrar => TheMemoryImageStateStoresSqlLayer(registrar.CurrentTestsEndpointPersistence(builder.Configuration.Id.ToString())));

      static IComponentRegistrar TheMemoryImageStateStoresSqlLayer(IComponentRegistrar registrar) => TestEnv.SqlLayer switch
      {
         SqlLayer.MsSql => registrar.MsSqlMemoryImageStateStoreSqlLayer(),
         SqlLayer.MySql => registrar.MySqlMemoryImageStateStoreSqlLayer(),
         SqlLayer.PgSql => registrar.PgSqlMemoryImageStateStoreSqlLayer(),
         _              => throw new UnreachableException($"{TestEnv.SqlLayer} is not a {nameof(SqlLayer)}.")
      };
   }
}
