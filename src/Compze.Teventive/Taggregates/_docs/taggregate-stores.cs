using System.Text.Json;
using Compze.Abstractions;
using Compze.Abstractions.Configuration;
using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.DependencyInjection.Microsoft;
using Compze.Serialization.Newtonsoft.Wiring;
using Compze.Sql.Sqlite;
using Compze.Sql.Sqlite.Wiring;
using Compze.Tessaging.Engine;
using Compze.Tessaging.Engine.Wiring;
using Compze.Tessaging.TessageBus;
using Compze.Teventive;
using Compze.Teventive.MemoryImageStateStore;
using Compze.Teventive.MemoryImageStateStore.Sqlite.Wiring;
using Compze.Teventive.Taggregates;
using Compze.Teventive.Taggregates.BaseClasses;
using Compze.Teventive.Taggregates.Tevents;
using Compze.Teventive.TaggregateStores;
using Compze.Teventive.TeventStore.Sqlite.Wiring;
using Compze.Teventive.TeventStore.Wiring;
using Compze.TypeIdentifiers;
using Compze.TypeIdentifiers.DependencyInjection;
using Compze.TypeIdentifiers.Interning.Sqlite.Wiring;

#pragma warning disable // Documentation example code: a small example domain, shown in regions.
// ReSharper disable ClassNeverInstantiated.Global
// ReSharper disable UnusedMember.Global

// ReSharper disable once CheckNamespace
namespace Website.Teventive.Taggregates.TaggregateStores;

#region tevents
interface IUserTevent : ITaggregateTeventWithIdentity
{
   interface IPropertyUpdated : IUserTevent
   {
      interface IEmail : IPropertyUpdated
      {
         string Email { get; }
      }
   }

   interface IRegistered : IUserTevent, ITaggregateCreatedTevent, IPropertyUpdated.IEmail;
   interface IChangedEmail : IUserTevent, IPropertyUpdated.IEmail;
}

interface IUserTevent<out T> : ITaggregateTevent<T> where T : IUserTevent;
#endregion

#region tevent-classes
abstract class UserTevent : TaggregateTeventWithIdentity, IUserTevent
{
   protected UserTevent() {}
   UserTevent(TaggregateId userId) : base(userId) {}

   internal class Registered(TaggregateId userId, string email) : UserTevent(userId), IUserTevent.IRegistered
   {
      public string Email { get; } = email;
   }

   internal class ChangedEmail(string email) : UserTevent, IUserTevent.IChangedEmail
   {
      public string Email { get; } = email;
   }
}

class UserTevent<T>(T tevent) : TaggregateTevent<T>(tevent), IUserTevent<T> where T : IUserTevent;
#endregion

#region user
class User : Taggregate<User, IUserTevent, UserTevent, IUserTevent<IUserTevent>, UserTevent<UserTevent>>,
             ISnapshotable<User, UserSnapshot>
{
   static readonly TeventRouting<User, IUserTevent> Appliers = DeclareAppliers(it => it
     .For<IUserTevent.IPropertyUpdated.IEmail>(static (user, updated) => user.Email = updated.Email));

   protected override TeventRouting TeventAppliers => Appliers;

   User() {}

   public string Email { get; private set; } = "";

   public static User Register(string email)
   {
      var user = new User();
      user.Publish(new UserTevent.Registered(TaggregateId.New(), email));
      return user;
   }

   public void ChangeEmail(string email) => Publish(new UserTevent.ChangedEmail(email));

   public static User Empty() => new();

   public UserSnapshot TakeSnapshot() => new(Id, Email);

   public void RestoreFrom(UserSnapshot snapshot)
   {
      RestoreIdentity(snapshot.Id);
      Email = snapshot.Email;
   }
}

class UserSnapshot(TaggregateId id, string email)
{
   public TaggregateId Id { get; } = id;
   public string Email { get; } = email;
}
#endregion

//The website's assembly declares the mapper of Tessaging's examples as its one AssemblyTypeMapper. An application's assembly
//   declares its own: [assembly: AssemblyTypeMapper(typeof(UserTypeMappings))].
#region type-mappings
class UserTypeMappings : IAssemblyTypeMapper
{
   public void Map(IAssemblyTypeMappingRegistrar map) => map
      .Map<User>("d99df6e2-4926-4a3f-9e47-a7e88bae2f88")
      .Map<IUserTevent>("ef02a7c7-939b-446d-8815-53ce207ef1a4")
      .Map<IUserTevent.IPropertyUpdated>("afe08b01-7cb9-4bf0-98bf-741b0bc538ad")
      .Map<IUserTevent.IPropertyUpdated.IEmail>("e7715993-23e8-4b28-95df-45e13732eb52")
      .Map<IUserTevent.IRegistered>("1eca21cc-194c-41e0-87f8-5f0b276217a8")
      .Map<IUserTevent.IChangedEmail>("b048018c-ef55-4b22-9f0f-86b9101ad2f3")
      .Map<UserTevent>("830075ee-aa88-4f55-aded-76af9e9ac3a4")
      .Map<UserTevent.Registered>("28fa53e8-8252-4b6c-8788-2f2c921f8692")
      .Map<UserTevent.ChangedEmail>("08633e53-c32c-4f8c-b91f-3d19a5cecad1")
      .MapOpenGeneric(typeof(UserTevent<>), "0594c73a-624a-4cfe-be88-342636e2a0d6");
}
#endregion

#region sqlite-files
//Gives every connection string name a SQLite database file of its own in the data directory.
class SqliteFilesIn(DirectoryInfo dataDirectory) : IConfigurationParameterProvider
{
   readonly DirectoryInfo _dataDirectory = dataDirectory;

   public string GetString(string parameterName, string? valueIfMissing = null) =>
      $"Data Source={Path.Combine(_dataDirectory.FullName, parameterName + ".sqlite")}";
}
#endregion

#region handlers
static class UserHandlers
{
   internal static void Declare(LocalTessagingEngineBuilder engine) => engine
      .RegisterTessageBusHandlers(handle => handle
         .ForTevent((IUserTevent.IRegistered registered) => Console.WriteLine($"Welcome, {registered.Email}!"))
         .ForTevent((IUserTevent.IChangedEmail changed) => Console.WriteLine($"Your email is now {changed.Email}.")));
}
#endregion

static class TaggregateStoresExample
{
   internal static IDependencyInjectionContainer ComposeATeventStore(DirectoryInfo dataDirectory)
   {
      //todo:compze: TeventStoreRegistrar.TeventStore's connectionName is only checked for being non-empty, and used for nothing:
      //   the store uses the domain database's connection. Drop the "Users" argument here, and the page needs no word on it,
      //   once Compze removes the parameter.
      #region composing-the-tevent-store
      IContainerBuilder containerBuilder = new MicrosoftContainerBuilder();
      containerBuilder.Registrar
                      .Register(Singleton.For<IConfigurationParameterProvider>().CreatedBy(() => new SqliteFilesIn(dataDirectory)))
                      .SqliteDomainDatabase("Users")
                      .SqliteTypeIdInterner(new SqliteDomainDatabase("Users"))
                      .SqliteTeventStoreSqlLayer()
                      .NewtonsoftTeventStoreSerializer()
                      .RequireMappedTypesFromAssemblyContaining<User>()
                      .TeventStore("Users", store => store.Taggregate<User>())
                      .LocalTessagingEngine(UserHandlers.Declare);

      var container = containerBuilder.Build();
      #endregion
      return container;
   }

   internal static IDependencyInjectionContainer ComposeAMemoryImageStateStoreInFiles(DirectoryInfo folder)
   {
      #region composing-the-memory-image-state-store
      IContainerBuilder containerBuilder = new MicrosoftContainerBuilder();
      containerBuilder.Registrar
                      .MemoryImageStateStore(store => store
                         .Taggregate(User.Empty)
                         .StoredInJsonFiles(folder, new JsonSerializerOptions { WriteIndented = true }, files => files.FolderOf<User>("users")))
                      .LocalTessagingEngine(UserHandlers.Declare);

      var container = containerBuilder.Build();
      container.RootResolver.Resolve<IMemoryImageStateStore>().LoadFromStorage();
      #endregion
      return container;
   }

   internal static IDependencyInjectionContainer ComposeAMemoryImageStateStoreInTables(FileInfo databaseFile)
   {
      IContainerBuilder containerBuilder = new MicrosoftContainerBuilder();
      #region stored-in-tables
      containerBuilder.Registrar
                      .SqliteDomainDatabase(databaseFile)
                      .SqliteMemoryImageStateStoreSqlLayer()
                      .MemoryImageStateStore(store => store
                         .Taggregate(User.Empty)
                         .StoredInTheDomainDatabase(new JsonSerializerOptions(), rows => rows.ClassNamed<User>("user")))
                      .LocalTessagingEngine(UserHandlers.Declare);
      #endregion
      var container = containerBuilder.Build();
      container.RootResolver.Resolve<IMemoryImageStateStore>().LoadFromStorage();
      return container;
   }

   internal static TaggregateId Add(IDependencyInjectionContainer container)
   {
      #region adding
      var userId = container.ScopeFactory.ExecuteUnitOfWork(unitOfWork =>
      {
         var user = User.Register("ada@example.com");
         unitOfWork.Resolve<ITaggregateStoreUpdater>().Add(user); //Prints "Welcome, ada@example.com!" before it returns.
         return user.Id;
      });
      #endregion
      return userId;
   }

   internal static void Change(IDependencyInjectionContainer container, TaggregateId userId)
   {
      #region getting-for-update
      container.ScopeFactory.ExecuteUnitOfWork(unitOfWork =>
      {
         var user = unitOfWork.Resolve<ITaggregateStoreUpdater>().GetForUpdate<User>(userId);
         user.ChangeEmail("ada.lovelace@example.com"); //Prints "Your email is now ada.lovelace@example.com." before it returns.
      });
      #endregion
   }

   internal static async Task ChangeAsynchronously(IDependencyInjectionContainer container, TaggregateId userId)
   {
      #region getting-for-update-asynchronously
      await container.ScopeFactory.ExecuteUnitOfWorkAsync(async unitOfWork =>
      {
         var user = await unitOfWork.Resolve<ITaggregateStoreUpdater>().GetForUpdateAsync<User>(userId);
         user.ChangeEmail("countess@example.com");
      });
      #endregion
   }

   internal static (string email, bool found) Read(IDependencyInjectionContainer container, TaggregateId userId)
   {
      #region reading
      var taggregates = container.RootResolver.Resolve<ITaggregateStoreReader>();
      var user = taggregates.Get<User>(userId);
      //user.Email is "ada.lovelace@example.com". Calling user.ChangeEmail(...) would throw: the instance is read only.

      var found = taggregates.TryGet(TaggregateId.New(), out User? _);
      //found is false: no store holds a user with that id.
      #endregion
      return (user.Email, found);
   }

   internal static ITaggregateReference<User> Reference(IDependencyInjectionContainer container, TaggregateId userId)
   {
      #region referencing
      var ada = container.RootResolver.Resolve<ITaggregateStoreReader>().Reference<User>(userId);

      container.ScopeFactory.ExecuteUnitOfWork(unitOfWork =>
         unitOfWork.Resolve<ITaggregateStoreUpdater>().GetForUpdate<User>(ada.Id).ChangeEmail("ada@analytical.engine"));

      //ada.Current.Email is now "ada@analytical.engine".
      #endregion
      return ada;
   }
}
