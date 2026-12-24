using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.Hosting.SameMachine;
using Compze.Tests.Infrastructure.Clock;
using Compze.Internals.TransactionsBX;
using Compze.Tessaging.Endpoints;
using Compze.Tessaging.Endpoints.ExactlyOnce;
using Compze.Tessaging.TessageBus;
using Compze.Tessaging.Tests.Infrastructure.Matrix;
using Compze.Threading;
using Compze.Threading.Testing;
using Compze.UnitOfWork;

namespace Compze.Tessaging.IntegrationSpecifications.ProcessHandover;

///<summary>An instance of the <see cref="VocabEndpoint"/> endpoint, in a container of its own, cloned from a root whose test database pool every<br/>
/// instance shares: so every instance joins one domain database, and contends for the endpoint's process lock as<br/>
/// processes do. The lock isn't reentrant, so two containers in one process contend for it as two processes would. Its container's<br/>
/// clock is one of its own (<see cref="Clock"/>), which a specification advances past what the instance would otherwise wait out.</summary>
sealed class VocabEndpointInstance : IAsyncDisposable
{
   readonly VocabEndpoint _declaration;
   readonly SharedVocab _vocab;
   int _handoverRequestCount;

   ///<param name="handoverTimeout">Whether the instance hands over between processes, and how long its start waits for it. One that does<br/>
   /// also registers a handover request callback: <see cref="HandoverRequestCallback"/>.</param>
   ///<param name="registerCallbackWithoutHandover">Whether it declares that work even when it doesn't hand over.</param>
   ///<param name="registry">The registry the instance announces itself to, and discovers its peers through, if any.</param>
   internal VocabEndpointInstance(IDependencyInjectionContainer root, SharedVocab vocab, WaitTimeout? handoverTimeout, bool registerCallbackWithoutHandover = false, InterprocessEndpointRegistry? registry = null)
   {
      _vocab = vocab;
      var registerHandoverCallback = handoverTimeout != null || registerCallbackWithoutHandover;
      _declaration = new VocabEndpoint(vocab, handoverTimeout, ContainerDisposal, AppendAttemptGate, () => FailAllAppendAttempts, () => ClaimAppendNumbers, ClaimCallbackGate,
                                     registerHandoverCallback ? RunHandoverRequestCallbackAsync : null, Clock);
      Endpoint = _declaration.Build(root.CreateCloneContainerBuilder(), new Environment(registry));
   }

   internal ExactlyOnceEndpoint Endpoint { get; }

   ///<summary>The clock of the instance's container, which follows real time: a specification advances it past the stop's grace and final<br/>
   /// join, the keepalive of a lock, or the wait of a start, rather than wait them out.</summary>
   internal RunningFakeTimeProvider Clock { get; } = new();

   ///<summary>The callback invoked on a handover request. Does nothing by default.</summary>
   internal Func<CancellationToken, Task> HandoverRequestCallback { get; set; } = _ => Task.CompletedTask;

   ///<summary>Number of invocations of <see cref="HandoverRequestCallback"/>.</summary>
   internal int HandoverRequestCount => Volatile.Read(ref _handoverRequestCount);

   Task RunHandoverRequestCallbackAsync(IRootResolver resolver, CancellationToken cancellationToken)
   {
      Interlocked.Increment(ref _handoverRequestCount);
      return HandoverRequestCallback(cancellationToken);
   }

   ///<summary>The gate the disposal of the endpoint's container waits to pass through: open, unless a specification closes it to hold that disposal.</summary>
   internal IThreadGate ContainerDisposal { get; } = IThreadGate.NewOpen(WaitTimeout.Seconds(60), "vocab storage endpoint container disposal");

   ///<summary>Counts handling attempts for <see cref="AppendMeaningTommand"/>.</summary>
   internal IThreadGate AppendAttemptGate { get; } = IThreadGate.NewOpen(WaitTimeout.Seconds(30), "append handling attempts");

   ///<summary>The gate the endpoint's work when claimed passes through last, unless its start is interrupted first: open, unless a<br/>
   /// specification closes it to hold the start in that work.</summary>
   internal IThreadGate ClaimCallbackGate { get; } = IThreadGate.NewOpen(WaitTimeout.Seconds(30), "vocab storage endpoint claim callback");

   ///<summary>When enabled, every handling attempt for <see cref="AppendMeaningTommand"/> fails.</summary>
   internal bool FailAllAppendAttempts { get; set; }

   ///<summary>The numbers the endpoint sends itself an <see cref="AppendMeaningTommand"/> of when claimed, in one unit of work: none unless a<br/>
   /// specification sets them.</summary>
   internal IReadOnlyList<int> ClaimAppendNumbers { get; set; } = [];

   ///<inheritdoc cref="VocabEndpoint.MeaningReadWhenClaimed"/>
   internal string? MeaningReadWhenClaimed => _declaration.MeaningReadWhenClaimed;

   ///<summary>Changes the vocab's meaning to <paramref name="meaning"/> in a unit of work that publishes the change through the endpoint, and runs<br/>
   /// <paramref name="onPrepare"/> as its transaction prepares to commit.</summary>
   internal void ChangeMeaning(string meaning, Action onPrepare) =>
      Endpoint.ServiceLocator.Resolve<IScopeFactory>().ExecuteUnitOfWork(unitOfWork =>
      {
         _vocab.ChangeMeaning(meaning, unitOfWork);
         unitOfWork.Resolve<IUnitOfWorkTeventPublisher>().Publish(new VocabMeaningChanged());
         new VolatileLambdaTransactionParticipant(onPrepare: onPrepare).EnsureEnlistedInAnyAmbientTransaction();
      });

   ///<summary>Sends the endpoint itself an <see cref="AppendMeaningTommand"/> of each of <paramref name="numbers"/>, in that order, in one unit of work.</summary>
   internal Task SendAppendTommandsToSelfAsync(IReadOnlyList<int> numbers) => VocabEndpoint.SendAppendTommandsToSelfAsync(Endpoint.ServiceLocator, numbers);

   public async ValueTask DisposeAsync()
   {
      try
      {
         await Endpoint.DisposeAsync();
      }
      finally
      {
         Clock.Dispose();
      }
   }

   ///<summary>The current test's transport and serializer, and its persistence layer's domain database, named for the endpoint;<br/>
   /// and a place in <paramref name="endpointRegistry"/>, if given.</summary>
   sealed class Environment(InterprocessEndpointRegistry? endpointRegistry) : IEndpointEnvironment
   {
      readonly InterprocessEndpointRegistry? _registry = endpointRegistry;

      public void Configure(EndpointBuilder builder)
      {
         builder.ConfigureTransport(registrar => registrar.RegisterMatrixEndpointTransport());
         if(_registry is {} registry) builder.ParticipateIn(registry);
      }

      public void ConfigureDomainDatabase(ExactlyOnceEndpointBuilder builder) =>
         builder.ConfigurePersistence(registrar => registrar.RegisterMatrixEndpointPersistence(builder.Configuration.Id.ToString()));
   }
}
