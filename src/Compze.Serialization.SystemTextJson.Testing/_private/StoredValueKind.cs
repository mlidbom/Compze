namespace Compze.Serialization.SystemTextJson.Testing._private;

///<summary>The kinds of value Compze's stores keep of a consumer's types, each written and read by the store that keeps it.</summary>
enum StoredValueKind
{
   ///<summary>A taggregate's snapshot, as a memory image state store keeps it.</summary>
   Snapshot,

   ///<summary>A tevent, wrapped as its taggregate publishes it, as the tevent store keeps it.</summary>
   Tevent,

   ///<summary>An exactly-once tessage, as an endpoint's inbox and outbox keep it.</summary>
   Tessage,

   ///<summary>A document, as the document db keeps it.</summary>
   Document
}
