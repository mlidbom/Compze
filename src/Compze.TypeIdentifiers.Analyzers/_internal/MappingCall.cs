using Microsoft.CodeAnalysis;

namespace Compze.TypeIdentifiers.Analyzers._internal;

/// <summary>
/// The call on a type mapper's registrar that gives a type its type id, as a warning shows it and the code fix writes it:<br/>
/// <c>.Map&lt;TheType&gt;("…")</c>, or, for a generic type, or one nested in a generic type, <c>.MapOpenGeneric(typeof(TheType&lt;&gt;), "…")</c>.
/// </summary>
static class MappingCall
{
   /// <summary>
   /// The call that maps <paramref name="type"/> to the type id <paramref name="typeId"/>, from the registrar before it, with<br/>
   /// <paramref name="spell"/> writing a type as the code the call goes in names it.
   /// </summary>
   internal static string Of(INamedTypeSymbol type, string typeId, Func<INamedTypeSymbol, string> spell) =>
      TheAssemblysTypeMapper.IsMappedWithMapOpenGeneric(type)
         ? $".MapOpenGeneric(typeof({spell(type.OriginalDefinition.ConstructUnboundGenericType())}), \"{typeId}\")"
         : $".Map<{spell(type)}>(\"{typeId}\")";
}
