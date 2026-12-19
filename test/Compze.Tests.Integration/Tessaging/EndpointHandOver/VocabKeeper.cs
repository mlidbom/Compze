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

///<summary>An exactly-once endpoint whose container keeps vocabs in a memory image state store in the endpoint's domain database. The store<br/>
/// waits for no other memory image to release its tables, so its first load fails at once while another holds them. That first load runs<br/>
/// once the endpoint is claimed, reading the vocab with the id the declaration is given, and the declaration records what it read.<br/>
/// It hands over between processes if it is given how long to wait for that. The disposal of its container waits to pass through the gate it<br/>
/// is given, so a specification can hold that disposal (<see cref="ComponentWhoseDisposalPassesThroughAGate"/>). Its deferred handler of<br/>
/// <see cref="AppendToTheMeaning"/> appends the tommand's number to the vocab's meaning, passing through the gate it is given at each try,<br/>
/// and fails every try while it is told to. When claimed, it also sends itself an append of each number it is told to, and last passes<br/>
/// through the gate it is given for that, or gives up waiting there once its start is interrupted. It runs the work it is given when asked<br/>
/// to hand over, if it is given any, and answers <see cref="TheMeaningOfTheVocab"/> with the meaning its store holds. Its container's clock is<br/>
/// the one it is given, if any.</summary>
sealed class VocabKeeper : ExactlyOnceEndpointDeclaration<VocabKeeper>, IEndpointIdentity
{
   readonly EntityId _vocabId;
   readonly WaitTimeout? _handOverWaitingAtMost;
   readonly IThreadGate _containerDisposal;
   readonly IThreadGate _triesToAppend;
   readonly Func<bool> _failsEveryTryToAppend;
   readonly Func<IReadOnlyList<int>> _numbersToSendItselfAnAppendOfWhenClaimed;
   readonly IThreadGate _workWhenClaimed;
   readonly Func<IRootResolver, CancellationToken, Task>? _workWhenAskedToHandOver;
   readonly TimeProvider? _clock;

   internal VocabKeeper(EntityId vocabId, WaitTimeout? handOverWaitingAtMost, IThreadGate containerDisposal, IThreadGate triesToAppend, Func<bool> failsEveryTryToAppend, Func<IReadOnlyList<int>> numbersToSendItselfAnAppendOfWhenClaimed, IThreadGate workWhenClaimed, Func<IRootResolver, CancellationToken, Task>? workWhenAskedToHandOver, TimeProvider? clock)
   {
      _vocabId = vocabId;
      _handOverWaitingAtMost = handOverWaitingAtMost;
      _containerDisposal = containerDisposal;
      _triesToAppend = triesToAppend;
      _failsEveryTryToAppend = failsEveryTryToAppend;
      _numbersToSendItselfAnAppendOfWhenClaimed = numbersToSendItselfAnAppendOfWhenClaimed;
      _workWhenClaimed = workWhenClaimed;
      _workWhenAskedToHandOver = workWhenAskedToHandOver;
      _clock = clock;
   }

   public static string Name => nameof(VocabKeeper);
   public static EndpointId Id { get; } = new(Guid.Parse("5B0E7C2A-93D4-4E1F-8A6B-2C7D9F31E480"));

   ///<summary>The question of the vocab the store's first load read once the endpoint was claimed: null until then, and when the store held no<br/>
   /// such vocab.</summary>
   internal string? QuestionReadWhenClaimed { get; private set; }

   ///<summary>The meaning of the vocab the store's first load read once the endpoint was claimed, as <see cref="QuestionReadWhenClaimed"/>.</summary>
   internal string? MeaningReadWhenClaimed { get; private set; }

   protected override void RegisterComponents(IComponentRegistrar registrar) =>
      registrar.RequireIntegrationTestTypeMappings()
               .MemoryImageStateStore(store => store.Taggregate(dependencies => new StoredVocab(dependencies))
                                                     .StoredInTheDomainDatabase(rows => rows.ClassNamed<StoredVocab>("vocab")))
               .Register(Singleton.For<ComponentWhoseDisposalPassesThroughAGate>().CreatedBy(() => new ComponentWhoseDisposalPassesThroughAGate(_containerDisposal)));

   protected override void RegisterDeferredTommandHandlers(IDeferredTommandHandlerRegistrar handle) => handle
      .ForTommand<AppendToTheMeaning>(async (tommand, unitOfWork) =>
      {
         await _triesToAppend.AwaitPassThroughAsync();
         if(_failsEveryTryToAppend()) throw new InvalidOperationException($"This instance fails every try to append {tommand.Number} to the meaning.");
         var vocab = await unitOfWork.Resolve<ITaggregateStoreUpdater>().GetForUpdateAsync<StoredVocab>(_vocabId);
         vocab.ChangeMeaning(vocab.Meaning + tommand.Number);
      });

   protected override void RegisterTueryHandlers(ITueryHandlerRegistrar handle) =>
      handle.ForTuery((TheMeaningOfTheVocab _, IScopeResolver scope) => new TheVocabsMeaning(scope.Resolve<ITaggregateStoreReader>().Get<StoredVocab>(_vocabId).Meaning));

   protected override void Declare(ExactlyOnceEndpointBuilder endpoint)
   {
      if(_clock is {} clock) endpoint.Registrar.Register(Singleton.For<TimeProvider>().Instance(clock));
      if(_handOverWaitingAtMost is {} waitingAtMost) endpoint.HandsOverBetweenProcesses(waitingAtMost);
      if(_workWhenAskedToHandOver is {} workWhenAskedToHandOver) endpoint.WhenAskedToHandOver(workWhenAskedToHandOver);
      endpoint.WhenClaimed(async (resolver, cancellationToken) =>
      {
         resolver.Resolve<ComponentWhoseDisposalPassesThroughAGate>(); //Created, so that the container disposes it.
         if(resolver.Resolve<ITaggregateStoreReader>().TryGet<StoredVocab>(_vocabId, out var vocab))
         {
            QuestionReadWhenClaimed = vocab.Question;
            MeaningReadWhenClaimed = vocab.Meaning;
         }

         if(_numbersToSendItselfAnAppendOfWhenClaimed() is [_, ..] numbers) await SendItselfAnAppendOfEachAsync(resolver, numbers);
         await _workWhenClaimed.AwaitPassThroughAsync(cancellationToken);
      });
   }

   ///<summary>Sends the endpoint whose resolver is <paramref name="resolver"/> an <see cref="AppendToTheMeaning"/> of each of <paramref name="numbers"/>,<br/>
   /// in that order, in one unit of work.</summary>
   internal static Task SendItselfAnAppendOfEachAsync(IRootResolver resolver, IReadOnlyList<int> numbers) =>
      resolver.Resolve<IScopeFactory>().ExecuteUnitOfWorkAsync(async unitOfWork =>
      {
         var sender = unitOfWork.Resolve<IUnitOfWorkTommandSender>();
         foreach(var number in numbers) await sender.SendAsync(new AppendToTheMeaning(number));
      });
}

///<summary>A component of an endpoint's container whose disposal waits to pass through <paramref name="gate"/>: a specification holds the<br/>
/// container's disposal by closing the gate.</summary>
sealed class ComponentWhoseDisposalPassesThroughAGate(IThreadGate gate) : IDisposable
{
   readonly IThreadGate _gate = gate;

   public void Dispose() => _gate.AwaitPassThrough();
}

///<summary>Appends <see cref="Number"/> to the meaning of the vocab a <see cref="VocabKeeper"/> keeps: a deferred tommand, which the endpoint's<br/>
/// inbox handles, in the order the tommands were sent.</summary>
sealed class AppendToTheMeaning(int number) : Remotable.ExactlyOnce.Tommand
{
   public int Number { get; } = number;
}

///<summary>Asks a <see cref="VocabKeeper"/> for the meaning of the vocab it keeps: a tuery another endpoint can send it, which its<br/>
/// typermedia handler answers.</summary>
sealed class TheMeaningOfTheVocab : Remotable.NonTransactional.Tueries.Tuery<TheVocabsMeaning>;

///<summary>The meaning of the vocab a <see cref="VocabKeeper"/> keeps, as it answers <see cref="TheMeaningOfTheVocab"/>.</summary>
sealed class TheVocabsMeaning(string meaning)
{
   public string Meaning { get; private set; } = meaning;
}
