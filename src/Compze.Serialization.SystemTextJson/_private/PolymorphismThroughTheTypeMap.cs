using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;
using Compze.TypeIdentifiers;

namespace Compze.Serialization.SystemTextJson._private;

///<summary>Writes a value of a type other than the one a member, an item or a root declares with a <c>$type</c> holding the <see cref="TypeId"/><br/>
/// the <see cref="ITypeMap"/> gives its type, never its .NET name, and reads it back as that type: so that a consumer can rename its types<br/>
/// freely, as Compze's Newtonsoft serializer lets it. Through System.Text.Json's own polymorphism, for a declared class that has instances of<br/>
/// its own, and for a declared interface or abstract class whose every value's type <see cref="TypesTheTypeMapLists"/> lists.<br/>
/// <see cref="PolymorphismOfInterfacesAndAbstractClasses"/> has the other interfaces and abstract classes.</summary>
///<remarks>System.Text.Json's polymorphism needs every derived type of a declared type listed when it makes the declared type's contract,<br/>
/// so each declared type gets every mapped type assignable to it. A derived type the type map composes an id for on demand, such as a<br/>
/// constructed generic type, isn't listed, and writing one behind a declaration of a class fails, as does a member declared<br/>
/// <see cref="object"/>, which System.Text.Json has no polymorphism for at all.</remarks>
sealed class PolymorphismThroughTheTypeMap
{
   const string TypeIdPropertyName = "$type";

   readonly TypesTheTypeMapLists _types;

   internal PolymorphismThroughTheTypeMap(TypesTheTypeMapLists types) => _types = types;

   internal void Modify(JsonTypeInfo typeInfo)
   {
      if(!CanBeDeclaredForValuesOfOtherTypes(typeInfo)) return;
      if(IsNeverAValueOfItsOwn(typeInfo.Type) && !_types.ListsTheTypesOfEveryValueDeclaredAs(typeInfo.Type)) return;

      var derivedTypes = _types.AssignableTo(typeInfo.Type);
      if(derivedTypes.Length == 0) return;

      typeInfo.PolymorphismOptions = new JsonPolymorphismOptions
                                     {
                                        TypeDiscriminatorPropertyName = TypeIdPropertyName,
                                        UnknownDerivedTypeHandling = JsonUnknownDerivedTypeHandling.FailSerialization
                                     };
      foreach(var derivedType in derivedTypes)
         typeInfo.PolymorphismOptions.DerivedTypes.Add(new JsonDerivedType(derivedType, _types.TypeIdOf(derivedType)));
   }

   static bool CanBeDeclaredForValuesOfOtherTypes(JsonTypeInfo typeInfo) =>
      typeInfo is { Kind: JsonTypeInfoKind.Object, Type: { IsSealed: false, IsValueType: false } } && typeInfo.Type != typeof(object);

   static bool IsNeverAValueOfItsOwn(Type type) => type.IsInterface || type.IsAbstract;
}
