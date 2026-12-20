using Compze.Abstractions;
using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.Tessaging.Endpoints;
using Compze.Tessaging.Endpoints.ExactlyOnce;
using Compze.Tessaging.TessageBus;
using Compze.Tessaging.TessageTypes;
using Compze.Tessaging.Typermedia;
using Compze.Teventive.MemoryImageStateStore;
using Compze.Teventive.TaggregateStores;
using Compze.Tests.Integration.CQRS.MemoryImageStateStore;
using Compze.Threading;
using Compze.Threading.Testing;
using Compze.UnitOfWork;

namespace Compze.Tests.Integration.Tessaging.EndpointHandOver;

///<summary>An exactly-once endpoint that stores vocabs in a memory image state store. Its claim callback<br/>
/// loads the vocab before listening and can send itself deferred <see cref="AppendMeaningTommand"/>s.<br/>
/// Each handling attempt passes through a gate and can fail on demand. A separate gate controls container<br/>
/// disposal. An optional handover request callback runs before shutdown.</summary>
sealed class VocabStorageEndpoint : ExactlyOnceEndpointDeclaration<VocabStorageEndpoint>, IEndpointIdentity
{
   readonly EntityId _vocabId;
   readonly WaitTimeout? _handoverTimeout;
   readonly IThreadGate _containerDisposal;
   readonly IThreadGate _appendAttemptGate;
   readonly Func<bool> _shouldFailAppend;
   readonly Func<IReadOnlyList<int>> _getClaimAppendNumbers;
   readonly IThreadGate _claimCallbackGate;
   readonly Func<IRootResolver, CancellationToken, Task>? _handoverRequestCallback;
   readonly TimeProvider _clock;

   internal VocabStorageEndpoint(EntityId vocabId, WaitTimeout? handoverTimeout, IThreadGate containerDisposal, IThreadGate appendAttemptGate, Func<bool> shouldFailAppend, Func<IReadOnlyList<int>> getClaimAppendNumbers, IThreadGate claimCallbackGate, Func<IRootResolver, CancellationToken, Task>? handoverRequestCallback, TimeProvider clock)
   {
      _vocabId = vocabId;
      _handoverTimeout = handoverTimeout;
      _containerDisposal = containerDisposal;
      _appendAttemptGate = appendAttemptGate;
      _shouldFailAppend = shouldFailAppend;
      _getClaimAppendNumbers = getClaimAppendNumbers;
      _claimCallbackGate = claimCallbackGate;
      _handoverRequestCallback = handoverRequestCallback;
      _clock = clock;
   }

   public static string Name => nameof(VocabStorageEndpoint);
   public static EndpointId Id { get; } = new(Guid.Parse("5B0E7C2A-93D4-4E1F-8A6B-2C7D9F31E480"));

   ///<summary>The question of the vocab the store's first load read once the endpoint was claimed: null until then, and when the store held no<br/>
   /// such vocab.</summary>
   internal string? QuestionReadWhenClaimed { get; private set; }

   ///<summary>The meaning of the vocab the store's first load read once the endpoint was claimed, as <see cref="QuestionReadWhenClaimed"/>.</summary>
   internal string? MeaningReadWhenClaimed { get; private set; }

   protected override void RegisterComponents(IComponentRegistrar registrar) =>
      registrar.RequireIntegrationTestTypeMappings()
               .MemoryImageStateStore(store => store.Taggregate(dependencies => new StoredVocab(dependencies))
                                                     .StoreInDomainDatabase())
               .Register(Singleton.For<GatedDisposable>().CreatedBy(() => new GatedDisposable(_containerDisposal)));

   protected override void RegisterDeferredTommandHandlers(IDeferredTommandHandlerRegistrar handle) => handle
      .ForTommand<AppendMeaningTommand>(async (tommand, unitOfWork) =>
      {
         await _appendAttemptGate.AwaitPassThroughAsync();
         if(_shouldFailAppend()) throw new InvalidOperationException($"This instance fails every handling attempt to append {tommand.Number} to the meaning.");
         var vocab = await unitOfWork.Resolve<ITaggregateStoreUpdater>().GetForUpdateAsync<StoredVocab>(_vocabId);
         vocab.ChangeMeaning(vocab.Meaning + tommand.Number);
      });

   protected override void RegisterTueryHandlers(ITueryHandlerRegistrar handle) =>
      handle.ForTuery((VocabMeaningTuery _, IScopeResolver scope) => new VocabMeaningResource(scope.Resolve<ITaggregateStoreReader>().Get<StoredVocab>(_vocabId).Meaning));

   protected override void Declare(ExactlyOnceEndpointBuilder endpoint)
   {
      endpoint.Registrar.Register(Singleton.For<TimeProvider>().Instance(_clock));
      if(_handoverTimeout is {} handoverTimeout) endpoint.EnableProcessHandover(handoverTimeout);
      if(_handoverRequestCallback is {} handoverRequestCallback) endpoint.OnHandoverRequested(handoverRequestCallback);
      endpoint.OnClaimed(async (resolver, cancellationToken) =>
      {
         resolver.Resolve<GatedDisposable>(); //Created, so that the container disposes it.
         if(resolver.Resolve<ITaggregateStoreReader>().TryGet<StoredVocab>(_vocabId, out var vocab))
         {
            QuestionReadWhenClaimed = vocab.Question;
            MeaningReadWhenClaimed = vocab.Meaning;
         }

         if(_getClaimAppendNumbers() is [_, ..] numbers) await SendAppendTommandsToSelfAsync(resolver, numbers);
         await _claimCallbackGate.AwaitPassThroughAsync(cancellationToken);
      });
   }

   ///<summary>Sends the endpoint whose resolver is <paramref name="resolver"/> an <see cref="AppendMeaningTommand"/> of each of <paramref name="numbers"/>,<br/>
   /// in that order, in one unit of work.</summary>
   internal static Task SendAppendTommandsToSelfAsync(IRootResolver resolver, IReadOnlyList<int> numbers) =>
      resolver.Resolve<IScopeFactory>().ExecuteUnitOfWorkAsync(async unitOfWork =>
      {
         var sender = unitOfWork.Resolve<IUnitOfWorkTommandSender>();
         foreach(var number in numbers) await sender.SendAsync(new AppendMeaningTommand(number));
      });
}

///<summary>A component of an endpoint's container whose disposal waits to pass through <paramref name="gate"/>: a specification holds the<br/>
/// container's disposal by closing the gate.</summary>
sealed class GatedDisposable(IThreadGate gate) : IDisposable
{
   readonly IThreadGate _gate = gate;

   public void Dispose() => _gate.AwaitPassThrough();
}

///<summary>Appends <see cref="Number"/> to the stored meaning. The inbox handles deferred tommands in send order.</summary>
sealed class AppendMeaningTommand(int number) : Remotable.ExactlyOnce.Tommand
{
   public int Number { get; } = number;
}

///<summary>Requests the stored meaning from <see cref="VocabStorageEndpoint"/>.</summary>
sealed class VocabMeaningTuery : Remotable.NonTransactional.Tueries.Tuery<VocabMeaningResource>;

///<summary>The result of <see cref="VocabMeaningTuery"/>.</summary>
sealed class VocabMeaningResource(string meaning)
{
   public string Meaning { get; private set; } = meaning;
}
