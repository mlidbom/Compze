using Compze.Teventive.Taggregates.Tevents;

namespace Compze.Teventive.TeventStore.QueryModels.SelfGeneratingQueryModels;

public abstract partial class SelfGeneratingQueryModel<TQueryModel, TTaggregateTevent>
   where TQueryModel : SelfGeneratingQueryModel<TQueryModel, TTaggregateTevent>
   where TTaggregateTevent : class, ITaggregateTevent
{
   ///<summary>An entity that a <typeparamref name="TEntityRemovedTevent"/> removes from its collection, once the tevent has reached the entity's appliers.</summary>
   public abstract class Entity<TEntity, TEntityTevent, TEntityCreatedTevent, TEntityRemovedTevent, TTeventEntityIdGetter> :
      Entity<TEntity, TEntityTevent, TEntityCreatedTevent, TTeventEntityIdGetter>
      where TEntityTevent : class, TTaggregateTevent
      where TEntityCreatedTevent : TEntityTevent
      where TEntityRemovedTevent : TEntityTevent
      where TEntity : Entity<TEntity, TEntityTevent, TEntityCreatedTevent, TEntityRemovedTevent, TTeventEntityIdGetter>
      where TTeventEntityIdGetter : IGetTaggregateEntityTeventEntityId<TEntityTevent>
   {
      ///<summary>Declares the tevent appliers of <typeparamref name="TEntity"/>, as the entity's do, with the routes in the same order, letting its <typeparamref name="TEntityRemovedTevent"/> reach no applier:<br/>
      /// its collection removes it once the tevent has reached any it has.</summary>
      protected new static TeventRouting<TEntity, TEntityTevent> DeclareAppliers(Action<TeventRouting<TEntity, TEntityTevent>.Declaration> declare) =>
         DeclareEntityAppliers(it =>
         {
            it.IgnoreUnhandled<TEntityRemovedTevent>();
            declare(it);
         });

      ///<summary>A collection of the entities of <paramref name="parent"/>, the query model or component whose routing routes their tevents to it.</summary>
#pragma warning disable CA1000 //rationale:violation-approved:Magnus-2026-12-09: Called through the concrete entity class, such as Address.CreateSelfManagingCollection(this), so no caller writes a type argument.
      public new static ICollectionManager CreateSelfManagingCollection(IParent parent) => new CollectionManager(parent);
#pragma warning restore CA1000

      new class CollectionManager(IParent parent) : Entity<TEntity, TEntityTevent, TEntityCreatedTevent, TTeventEntityIdGetter>.CollectionManager(parent)
      {
         protected override bool IsRemovalTevent(TEntityTevent tevent) => tevent is TEntityRemovedTevent;
      }
   }
}
