using System.Reflection;
using Newtonsoft.Json;
using Newtonsoft.Json.Serialization;

namespace Compze.Serialization.Newtonsoft._private;

///<summary>Never reads a computed property: one with no setter and no field the compiler keeps its value in, such as<br/>
/// <c>public IEnumerable&lt;Folder&gt; WorkingTrees =&gt; Each.Select(it =&gt; it.WorkingTree)</c>. It is still written, as Newtonsoft writes<br/>
/// every public property, so that a constructor parameter of its name, if any, is given its value.</summary>
///<remarks>Newtonsoft otherwise fills the collection a read-only property returns, as it would a get-only list the object owns, also<br/>
/// after constructing the object through a constructor with parameters. A computed property returns a new collection, or one that<br/>
/// can't be filled, such as a LINQ query or a collection expression, so reading the object threw: found in the tooling's state store<br/>
/// on real data (state-on-compzes-serializer, 2026-11-29).</remarks>
///<remarks>Newtonsoft has no setting that leaves a property out of reading alone, so the property is made writable through a setter that<br/>
/// does nothing, and read into a new value rather than the one it holds. Runs after <see cref="IncludeMembersWithPrivateSetters"/> and<br/>
/// <see cref="IncludeGetOnlyAutoProperties"/>, which make writable what can be written.</remarks>
class LeaveComputedPropertiesUnread : IJsonContractModifier
{
   public void ModifyProperty(JsonProperty property, MemberInfo memberInfo, MemberSerialization memberSerialization)
   {
      if(property.Writable || memberInfo is not PropertyInfo propertyInfo || IncludeGetOnlyAutoProperties.BackingFieldOf(propertyInfo) != null || property.ValueProvider is not {} valueProvider) return;
      property.ValueProvider = new ReadOnlyValueProvider(valueProvider);
      property.Writable = true;
      property.ObjectCreationHandling = ObjectCreationHandling.Replace;
   }

   ///<summary>Gets the property's value as <paramref name="valueProvider"/> does, and discards every value set.</summary>
   sealed class ReadOnlyValueProvider(IValueProvider valueProvider) : IValueProvider
   {
      readonly IValueProvider _valueProvider = valueProvider;

      public object? GetValue(object target) => _valueProvider.GetValue(target);

      public void SetValue(object target, object? value) {}
   }
}
