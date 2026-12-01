using Compze.Abstractions;
using Compze.Tessaging;
using Compze.Tessaging.Endpoints;

namespace Compze.Serialization.Newtonsoft._private;

///<summary>One of Compze's three id types, <see cref="EntityId"/>, <see cref="TessageId"/> and <see cref="EndpointId"/>, which Compze's<br/>
/// serializers write as the text of the <see cref="Guid"/> an id holds, as a value and as a dictionary key, and read back from that text.</summary>
sealed class CompzesIdType
{
   static readonly Dictionary<Type, CompzesIdType> EachOfThem = new()
                                                                {
                                                                   [typeof(EntityId)] = new(it => ((EntityId)it).Value, it => new EntityId(it)),
                                                                   [typeof(TessageId)] = new(it => ((TessageId)it).Value, it => new TessageId(it)),
                                                                   [typeof(EndpointId)] = new(it => ((EndpointId)it).Value, it => new EndpointId(it))
                                                                };

   ///<summary>The id type <paramref name="type"/> is, or null if it is none of Compze's id types.</summary>
   internal static CompzesIdType? Of(Type type) => EachOfThem.GetValueOrDefault(type);

   readonly Func<object, Guid> _guidOf;
   readonly Func<Guid, object> _idOf;

   CompzesIdType(Func<object, Guid> guidOf, Func<Guid, object> idOf)
   {
      _guidOf = guidOf;
      _idOf = idOf;
   }

   internal string TextOf(object id) => _guidOf(id).ToString();

   internal object IdOf(string text) => _idOf(Guid.Parse(text));
}
