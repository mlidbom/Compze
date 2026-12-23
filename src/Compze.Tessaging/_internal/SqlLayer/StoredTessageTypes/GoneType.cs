using System.Reflection.Metadata;
using Compze.Tessaging._private.SystemBX.ReflectionBX;

namespace Compze.Tessaging._internal.SqlLayer.StoredTessageTypes;

///<summary>A type that is gone from this deployment, deleted from its code or no longer mapped, while the domain database stores tessages of it.</summary>
sealed class GoneType(int internedId, string lastKnownName)
{
   readonly string _lastKnownName = lastKnownName;

   ///<summary>The ID under which the database stores the type.</summary>
   internal int InternedId { get; } = internedId;

   ///<summary>The full name the type last had, as C# writes it.</summary>
   internal string Name => TypeName.Parse(_lastKnownName, new TypeNameParseOptions { MaxNodes = int.MaxValue }).GetFullNameCompilable();
}
