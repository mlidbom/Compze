using Compze.Serialization.Testing.Specifications.TheConsumersDomain;

namespace Compze.Serialization.Testing.Specifications.TheConsumersStores;

///<summary>Serialization samples of the chores that the consumer's <see cref="TheConsumersStores.ChoreQueue"/> stores.</summary>
static class ChoreQueueSamplesExtensions
{
   static readonly DateTimeOffset NewYearsMorning = new(2027, 1, 1, 8, 0, 0, TimeSpan.Zero);

   extension(ISampledStoresBuilder @this)
   {
      internal ISampledStoresBuilder ChoreQueue() => @this.Add(TheConsumersStores.ChoreQueue.Instance);
   }

   extension(ISerializationSamples @this)
   {
      ///<summary>Lists <paramref name="chore"/> as the queue stores it, due on New Year's morning.</summary>
      internal ISerializationSamples Chore<TChore>(TChore chore) where TChore : IChore =>
         @this.Add(TheConsumersStores.ChoreQueue.Instance,
                   SampleValue.IdentifiedByType(new QueuedChore<TChore>(chore, dueAt: NewYearsMorning), storedType: typeof(QueuedChore<TChore>), storedClass: typeof(TChore), identifyingType: typeof(QueuedChore<TChore>)));
   }
}
