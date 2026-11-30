using System.Linq.Expressions;
using System.Reflection;
using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;

namespace Compze.Serialization.SystemTextJson._private;

///<summary>Reads a consumer's domain types as they are, with no attributes on them, as Compze's Newtonsoft serializer does: through a<br/>
/// non-public default constructor, and into properties with private setters, get-only auto-properties and read-only public fields.</summary>
///<remarks>System.Text.Json otherwise reads only what is public: a public default constructor, or a public constructor with parameters,<br/>
/// and public setters. A computed property, with no setter and no field the compiler keeps its value in, is written and never read, as<br/>
/// System.Text.Json does by itself.</remarks>
static class DomainTypesAsTheyAre
{
   internal static void Modify(JsonTypeInfo typeInfo)
   {
      if(typeInfo.Kind != JsonTypeInfoKind.Object) return;

      CreateThroughANonPublicDefaultConstructor(typeInfo);
      foreach(var property in typeInfo.Properties) MakeWritableIfItHoldsState(property);
   }

   ///<summary>Creates instances of a type that has no public default constructor through its non-public one, as Newtonsoft's<br/>
   /// <c>ConstructorHandling.AllowNonPublicDefaultConstructor</c> does: before a public constructor with parameters, unless the type<br/>
   /// names its constructor with System.Text.Json's <see cref="JsonConstructorAttribute"/>.</summary>
   static void CreateThroughANonPublicDefaultConstructor(JsonTypeInfo typeInfo)
   {
      var type = typeInfo.Type;
      if(typeInfo.CreateObject != null || type.IsAbstract || type.IsInterface || type.IsValueType || NamesItsConstructor(type)) return;

      if(type.GetConstructor(BindingFlags.Instance | BindingFlags.NonPublic, Type.EmptyTypes) is {} constructor)
         typeInfo.CreateObject = Expression.Lambda<Func<object>>(Expression.New(constructor)).Compile();

      static bool NamesItsConstructor(Type type) =>
         type.GetConstructors(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic).Any(it => it.IsDefined(typeof(JsonConstructorAttribute)));
   }

   static void MakeWritableIfItHoldsState(JsonPropertyInfo property)
   {
      if(property.Set != null) return;

      switch(property.AttributeProvider)
      {
         case PropertyInfo { SetMethod: {} setter, DeclaringType.IsValueType: false }:
            property.Set = CompiledCallOf(setter);
            break;
         case PropertyInfo { SetMethod: {} setterOfAStruct }:
            property.Set = (target, value) => setterOfAStruct.Invoke(target, BindingFlags.DoNotWrapExceptions, binder: null, [value], culture: null);
            break;
         case PropertyInfo propertyInfo when BackingFieldOf(propertyInfo) is {} backingField:
            property.Set = backingField.SetValue;
            break;
         case FieldInfo { IsInitOnly: true } field:
            property.Set = field.SetValue;
            break;
      }
   }

   ///<summary>A delegate that calls the setter <paramref name="setter"/> of a class's property, private or not, as a direct call would.</summary>
   ///<remarks>A struct's setters are called through reflection instead: System.Text.Json passes a struct boxed, and a delegate compiled<br/>
   /// like this one would set a copy of it.</remarks>
   static Action<object, object?> CompiledCallOf(MethodInfo setter)
   {
      var target = Expression.Parameter(typeof(object), "target");
      var value = Expression.Parameter(typeof(object), "value");
      var call = Expression.Call(Expression.Convert(target, setter.DeclaringType!), setter, Expression.Convert(value, setter.GetParameters()[0].ParameterType));
      return Expression.Lambda<Action<object, object?>>(call, target, value).Compile();
   }

   ///<summary>The field the compiler keeps the value of the auto-property <paramref name="property"/> in, named &lt;Name&gt;k__BackingField.</summary>
   static FieldInfo? BackingFieldOf(PropertyInfo property) =>
      property.DeclaringType?.GetField($"<{property.Name}>k__BackingField", BindingFlags.Instance | BindingFlags.NonPublic);
}
