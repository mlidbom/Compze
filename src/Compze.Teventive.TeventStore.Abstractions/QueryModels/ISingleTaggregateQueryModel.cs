using Compze.Abstractions;

namespace Compze.Teventive.TeventStore.Abstractions.QueryModels;

public interface ISingleTaggregateQueryModel : IEntity
{
   void SetId(EntityId id);
}
