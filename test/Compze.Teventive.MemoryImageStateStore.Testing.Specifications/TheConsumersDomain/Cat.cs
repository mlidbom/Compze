using Compze.Abstractions;
using Compze.Teventive.Taggregates;
using Compze.Teventive.Taggregates.BaseClasses;

namespace Compze.Teventive.MemoryImageStateStore.Testing.Specifications.TheConsumersDomain;

#pragma warning disable CA1812 //Built by the consumer's application, never by the specifications.

///<summary>A cat, a taggregate that a memory image state store persists as a <see cref="CatSnapshot"/>.</summary>
sealed class Cat : Taggregate<Cat, ICatTevent, CatTevent, ICatTevent<ICatTevent>, CatTevent<CatTevent>>, ISnapshotable<Cat, CatSnapshot>
{
   static readonly TeventRouting<Cat, ICatTevent> Appliers = DeclareAppliers(it => it.IgnoreUnhandled<ICatTevent>());

   string _name = "";

   protected override TeventRouting TeventAppliers => Appliers;

   public Cat(TaggregateDependencies dependencies) : base(dependencies) {}

   public CatSnapshot TakeSnapshot() => new(Id, _name, collar: Option.None);

   public void RestoreFrom(CatSnapshot snapshot)
   {
      RestoreIdentity(snapshot.Id);
      _name = snapshot.Name;
   }
}
