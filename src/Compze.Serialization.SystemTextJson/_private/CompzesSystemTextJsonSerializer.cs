using System.Text.Json;
using Compze.Abstractions.Serialization._internal;
using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.TypeIdentifiers;

namespace Compze.Serialization.SystemTextJson._private;

///<summary>Writes and reads a consumer's types with System.Text.Json and <see cref="CompzesJsonSerializerOptions"/>.</summary>
class CompzesSystemTextJsonSerializer : IJsonSerializer
{
   readonly JsonSerializerOptions _options;

   internal CompzesSystemTextJsonSerializer(JsonSerializerOptions options) => _options = options;

   ///<summary>Registers the container's one serializer with <see cref="CompzesJsonSerializerOptions"/> and no rules of a serializer's own,<br/>
   /// which every serializer of the container without rules of its own shares, unless it is registered already.</summary>
   ///<remarks>System.Text.Json builds a type's contract once in each options instance, and Compze's serializer compiles the setters of its<br/>
   /// private members as it does. Shared, they are built once in the container, not once in each serializer.</remarks>
   internal static void RegisterTheOneTheContainersSerializersShare(IComponentRegistrar registrar)
   {
      if(registrar.IsRegistered<CompzesSystemTextJsonSerializer>()) return;

      registrar.Register(Singleton.For<CompzesSystemTextJsonSerializer>()
                                  .CreatedBy((ITypeMap typeMap) => new CompzesSystemTextJsonSerializer(CompzesJsonSerializerOptions.For(typeMap))));
   }

   public string Serialize(object instance) => JsonSerializer.Serialize(instance, instance.GetType(), _options);

   ///<summary>Writes <paramref name="instance"/> as a <paramref name="declaredType"/>: with a <c>$type</c> when it is of a type derived from it.</summary>
   public string Serialize(object instance, Type declaredType) => JsonSerializer.Serialize(instance, declaredType, _options);

   public object Deserialize(Type type, string json) => JsonSerializer.Deserialize(json, type, _options)!;

   ///<summary>What <see cref="Serialize(object,Type)"/> writes, in UTF-8 without a byte order mark, as System.Text.Json writes it before it<br/>
   /// makes a .NET string of it.</summary>
   public byte[] SerializeToUtf8(object instance, Type declaredType) => JsonSerializer.SerializeToUtf8Bytes(instance, declaredType, _options);

   ///<summary>The <paramref name="type"/> that <paramref name="utf8"/> holds, or null for JSON that holds null.</summary>
   public object? DeserializeFromUtf8(Type type, ReadOnlySpan<byte> utf8) => JsonSerializer.Deserialize(utf8, type, _options);
}
