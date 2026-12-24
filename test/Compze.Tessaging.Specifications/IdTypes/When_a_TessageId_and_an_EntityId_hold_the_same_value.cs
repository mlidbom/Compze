using Compze.Abstractions;
using Compze.Must;
using Compze.xUnitBDD;

namespace Compze.Tessaging.Specifications.IdTypes;

public class When_a_TessageId_and_an_EntityId_hold_the_same_value
{
   static readonly Guid SameValue = Guid.Parse("10000000-0000-0000-0000-000000000000");

   readonly TessageId _tessageId = new(SameValue);
   readonly EntityId _entityId = new(SameValue);

   [XF] public void the_TessageId_does_not_equal_the_EntityId() => _tessageId.Equals(_entityId).Must().BeFalse();
   [XF] public void the_EntityId_does_not_equal_the_TessageId() => _entityId.Equals(_tessageId).Must().BeFalse();
}
