using System.Reflection;
using Compze.Internals.SystemCE.ReflectionCE;
using Compze.Must._private.Serialization.Converters;
using Compze.Must._private.Serialization.Rules;
using Newtonsoft.Json;
using Newtonsoft.Json.Serialization;

namespace Compze.Must._private.Serialization;

/// <summary>
/// Tells Newtonsoft, once per type, how Must serializes the type's values: which members it reads, given the
/// <see cref="MemberVisibility"/> and the <see cref="SerializationRules"/>, and which types it writes its own way.
/// </summary>
/// <remarks>
/// Must reads every field of a value: those its type declares and those each of its base classes declares, private ones included,
/// each under the name <see cref="MemberNamesInTheJson"/> gives it. So two values that differ only in a base class's private field differ
/// to <see cref="DeepEqualAssertions.DeepEqual{TValue}"/>. Of its properties, it reads the most derived one of each name, in place of the
/// field that holds an auto-property's value.
/// </remarks>
/// <remarks>
/// Members no serializer can read are never read: indexers, which need an index; properties without a getter; and
/// members whose type is a pointer, a function pointer, a by-ref or a ref-like type such as <see cref="Span{T}"/>,
/// which are not objects. Reading one either threw, replacing the assertion's message, or killed the test process.
/// </remarks>
class MustContractResolver(MemberVisibility visibility, SerializationRules rules) : DefaultContractResolver
{
   const BindingFlags EveryInstanceMember = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;

   readonly MemberVisibility _visibility = visibility;
   readonly SerializationRules _rules = rules;

   protected override JsonContract CreateContract(Type objectType)
   {
      var contract = base.CreateContract(objectType);
      contract.Converter = _rules.TypeRuleFor(objectType) ?? DescribedTypes.ConverterFor(objectType) ?? contract.Converter;
      return contract;
   }

   protected override JsonProperty CreateProperty(MemberInfo member, MemberSerialization memberSerialization)
   {
      var property = base.CreateProperty(member, memberSerialization);
      property.Readable = true;
      property.Writable = true;
      return property;
   }

   protected override IList<JsonProperty> CreateProperties(Type type, MemberSerialization memberSerialization)
   {
      var readableProperties = type.GetProperties(EveryInstanceMember).Where(CanBeRead).ToList();
      var fields = FieldsOfEachClassFromTheMostDerivedUp(type).Where(it => !IsTheBackingFieldOfOneOf(readableProperties, it)).ToList();
      var namesInTheJson = new MemberNamesInTheJson(readableProperties, fields);

      var properties = readableProperties.Where(_visibility.Includes)
                                         .GroupBy(it => it.Name)
                                         .Select(it => it.First()); // Take the most derived property when there are multiple with same name

      return
      [
         ..properties.Cast<MemberInfo>()
                     .Concat(fields.Where(_visibility.Includes))
                     .Where(it => !_rules.Excludes(type, it))
                     .Select(it => CreateProperty(it, memberSerialization, namesInTheJson.Of(it)))
                     //bug: The order is the current culture's, so the members of a value can come in another order on a machine with
                     //   another culture, and a specification's expected message fail there. An ordinal order would be the same everywhere,
                     //   but puts a field such as _value after the properties, and so changes the expected messages that show both.
                     .OrderBy(it => it.PropertyName) // Ensure deterministic order
      ];
   }

   JsonProperty CreateProperty(MemberInfo member, MemberSerialization memberSerialization, string nameInTheJson)
   {
      var property = CreateProperty(member, memberSerialization);
      property.PropertyName = nameInTheJson;
      return property;
   }

   /// <summary>
   /// The instance fields of <paramref name="type"/> and of each of its base classes, private ones included, the most derived class's first.
   /// </summary>
   /// <remarks>
   /// <see cref="Type.GetFields(BindingFlags)"/> leaves out the private fields of base classes, so each class is asked for the fields it declares.
   /// </remarks>
   static IEnumerable<FieldInfo> FieldsOfEachClassFromTheMostDerivedUp(Type type) =>
      type.ClassInheritanceChain()
          .SelectMany(it => it.GetFields(EveryInstanceMember | BindingFlags.DeclaredOnly))
          .Where(it => IsAValue(it.FieldType));

   /// <summary>
   /// Whether <paramref name="field"/> holds the value of an auto-property among <paramref name="properties"/>, which stands for it.
   /// The backing field of an auto-property <paramref name="properties"/> doesn't hold, such as a base class's private one, is
   /// serialized as any other field.
   /// </summary>
   static bool IsTheBackingFieldOfOneOf(IReadOnlyList<PropertyInfo> properties, FieldInfo field) =>
      properties.Any(property => property.DeclaringType == field.DeclaringType && property.Name == field.NameOfTheAutoPropertyItBacks);

   static bool CanBeRead(PropertyInfo property) =>
      property.GetMethod != null && property.GetIndexParameters().Length == 0 && IsAValue(property.PropertyType);

   static bool IsAValue(Type memberType) =>
      memberType is { IsPointer: false, IsFunctionPointer: false, IsByRef: false, IsByRefLike: false };
}
