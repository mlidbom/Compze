using Compze.Abstractions;
using Compze.Threading.ResourceAccess;

namespace Compze.Teventive.TeventStore.QueryModels.Generators._private;

///<summary>The query models that one <see cref="QueryModelGeneratingQueryModelReader"/> has generated, each by its id and the type it was requested as.</summary>
sealed class GeneratedQueryModels
{
   readonly IThreadShared<Dictionary<(EntityId Id, Type RequestedType), object>> _queryModels = IThreadShared.New(new Dictionary<(EntityId Id, Type RequestedType), object>());

   ///<summary>Adds <paramref name="queryModel"/>, requested as <typeparamref name="TQueryModel"/>. Throws if there already is one.</summary>
   internal void Add<TQueryModel>(EntityId id, TQueryModel queryModel) where TQueryModel : class =>
      _queryModels.Locked(it => it.Add((id, typeof(TQueryModel)), queryModel));

   ///<summary>The query model generated when <paramref name="id"/> was requested as <typeparamref name="TQueryModel"/>, or null if it hasn't been.</summary>
   internal TQueryModel? Find<TQueryModel>(EntityId id) where TQueryModel : class =>
      _queryModels.Locked(it => (TQueryModel?)it.GetValueOrDefault((id, typeof(TQueryModel))));
}
