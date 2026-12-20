using Compze.SerializedData;

namespace Compze.Internals.Serialization;

///<summary>Provides the serialized data versions that a container serializes at: the versions that its domain database records, or, for a<br/>
/// container with no domain database, the versions that its build declares. Every Compze component that serializes a consumer's types<br/>
/// creates its serializer with them, so that everything a container stores is at the versions its database records.</summary>
///<remarks>Registered by the declaration of the domain database, such as <c>MsSqlDomainDatabase</c>, and for a container that declares<br/>
/// none, such as a best-effort endpoint's or a Typermedia client's, by Tessaging.</remarks>
public interface ISerializedDataVersionProvider
{
   ///<summary>The versions that this container serializes at, which stay the same for as long as the container exists.</summary>
   ///<remarks>The first call reads the versions that the database records, of the assemblies that the container maps types of: another<br/>
   /// container's assemblies are no concern of this one. It fails when the container can't use the database: when the database is at a<br/>
   /// later version of an assembly than the container's build declares, which an earlier build on a migrated database is, when it is<br/>
   /// at an earlier version than <see cref="SerializedDataVersionAttribute.MinimumSupportedVersion"/>, and when it is marked as being<br/>
   /// migrated, which a migration that failed leaves it.</remarks>
   ///<remarks>A database that is at earlier versions than the build declares, but supported ones, is used as it is: the container<br/>
   /// serializes at the database's versions until <see cref="ISerializedDataMigrator"/> has migrated it.</remarks>
   ///<remarks>The versions that the build declares come from a component of the container, which a testing package replaces, so that a<br/>
   /// specification can run a container as a build of other versions than its assemblies declare.</remarks>
   SerializedDataVersions GetVersions();
}
