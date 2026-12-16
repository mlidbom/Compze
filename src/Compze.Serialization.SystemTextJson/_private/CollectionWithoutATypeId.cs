using System.Reflection;
using System.Text.Json;
using Compze.Abstractions.Serialization._internal;

namespace Compze.Serialization.SystemTextJson._private;

///<summary>Which collections a member declared as a BCL collection interface can hold without a <c>$type</c>, and what they read back as.</summary>
sealed class CollectionWithoutATypeId
{
   static readonly MethodInfo ArrayEmpty = typeof(Array).GetMethod(nameof(Array.Empty))!;

   internal static CollectionWithoutATypeId? For(Type declaredType) =>
      CollectionInterfaces.TheTypeReadBackAs(declaredType) is {} type ? new CollectionWithoutATypeId(type) : null;

   internal Type TypeReadBackAs { get; }
   readonly Type? _listItemType;
   readonly Array? _emptyCollectionExpression;

   CollectionWithoutATypeId(Type typeReadBackAs)
   {
      TypeReadBackAs = typeReadBackAs;
      if(typeReadBackAs.GetGenericTypeDefinition() != typeof(List<>)) return;
      _listItemType = typeReadBackAs.GetGenericArguments()[0];
      _emptyCollectionExpression = (Array)ArrayEmpty.MakeGenericMethod(_listItemType).Invoke(null, null)!;
   }

   internal bool Includes(object value) => value.GetType() == TypeReadBackAs || IsACollectionExpressionOfTheDeclaredItemType(value);

   ///<summary>The compiler uses <see cref="Array.Empty{T}"/> for an empty collection expression targeting a read-only sequence interface.<br/>
   /// For bytes, System.Text.Json writes that array as the empty Base64 string. No other byte array is written without its type here.</summary>
   internal bool IsTheEmptyByteArray(in Utf8JsonReader reader) =>
      _listItemType == typeof(byte) && reader.TokenType == JsonTokenType.String && reader.ValueTextEquals("");

   ///<summary>A collection expression made for an <c>IReadOnlyList&lt;Novel&gt;</c> and held as an <c>IReadOnlyList&lt;Book&gt;</c> needs its<br/>
   /// <c>$type</c>. Without it each novel would read back as a book.</summary>
   bool IsACollectionExpressionOfTheDeclaredItemType(object value)
   {
      //refactor: The empty array and the item type check belong in CollectionExpressionLists, in Compze.Abstractions. They are here so that
      //   the change that brought them released Compze.Serialization.SystemTextJson alone, rather than Compze.Abstractions and the eleven
      //   packages that use its internals. Move them at Compze.Abstractions' next release.
      if(_listItemType == null) return false;
      return ReferenceEquals(value, _emptyCollectionExpression)
          || CollectionExpressionLists.Include(value.GetType()) && value.GetType().GetGenericArguments()[0] == _listItemType;
   }
}
