using System.Reflection;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;
using Compze.Abstractions.Serialization._internal;
using Compze.TypeIdentifiers;

namespace Compze.Serialization.SystemTextJson._private;

sealed class DeclaredUnions(ITypeMap typeMap) : JsonConverterFactory
{
   readonly ITypeMap _typeMap = typeMap;

   public override bool CanConvert(Type typeToConvert) => UnionJsonContract.IsUnion(typeToConvert);

   public override JsonConverter CreateConverter(Type typeToConvert, JsonSerializerOptions options) =>
      (JsonConverter)ForType.MakeGenericMethod(typeToConvert).Invoke(this, null)!;

   static readonly MethodInfo ForType = typeof(DeclaredUnions).GetMethod(nameof(For), BindingFlags.Instance | BindingFlags.NonPublic)!;
   JsonConverter For<TUnion>() => new Converter<TUnion>(_typeMap);

   internal static void RequireUnionMembers(JsonTypeInfo typeInfo)
   {
      foreach(var property in typeInfo.Properties)
      {
         if(property.Get == null || !UnionJsonContract.IsUnion(property.PropertyType)) continue;
         // The constructor receives this member. System.Text.Json still requires a setter to mark it required.
         if(property.Set == null && typeInfo.CreateObject == null && property.AssociatedParameter != null)
            property.Set = (_, _) => {};
         if(property.Set != null) property.IsRequired = true;
         // Even a member that normally omits its default must send the default union to the converter so the write fails.
         if(property.AttributeProvider is MemberInfo member && member.GetCustomAttribute<JsonIgnoreAttribute>()?.Condition == JsonIgnoreCondition.WhenWritingDefault)
            property.ShouldSerialize = (_, _) => true;
      }
   }

   sealed class Converter<TUnion>(ITypeMap typeMap) : JsonConverter<TUnion>
   {
      readonly UnionJsonContract _union = new(typeof(TUnion));
      readonly ITypeMap _typeMap = typeMap;

      public override void Write(Utf8JsonWriter writer, TUnion value, JsonSerializerOptions options)
      {
         try
         {
            var (id, active) = _union.ActiveCase(value!, _typeMap);
            writer.WriteStartObject();
            writer.WriteString(UnionJsonContract.TypeProperty, id.CanonicalString);
            writer.WritePropertyName(UnionJsonContract.ValueProperty);
            JsonSerializer.Serialize(writer, active, id.Type, options);
            writer.WriteEndObject();
         }
         catch(InvalidUnion nested) { throw nested.Within(".$value"); }
         catch(FormatException invalid) { throw new InvalidUnion(invalid.Message, invalid); }
      }

      public override TUnion Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
      {
         var envelope = JsonElement.ParseValue(ref reader);
         try { return (TUnion)_union.Read(envelope, _typeMap, (payload, type) => payload.Deserialize(type, options)); }
         catch(InvalidUnion nested) { throw nested.Within(".$value"); }
         catch(JsonException invalid) { throw new InvalidUnion(invalid.Message, invalid, ".$value" + invalid.Path?.TrimStart('$')); }
         catch(FormatException invalid) { throw new InvalidUnion(invalid.Message, invalid); }
      }
   }
}
