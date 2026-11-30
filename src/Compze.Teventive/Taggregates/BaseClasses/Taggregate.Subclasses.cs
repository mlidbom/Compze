using Compze.Abstractions;
using Compze.Teventive.Taggregates.Tevents;
using JetBrains.Annotations;

namespace Compze.Teventive.Taggregates.BaseClasses;

public abstract partial class Taggregate<TTaggregate, TTaggregateTevent, TTaggregateTeventImplementation, TWrapperTeventInterface, TWrapperTeventImplementation>
    where TWrapperTeventImplementation : TWrapperTeventInterface
    where TWrapperTeventInterface : ITaggregateTevent<TTaggregateTevent>
    where TTaggregate : Taggregate<TTaggregate, TTaggregateTevent, TTaggregateTeventImplementation, TWrapperTeventInterface, TWrapperTeventImplementation>
    where TTaggregateTevent : class, ITaggregateTevent
    where TTaggregateTeventImplementation : TaggregateTevent, TTaggregateTevent
{
    public abstract class Component<TComponent, TComponentTevent, TComponentTeventImplementation>(TTaggregate parent) : TeventiveComponent<TTaggregate, TTaggregateTevent, TTaggregateTeventImplementation, TComponent, TComponentTevent, TComponentTeventImplementation>(parent)
       where TComponentTevent : class, TTaggregateTevent
       where TComponentTeventImplementation : TTaggregateTeventImplementation, TComponentTevent
       where TComponent : Component<TComponent, TComponentTevent, TComponentTeventImplementation>;

    [UsedImplicitly(ImplicitUseKindFlags.InstantiatedWithFixedConstructorSignature)]
    public abstract class Entity<TEntity, TEntityTevent, TEntityTeventImplementation, TEntityCreatedTevent, TEntityTeventIdGetterSetter>(TTaggregate taggregate) : Tentity<TTaggregate, TTaggregateTevent, TTaggregateTeventImplementation, TEntity, TEntityTeventImplementation, TEntityTevent, TEntityCreatedTevent, TEntityTeventIdGetterSetter>(taggregate)
       where TEntityTevent : class, TTaggregateTevent
       where TEntityTeventImplementation : TTaggregateTeventImplementation, TEntityTevent
       where TEntityCreatedTevent : TEntityTevent
       where TEntity : Entity<TEntity, TEntityTevent, TEntityTeventImplementation, TEntityCreatedTevent, TEntityTeventIdGetterSetter>
       where TEntityTeventIdGetterSetter : IGetSetTaggregateEntityTeventEntityId<TEntityTeventImplementation, TEntityTevent>;

    public abstract class RemovableEntity<TEntity, TEntityTevent, TEntityTeventImplementation, TEntityCreatedTevent, TEntityRemovedTevent, TEntityTeventIdGetterSetter>(TTaggregate taggregate) : TeventiveRemovableEntity<TTaggregate, TTaggregateTevent, TTaggregateTeventImplementation, TEntity, TEntityTevent, TEntityTeventImplementation, TEntityCreatedTevent, TEntityRemovedTevent, TEntityTeventIdGetterSetter>(taggregate)
       where TEntityTevent : class, TTaggregateTevent
       where TEntityTeventImplementation : TTaggregateTeventImplementation, TEntityTevent
       where TEntityCreatedTevent : TEntityTevent
       where TEntityRemovedTevent : TEntityTevent
       where TEntity : RemovableEntity<TEntity, TEntityTevent, TEntityTeventImplementation, TEntityCreatedTevent, TEntityRemovedTevent, TEntityTeventIdGetterSetter>
       where TEntityTeventIdGetterSetter : IGetSetTaggregateEntityTeventEntityId<TEntityTeventImplementation, TEntityTevent>;
}
