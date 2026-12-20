namespace Compze.Serialization.Testing._private;

///<summary>The kinds of value Compze stores of a consumer's types, each written and read by the store it is stored in.</summary>
enum StoredValueKind
{
   ///<summary>A taggregate's snapshot, as a memory image state store stores it.</summary>
   Snapshot,

   ///<summary>A tevent, wrapped as its taggregate publishes it, as the tevent store stores it.</summary>
   Tevent,

   ///<summary>An exactly-once tessage, as an endpoint's inbox and outbox store it.</summary>
   Tessage,

   ///<summary>A document, as the document db stores it.</summary>
   Document
}
