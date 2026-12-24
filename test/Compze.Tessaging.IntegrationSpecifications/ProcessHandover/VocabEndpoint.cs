using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.Tessaging.Endpoints;
using Compze.Tessaging.Endpoints.ExactlyOnce;
using Compze.Tessaging.TessageBus;
using Compze.Tessaging.TessageTypes;
using Compze.Tessaging.Typermedia;
using Compze.Threading;
using Compze.Threading.Testing;
using Compze.UnitOfWork;

namespace Compze.Tessaging.IntegrationSpecifications.ProcessHandover;

///<summary>An exactly-once endpoint whose instances work on one <see cref="SharedVocab"/>. Its claim callback<br/>
/// reads the vocab before the endpoint listens, and can send itself deferred <see cref="AppendMeaningTommand"/>s.<br/>
/// Each handling attempt passes through a gate and can fail on demand. A separate gate controls container<br/>
/// disposal. An optional handover request callback runs before shutdown.</summary>
sealed class VocabEndpoint : ExactlyOnceEndpointDeclaration<VocabEndpoint>, IEndpointIdentity
{
   readonly SharedVocab _vocab;
   readonly WaitTimeout? _handoverTimeout;
   readonly IThreadGate _containerDisposal;
   readonly IThreadGate _appendAttemptGate;
   readonly Func<bool> _shouldFailAppend;
   readonly Func<IReadOnlyList<int>> _getClaimAppendNumbers;
   readonly IThreadGate _claimCallbackGate;
   readonly Func<IRootResolver, CancellationToken, Task>? _handoverRequestCallback;
   readonly TimeProvider _clock;

   internal VocabEndpoint(SharedVocab vocab, WaitTimeout? handoverTimeout, IThreadGate containerDisposal, IThreadGate appendAttemptGate, Func<bool> shouldFailAppend, Func<IReadOnlyList<int>> getClaimAppendNumbers, IThreadGate claimCallbackGate, Func<IRootResolver, CancellationToken, Task>? handoverRequestCallback, TimeProvider clock)
   {
      _vocab = vocab;
      _handoverTimeout = handoverTimeout;
      _containerDisposal = containerDisposal;
      _appendAttemptGate = appendAttemptGate;
      _shouldFailAppend = shouldFailAppend;
      _getClaimAppendNumbers = getClaimAppendNumbers;
      _claimCallbackGate = claimCallbackGate;
      _handoverRequestCallback = handoverRequestCallback;
      _clock = clock;
   }

   public static string Name => nameof(VocabEndpoint);
   public static EndpointId Id { get; } = new(Guid.Parse("4285779B-ADBE-4748-9E4F-AF2EE389D768"));

   ///<summary>The vocab's meaning as the claim callback read it: null until the endpoint is claimed.</summary>
   internal string? MeaningReadWhenClaimed { get; private set; }

   protected override void RegisterComponents(IComponentRegistrar registrar) =>
      registrar.RequireIntegrationSpecificationTypeMappings()
               .Register(Singleton.For<GatedDisposable>().CreatedBy(() => new GatedDisposable(_containerDisposal)));

   protected override void RegisterDeferredTommandHandlers(IDeferredTommandHandlerRegistrar handle) => handle
      .ForTommand<AppendMeaningTommand>(async (tommand, unitOfWork) =>
      {
         await _appendAttemptGate.AwaitPassThroughAsync();
         if(_shouldFailAppend()) throw new InvalidOperationException($"This instance fails every handling attempt to append {tommand.Number} to the meaning.");
         _vocab.AppendToMeaning(tommand.Number, unitOfWork);
      });

   protected override void RegisterTueryHandlers(ITueryHandlerRegistrar handle) =>
      handle.ForTuery((VocabMeaningTuery _) => new VocabMeaningResource(_vocab.Meaning));

   protected override void Declare(ExactlyOnceEndpointBuilder endpoint)
   {
      endpoint.Registrar.Register(Singleton.For<TimeProvider>().Instance(_clock));
      if(_handoverTimeout is {} handoverTimeout) endpoint.EnableProcessHandover(handoverTimeout);
      if(_handoverRequestCallback is {} handoverRequestCallback) endpoint.OnHandoverRequested(handoverRequestCallback);
      endpoint.OnClaimed(async (resolver, cancellationToken) =>
      {
         resolver.Resolve<GatedDisposable>(); //Created, so that the container disposes it.
         MeaningReadWhenClaimed = _vocab.Meaning;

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

///<summary>Appends <see cref="Number"/> to the vocab's meaning. The inbox handles deferred tommands in send order.</summary>
sealed class AppendMeaningTommand(int number) : Remotable.ExactlyOnce.Tommand
{
   public int Number { get; } = number;
}

///<summary>Requests the vocab's meaning from <see cref="VocabEndpoint"/>.</summary>
sealed class VocabMeaningTuery : Remotable.NonTransactional.Tueries.Tuery<VocabMeaningResource>;

///<summary>The result of <see cref="VocabMeaningTuery"/>.</summary>
sealed class VocabMeaningResource(string meaning)
{
   public string Meaning { get; private set; } = meaning;
}
