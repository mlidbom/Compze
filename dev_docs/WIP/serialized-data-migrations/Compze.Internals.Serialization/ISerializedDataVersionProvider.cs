using Compze.Serialization;

namespace Compze.Internals.Serialization;

///<summary>Provides the serialized data versions that a container serializes at: the versions that its domain database records, or, for a<br/>
/// container with no domain database, the versions that its build declares. Every Compze component that serializes a consumer's types<br/>
/// creates its serializer with them, so that everything a container stores is at the versions its database records.</summary>
///<remarks>Registered by the declaration of the domain database, such as <c>MsSqlDomainDatabase</c>, and for a container that declares<br/>
/// none, such as a best-effort endpoint's or a Typermedia client's, by Tessaging.</remarks>
public interface ISerializedDataVersionProvider
{
   ///<summary>The versions that this container serializes at, which stay the same for as long as the container exists.</summary>
   ///<remarks>The first call reads the versions that the database records. It fails when the container can't use the database: when the<br/>
   /// database is at a later version than the container's build declares, which an earlier build on a migrated database is, when it is<br/>
   /// at an earlier version than <see cref="SerializedDataVersionAttribute.MinimumSupportedVersion"/>, and when a store's own tables need a<br/>
   /// change that only the migration makes.</remarks>
   ///<remarks>A database that is at earlier versions than the build declares, but supported ones, is used as it is: the container<br/>
   /// serializes at the database's versions until <see cref="ISerializedDataMigrator"/> has migrated it.</remarks>
   SerializedDataVersions GetVersions();
}
