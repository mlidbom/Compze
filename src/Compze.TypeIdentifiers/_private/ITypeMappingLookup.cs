using System.Diagnostics.CodeAnalysis;
using Compze.TypeIdentifiers._private;

namespace Compze.TypeIdentifiers._private;

/// <summary>
/// Provides the lookup operations that <see cref="TypeIdentifier"/> subtypes need to resolve themselves
/// to .NET <see cref="Type"/> instances and to transform themselves into persisted form.
/// </summary>
interface ITypeMappingLookup
{
   bool TryGetLeafType(Guid guid, [NotNullWhen(true)] out Type? type);
   bool TryGetOpenGenericType(Guid guid, [NotNullWhen(true)] out Type? openGenericType);
   bool TryGetLeafTypeGuid(Type type, out Guid guid);
   bool TryGetOpenGenericGuid(Type type, out Guid guid);
   bool IsStableType(Type type);
}
