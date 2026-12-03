using Compze.TypeIdentifiers._private;

namespace Compze.TypeIdentifiers._internal;

internal static class PersistedTypeSpelling
{
   /// <summary>A mapped leaf GUID read as another identity is a retired type, including inside arrays and
   /// generic arguments. A stable name that now has a GUID still identifies the original type.</summary>
   internal static bool UsesRetiredTypeMapping(ITypeMap typeMap, string spelling) =>
      TypeIdentifier.Parse(spelling).MappedLeafGuids.Any(guid =>
      {
         var mapped = new MappedTypeIdentifier(guid).StringRepresentation;
         return typeMap.GetId(mapped).CanonicalString != mapped;
      });
}
