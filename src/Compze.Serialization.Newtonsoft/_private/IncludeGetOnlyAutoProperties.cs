using System.Reflection;
using Newtonsoft.Json;
using Newtonsoft.Json.Serialization;

namespace Compze.Serialization.Newtonsoft._private;

///<summary>Makes a get-only auto-property, such as <c>public string Email { get; }</c>, writable through the field the compiler keeps<br/>
/// its value in, so that deserializing restores it.</summary>
///<remarks>Newtonsoft otherwise restores such a property only through a parameter of its name in the constructor it calls. A constructor<br/>
/// whose parameter has another name, or a parameterless constructor, leaves the property as the constructor set it, and the value is<br/>
/// lost without a word: in the tevent store, only once its cache of histories no longer holds the tevent, as after a restart.</remarks>
///<remarks>The compiler names an auto-property's field &lt;Name&gt;k__BackingField, which Entity Framework Core's backing field<br/>
/// conventions rely on too. A property computed from others has no such field, and stays read only: its value needs no restoring.</remarks>
class IncludeGetOnlyAutoProperties : IJsonContractModifier
{
   public void ModifyProperty(JsonProperty property, MemberInfo memberInfo, MemberSerialization memberSerialization)
   {
      if(property.Writable || memberInfo is not PropertyInfo propertyInfo || BackingFieldOf(propertyInfo) is not {} backingField) return;

      property.ValueProvider = new ReflectionValueProvider(backingField);
      property.Writable = true;
   }

   internal static FieldInfo? BackingFieldOf(PropertyInfo property) =>
      property.DeclaringType?.GetField($"<{property.Name}>k__BackingField", BindingFlags.Instance | BindingFlags.NonPublic);
}
