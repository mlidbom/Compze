using System.Runtime.CompilerServices;
using System.Text.Json;
using System.Text.Json.Serialization.Metadata;
using Compze.TypeIdentifiers;

namespace Compze.Abstractions.Serialization._internal;

///<summary>The identity in a declared union's envelope belongs to its concrete value. The union's declaration supplies the
/// constructor that accepts that value, so the union itself needs no stored identity.</summary>
internal sealed class UnionJsonContract(Type unionType)
{
   internal const string TypeProperty = "$type";
   internal const string ValueProperty = "$value";

   readonly Type _unionType = unionType;
   readonly JsonTypeInfo _declaration = new DefaultJsonTypeInfoResolver().GetTypeInfo(unionType, JsonSerializerOptions.Default);

   internal static bool IsUnion(Type type) => type.IsDefined(typeof(UnionAttribute), inherit: false);

   internal static string WhyItNeedsItsDeclaration(Type unionType) =>
      $"Declare the member or collection item as {unionType}. A union behind object or an interface cannot be restored from its active case's $type.";

   internal (TypeId Id, object Value) ActiveCase(object union, ITypeMap typeMap)
   {
      var (_, value) = _declaration.UnionDeconstructor!(union);
      if(value == null) throw new FormatException($"The union {_unionType} has no active case.");

      var concreteType = value.GetType();
      CaseAccepting(concreteType);
      if(!typeMap.TryGetId(concreteType, out var id))
         throw new FormatException($"Map the active case type {concreteType} to write it as a case of {_unionType}.");
      return (id, value);
   }

   internal object Read(JsonElement envelope, ITypeMap typeMap, Func<JsonElement, Type, object?> readValue)
   {
      if(envelope.ValueKind != JsonValueKind.Object || envelope.GetPropertyCount() != 2
      || !envelope.TryGetProperty(TypeProperty, out var discriminator) || discriminator.ValueKind != JsonValueKind.String
      || !envelope.TryGetProperty(ValueProperty, out var payload))
         throw new FormatException($"Expected an envelope for {_unionType} containing a string $type and a $value.");

      var identity = discriminator.GetString()!;
      if(!typeMap.TryGetId(identity, out var id))
         throw new FormatException($"Unknown $type '{identity}' for a case of {_unionType}.");
      if(id.Type.IsAbstract || id.Type.ContainsGenericParameters)
         throw new FormatException($"The $type '{identity}' must identify a concrete case value of {_unionType}, but identifies {id.Type}.");
      var caseType = CaseAccepting(id.Type);
      var value = readValue(payload, id.Type);
      if(value?.GetType() != id.Type) throw new FormatException($"The $value did not read back as the case identified by $type '{identity}' ({id.Type}).");
      return _declaration.UnionConstructor!(caseType, value);
   }

   Type CaseAccepting(Type concreteType)
   {
      Type? found = null;
      foreach(var candidate in _declaration.UnionCases)
      {
         if(!candidate.CaseType.IsAssignableFrom(concreteType)) continue;
         if(found != null) throw new FormatException($"Two cases of {_unionType}, {found} and {candidate.CaseType}, both accept {concreteType}.");
         found = candidate.CaseType;
      }

      return found ?? throw new FormatException($"No case of {_unionType} accepts {concreteType}.");
   }
}
