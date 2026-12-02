using System.Reflection;
using System.Runtime.Serialization;
using System.Text.Json.Serialization.Metadata;

namespace Compze.Serialization.SystemTextJson._private;

///<summary>Calls a type's methods that the BCL's serialization callback attributes mark, as Compze's Newtonsoft serializer does:<br/>
/// <see cref="OnSerializingAttribute"/>, <see cref="OnSerializedAttribute"/>, <see cref="OnDeserializingAttribute"/> and<br/>
/// <see cref="OnDeserializedAttribute"/>, such as a method that rebuilds what a type derives from its state once it is read. A base class's<br/>
/// callbacks run before its derived class's.</summary>
///<remarks>System.Text.Json calls only the methods of its own interfaces, such as <c>IJsonOnDeserialized</c>, which a domain type would have to<br/>
/// implement for it alone.</remarks>
static class HonourSerializationCallbacks
{
   internal static void Modify(JsonTypeInfo typeInfo)
   {
      if(typeInfo.Kind != JsonTypeInfoKind.Object) return;

      typeInfo.OnSerializing = Combined(typeInfo.OnSerializing, CallbacksOf<OnSerializingAttribute>(typeInfo.Type));
      typeInfo.OnSerialized = Combined(typeInfo.OnSerialized, CallbacksOf<OnSerializedAttribute>(typeInfo.Type));
      typeInfo.OnDeserializing = Combined(typeInfo.OnDeserializing, CallbacksOf<OnDeserializingAttribute>(typeInfo.Type));
      typeInfo.OnDeserialized = Combined(typeInfo.OnDeserialized, CallbacksOf<OnDeserializedAttribute>(typeInfo.Type));
   }

   ///<summary>The methods of <paramref name="type"/> and its base classes that <typeparamref name="TCallbackAttribute"/> marks, base classes' first.</summary>
   static MethodInfo[] CallbacksOf<TCallbackAttribute>(Type type) where TCallbackAttribute : Attribute =>
      [..TheClassChainFromTheBaseOf(type).SelectMany(it => it.GetMethods(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly))
                                         .Where(it => it.IsDefined(typeof(TCallbackAttribute)))];

   static IEnumerable<Type> TheClassChainFromTheBaseOf(Type type)
   {
      var chain = new List<Type>();
      for(var current = type; current != null && current != typeof(object); current = current.BaseType) chain.Add(current);
      chain.Reverse();
      return chain;
   }

   static Action<object>? Combined(Action<object>? existing, MethodInfo[] callbacks)
   {
      if(callbacks.Length == 0) return existing;
      return instance =>
      {
         existing?.Invoke(instance);
         foreach(var callback in callbacks) callback.Invoke(instance, BindingFlags.DoNotWrapExceptions, binder: null, [new StreamingContext()], culture: null);
      };
   }
}
