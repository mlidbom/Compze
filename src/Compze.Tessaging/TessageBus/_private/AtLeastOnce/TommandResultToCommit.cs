using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.Internals.SystemCE.ThreadingCE.TasksCE;
using Compze.Tessaging.TessageBus.AtLeastOnce;
using Compze.Tessaging.TessageBus._internal;
using Compze.Tessaging.TessageTypes;

namespace Compze.Tessaging.TessageBus._private.AtLeastOnce;

///<summary>The method's returned tessages, in order, for the completion transaction. A local participation handler
/// can modify a tessage before its transaction rolls back. Preserve each original payload for a subsequent try
/// of the same completion, using the endpoint's serializer.</summary>
sealed class TommandResultToCommit
{
   readonly ITessagingSerializer _serializer;
   readonly (Type Type, string Body)[] _originalPayloads;
   IReadOnlyList<IAtLeastOnceTessage>? _firstDelivery;

   internal TommandResultToCommit(TommandHandlerResult result, ITessagingSerializer serializer)
   {
      _serializer = serializer;
      _firstDelivery = result.Tessages;
      _originalPayloads = [..result.Tessages.Select(it => (it.GetType(), serializer.SerializeTessage(it)))];
   }

   internal async Task DeliverWithinAsync(IUnitOfWorkResolver scope)
   {
      var tessages = _firstDelivery ?? _originalPayloads.Select(it => (IAtLeastOnceTessage)_serializer.DeserializeTessage(it.Type, it.Body));
      _firstDelivery = null;
      foreach(var tessage in tessages)
      {
         if(tessage is IExactlyOnceTevent tevent) await scope.Resolve<IUnitOfWorkTeventPublisher>().PublishAsync(tevent).caf();
         else await scope.Resolve<IUnitOfWorkTommandSender>().SendAsync((IAtLeastOnceTommand)tessage).caf();
      }
   }
}
