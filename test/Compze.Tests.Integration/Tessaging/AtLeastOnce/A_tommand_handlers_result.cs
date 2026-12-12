using Compze.Abstractions;
using Compze.Must;
using Compze.Tessaging.TessageBus.AtLeastOnce;
using Compze.Tessaging.TessageTypes;
using Compze.Tests.Common.Tessaging.Given_a_backend_endpoint_with_a_tommand_tevent_and_tuery_handler;
using Compze.xUnitBDD;
using static Compze.Must.MustActions;

#pragma warning disable IDE1006 //Reviewed OK: Test Naming Styles

namespace Compze.Tests.Integration.Tessaging.AtLeastOnce;

///<summary>What a nontransactional at-least-once tommand handler returns for the transaction that completes its tommand to publish<br/>
/// and send: <see cref="TommandHandlerResult"/>.</summary>
public class A_tommand_handlers_result
{
   [XF] public void refuses_a_taggregates_exactly_once_tevent_even_when_held_as_an_IExactlyOnceTevent()
   {
      IExactlyOnceTevent tevent = new MyTaggregateTevent.Created(EntityId.New());
      Invoking(() => new TommandHandlerResult(tevent))
         .Must().Throw<ArgumentException>()
         .Which.Message.Must().Contain("is a taggregate tevent, which only its taggregate publishes");
   }
}
