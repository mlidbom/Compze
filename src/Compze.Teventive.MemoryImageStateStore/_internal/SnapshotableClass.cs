using Compze.Teventive.Taggregates;

namespace Compze.Teventive.MemoryImageStateStore._internal;

///<summary>What a taggregate class says of its snapshots.</summary>
static class SnapshotableClass
{
   ///<summary>The type of the snapshots of <paramref name="taggregateClass"/>: the TSnapshot of its <see cref="ISnapshotable{TSelf,TSnapshot}"/>.<br/>
   /// Null for a class that isn't snapshotable as itself, which a store persists nothing of.</summary>
   internal static Type? FindSnapshotType(Type taggregateClass) =>
      taggregateClass.GetInterfaces()
                     .SingleOrDefault(it => it.IsGenericType && it.GetGenericTypeDefinition() == typeof(ISnapshotable<,>) && it.GenericTypeArguments[0] == taggregateClass)
                    ?.GenericTypeArguments[1];
}
