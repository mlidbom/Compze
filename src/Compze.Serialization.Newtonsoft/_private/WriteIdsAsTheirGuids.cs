using Compze.Abstractions;
using Compze.Contracts;
using Compze.Tessaging;
using Compze.Tessaging.Endpoints;
using Newtonsoft.Json;
using Newtonsoft.Json.Serialization;
using static Compze.Contracts.Contract;

namespace Compze.Serialization.Newtonsoft._private;

///<summary>Writes each of Compze's ids, an <see cref="EntityId"/>, a <see cref="TessageId"/> or an <see cref="EndpointId"/>, as the text of the<br/>
/// <see cref="Guid"/> it holds, and reads it back from that text alone.</summary>
///<remarks>System.Text.Json writes and reads them so, through the converter each id type carries, so what either of Compze's serializers<br/>
/// stores, the other reads. Without this, Newtonsoft writes an id as an object holding its <c>Value</c>.</remarks>
class WriteIdsAsTheirGuids : IJsonContractModifier
{
   public void ModifyContract(JsonContract contract)
   {
      if(CompzesIdType.Of(contract.UnderlyingType) is {} idType) contract.Converter = new IdAsItsGuid(idType);
   }

   sealed class IdAsItsGuid : JsonConverter
   {
      readonly CompzesIdType _idType;

      internal IdAsItsGuid(CompzesIdType idType) => _idType = idType;

      public override bool CanConvert(Type objectType) => true;

      public override void WriteJson(JsonWriter writer, object? value, JsonSerializer serializer) => writer.WriteValue(_idType.TextOf(value!));

      public override object? ReadJson(JsonReader reader, Type objectType, object? existingValue, JsonSerializer serializer)
      {
         if(reader.TokenType == JsonToken.Null) return null;
         State.Assert(reader.TokenType == JsonToken.String, () => $"A {objectType.Name} is stored as the text of its Guid, and this one is stored as a {reader.TokenType}.");
         return _idType.IdOf((string)reader.Value!);
      }
   }
}
