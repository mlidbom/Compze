namespace Compze.TypeIdentifiers;

/// <summary>
/// Fluent interface for declaring type↔GUID mappings within an <see cref="IAssemblyTypeMapper"/>.
/// </summary>
public interface IAssemblyTypeMappingRegistrar
{
   /// <summary>Map a concrete leaf type to a GUID.</summary>
   IAssemblyTypeMappingRegistrar Map<T>(string id);

   /// <summary>Map an open generic definition (e.g. <c>typeof(MyGeneric&lt;&gt;)</c>) to a GUID.</summary>
   IAssemblyTypeMappingRegistrar MapOpenGeneric(Type openGenericType, string id);

   ///<summary>Has a persisted <c>$type</c> holding <paramref name="retiredTypeId"/>, the GUID of a type that no longer exists, read as a<br/>
   /// <typeparamref name="T"/>: for when a mapped type is merged into another, as a type renamed keeps its GUID.</summary>
   ///<remarks><typeparamref name="T"/> is written with the GUID of its own mapping, which this assembly must declare with <see cref="Map{T}"/>.<br/>
   /// A retired GUID is never mapped again, to this type or to another.</remarks>
   ///<remarks>If an older deployment first stores the retired type after a merging deployment has cached the ids for
   /// <typeparamref name="T"/>, a bulk document lookup filtered to <typeparamref name="T"/> can miss those new rows.
   /// It sees them after the interner reloads its identities, for example on encountering an unknown stored id,
   /// looking up an unknown type, or restarting the deployment. A lookup by document key examines the ids at that key.</remarks>
   IAssemblyTypeMappingRegistrar ReadRetiredTypeAs<T>(string retiredTypeId);
}
