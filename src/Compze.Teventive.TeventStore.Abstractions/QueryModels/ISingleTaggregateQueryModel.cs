using Compze.Abstractions;

namespace Compze.Teventive.TeventStore.Abstractions.QueryModels;

public interface ISingleTaggregateQueryModel : IEntity<Guid>
{
   void SetId(EntityId id);
}
