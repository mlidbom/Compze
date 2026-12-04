using System.Reflection;
using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;

namespace Compze.Serialization.SystemTextJson._private;

///<summary>Constructs a type through its constructor with parameters even when a parameter matches none of its properties, as Newtonsoft<br/>
/// does: such a parameter is given its default. A tevent such as <c>Registered(EntityId userId, string email) : UserTevent(userId)</c><br/>
/// passes <c>userId</c> on to its base class, whose property has another name, and which the tevent store leaves out besides.</summary>
///<remarks>System.Text.Json otherwise refuses the type: each parameter of the constructor it reads through must match a property of its<br/>
/// name and type. So each parameter that matches none gets a property of its name that is never written, and that the parameter is bound<br/>
/// to; JSON that never holds it gives the parameter its default.</remarks>
///<remarks>Runs after every rule that leaves properties out, so that a parameter matching a property left out gets its default too.</remarks>
static class DefaultsForConstructorParametersNoPropertyHolds
{
   internal static void Modify(JsonTypeInfo typeInfo)
   {
      if(typeInfo.Kind != JsonTypeInfoKind.Object || typeInfo.CreateObject != null || TheConstructorReadThrough(typeInfo.Type) is not {} constructor) return;

      foreach(var parameter in constructor.GetParameters().Where(it => !MatchesAProperty(typeInfo, it)))
      {
         var collision = typeInfo.Properties.FirstOrDefault(it => string.Equals(it.Name, parameter.Name, StringComparison.OrdinalIgnoreCase));
         if(collision?.AttributeProvider is MemberInfo member)
            throw new InvalidOperationException($"On {typeInfo.Type.FullName}, constructor parameter '{parameter.Name}' has no matching CLR member "
                                             + $"and collides with the JSON property '{collision.Name}' of CLR member '{member.Name}'.");

         var property = typeInfo.CreateJsonPropertyInfo(parameter.ParameterType, parameter.Name!);
         property.Get = null;
         property.Set = (_, _) => {};
         typeInfo.Properties.Add(property);
      }
   }

   ///<summary>The constructor System.Text.Json reads <paramref name="type"/> through when it has no default constructor: the one marked with its<br/>
   /// <see cref="JsonConstructorAttribute"/>, or else its one public constructor.</summary>
   static ConstructorInfo? TheConstructorReadThrough(Type type)
   {
      var constructors = type.GetConstructors(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
      return constructors.SingleOrDefault(it => it.IsDefined(typeof(JsonConstructorAttribute)))
          ?? (constructors.Where(it => it.IsPublic).ToArray() is [var onlyPublicConstructor] ? onlyPublicConstructor : null);
   }

   static bool MatchesAProperty(JsonTypeInfo typeInfo, ParameterInfo parameter) =>
      typeInfo.Properties.Any(it => string.Equals((it.AttributeProvider as MemberInfo)?.Name ?? it.Name, parameter.Name, StringComparison.OrdinalIgnoreCase));
}
