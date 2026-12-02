using System.Reflection;
using Newtonsoft.Json;
using Newtonsoft.Json.Serialization;
using SystemTextJsonIgnore = System.Text.Json.Serialization.JsonIgnoreAttribute;
using SystemTextJsonIgnoreCondition = System.Text.Json.Serialization.JsonIgnoreCondition;

namespace Compze.Serialization.Newtonsoft._private;

///<summary>Leaves out a member that System.Text.Json's <see cref="SystemTextJsonIgnore"/> marks, as System.Text.Json would: always,<br/>
/// or only when it is null or its type's default, as the attribute's <see cref="SystemTextJsonIgnore.Condition"/> says.</summary>
///<remarks>Newtonsoft reads only its own attributes and the BCL's <c>[IgnoreDataMember]</c>, so without this a computed property marked<br/>
/// <c>[JsonIgnore]</c> is written. Both attributes are the BCL's, so a consumer marks what isn't state with no reference to Newtonsoft.</remarks>
class HonourSystemTextJsonIgnore : IJsonContractModifier
{
   public void ModifyProperty(JsonProperty property, MemberInfo memberInfo, MemberSerialization memberSerialization)
   {
      switch(memberInfo.GetCustomAttribute<SystemTextJsonIgnore>()?.Condition)
      {
         case SystemTextJsonIgnoreCondition.Always:
            property.Ignored = true;
            break;
         case SystemTextJsonIgnoreCondition.WhenWritingNull:
            property.NullValueHandling = NullValueHandling.Ignore;
            break;
         case SystemTextJsonIgnoreCondition.WhenWritingDefault:
            property.DefaultValueHandling = DefaultValueHandling.Ignore;
            break;
      }
   }
}
