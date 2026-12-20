using Compze.Teventive._private.Implementation;
using Compze.Teventive.Taggregates.Tevents;

namespace Compze.Teventive.Taggregates.BaseClasses;

public abstract class TeventiveRemovableEntity<TParent,
                                              TParentTevent,
                                              TParentTeventImplementation,
                                              TEntity,
                                              TEntityTevent,
                                              TEntityTeventImplementation,
                                              TEntityCreatedTevent,
                                              TEntityRemovedTevent,
                                              TEntityTeventIdGetterSetter>
    : Tentity<TParent, TParentTevent, TParentTeventImplementation, TEntity, TEntityTeventImplementation, TEntityTevent, TEntityCreatedTevent, TEntityTeventIdGetterSetter>
    where TParent : ITeventiveInternals<TParentTevent, TParentTeventImplementation>
    where TParentTevent : class, ITaggregateTevent
    where TEntityTevent : class, TParentTevent
    where TParentTeventImplementation : TaggregateTevent, TParentTevent
    where TEntityTeventImplementation : TParentTeventImplementation, TEntityTevent
    where TEntityCreatedTevent : TEntityTevent
    where TEntityRemovedTevent : TEntityTevent
    where TEntity : TeventiveRemovableEntity<TParent, TParentTevent, TParentTeventImplementation, TEntity, TEntityTevent, TEntityTeventImplementation, TEntityCreatedTevent, TEntityRemovedTevent, TEntityTeventIdGetterSetter>
    where TEntityTeventIdGetterSetter : IGetSetTaggregateEntityTeventEntityId<TEntityTeventImplementation, TEntityTevent>
{
    static TeventiveRemovableEntity() => TaggregateTypeValidator<TEntity, TEntityTeventImplementation, TEntityTevent>.AssertValidStaticStructure();

    protected TeventiveRemovableEntity(TParent taggregate) : base(taggregate) {}

    ///<summary>Declares the tevent appliers of <typeparamref name="TEntity"/>, as <see cref="Tentity{TParent,TParentTevent,TParentTeventImplementation,TTentity,TTentityTeventImplementation,TTentityTevent,TTentityCreatedTevent,TTentityTeventIdGetterSetter}.DeclareAppliers"/> does,<br/>
    /// with the routes in the same order, and letting its <typeparamref name="TEntityRemovedTevent"/> reach no applier: its collection removes it once the tevent has reached any it has.</summary>
    protected new static TeventRouting<TEntity, TEntityTevent> DeclareAppliers(Action<TeventRouting<TEntity, TEntityTevent>.Declaration> declare) =>
       DeclareTentityAppliers(it =>
       {
          it.IgnoreUnhandled<TEntityRemovedTevent>();
          declare(it);
       });

#pragma warning disable CA1000 //rationale:violation-approved:Magnus-2026-12-09: Called through the concrete entity class, such as Address.CreateSelfManagingCollection(this), so no caller writes a type argument.
    public new static ICollectionManager CreateSelfManagingCollection(TParent parent)
        => new CollectionManager(parent);
#pragma warning restore CA1000

    new class CollectionManager : Tentity<TParent, TParentTevent, TParentTeventImplementation, TEntity, TEntityTeventImplementation, TEntityTevent, TEntityCreatedTevent, TEntityTeventIdGetterSetter>.CollectionManager
    {
        public CollectionManager(TParent parent): base(parent) {}

        protected override bool IsRemovalTevent(TEntityTevent tevent) => tevent is TEntityRemovedTevent;
    }
}
