using Compze.Abstractions;
using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.DependencyInjection.Microsoft;
using Compze.Serialization.SystemTextJson.Wiring;
using Compze.Sql.PostgreSql.Wiring;
using Compze.Tessaging.Engine;
using Compze.Tessaging.Engine.Wiring;
using Compze.Tessaging.TessageBus;
using Compze.Teventive;
using Compze.Teventive.MemoryImageStateStore;
using Compze.Teventive.MemoryImageStateStore.PostgreSql.Wiring;
using Compze.Teventive.Taggregates;
using Compze.Teventive.Taggregates.BaseClasses;
using Compze.Teventive.Taggregates.Tevents;
using Compze.Teventive.TaggregateStores;
using Compze.Teventive.TeventStore.PostgreSql.Wiring;
using Compze.Teventive.TeventStore.Wiring;
using Compze.Threading;
using Compze.TypeIdentifiers;
using Compze.TypeIdentifiers.DependencyInjection;
using Compze.UnitOfWork;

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
   UserTevent(EntityId userId) : base(userId) {}

   internal class Registered(EntityId userId, string email) : UserTevent(userId), IUserTevent.IRegistered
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

   public User(TaggregateDependencies dependencies) : base(dependencies) {}

   public string Email { get; private set; } = "";

   public void Register(string email) => Publish(new UserTevent.Registered(EntityId.New(), email));

   public void ChangeEmail(string email) => Publish(new UserTevent.ChangedEmail(email));

   public static User Empty(TaggregateDependencies dependencies) => new(dependencies);

   public UserSnapshot TakeSnapshot() => new(Id, Email);

   public void RestoreFrom(UserSnapshot snapshot)
   {
      RestoreIdentity(snapshot.Id);
      Email = snapshot.Email;
   }
}

class UserSnapshot(EntityId id, string email)
{
   public EntityId Id { get; } = id;
   public string Email { get; } = email;
}
#endregion

//The website's assembly declares the mapper of Tessaging's examples as its one AssemblyTypeMapper. An application's assembly
//   declares its own: [assembly: AssemblyTypeMapper(typeof(UserTypeMappings))].
#region type-mappings
class UserTypeMappings : IAssemblyTypeMapper
{
   public void Map(IAssemblyTypeMappingRegistrar map) => map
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

#region handlers
static class UserHandlers
{
   internal static void Declare(ILocalTessagingEngineBuilder engine) => engine
      .RegisterTessageBusHandlers(handle => handle.BestEffortTevents
         .ForTevent((IUserTevent.IRegistered registered) => Console.WriteLine($"Welcome, {registered.Email}!"))
         .ForTevent((IUserTevent.IChangedEmail changed) => Console.WriteLine($"Your email is now {changed.Email}.")));
}
#endregion

static class TaggregateStoresExample
{
   internal static IDependencyInjectionContainer ComposeATeventStore()
   {
      #region composing-the-tevent-store
      var connectionString = Environment.GetEnvironmentVariable("USERS_CONNECTION_STRING")
                          ?? throw new InvalidOperationException("Set USERS_CONNECTION_STRING.");
      IContainerBuilder containerBuilder = new MicrosoftContainerBuilder();
      containerBuilder.Registrar
                      .PgSqlDomainDatabase("Users", connectionString)
                      .PgSqlTeventStoreSqlLayer()
                      .SystemTextJsonTeventStoreSerializer()
                      .RequireMappedTypesFromAssemblyContaining<User>()
                      .TeventStore(store => store.Taggregate(dependencies => new User(dependencies)))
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
                      .SystemTextJsonTaggregateSnapshotSerializer()
                      .MemoryImageStateStore(store => store
                         .Taggregate(User.Empty)
                         .Index<User, string>(user => [user.Email])
                         .StoredInJsonFiles(folder, files => files.FolderOf<User>("users")))
                      .LocalTessagingEngine(UserHandlers.Declare);

      var container = containerBuilder.Build();
      container.RootResolver.Resolve<IMemoryImageStateStore>().LoadFromStorage();
      #endregion
      return container;
   }

   internal static IDependencyInjectionContainer ComposeAMemoryImageStateStoreInTables(string connectionString)
   {
      IContainerBuilder containerBuilder = new MicrosoftContainerBuilder();
      #region stored-in-tables
      containerBuilder.Registrar
                      .PgSqlDomainDatabase("Users", connectionString)
                      .PgSqlMemoryImageStateStoreSqlLayer()
                      .SystemTextJsonTaggregateSnapshotSerializer()
                      .MemoryImageStateStore(store => store
                         .Taggregate(User.Empty)
                         .StoredInTheDomainDatabase(rows => rows.ClassNamed<User>("user")))
                      .LocalTessagingEngine(UserHandlers.Declare);
      #endregion
      var container = containerBuilder.Build();
      container.RootResolver.Resolve<IMemoryImageStateStore>().LoadFromStorage();
      return container;
   }

   internal static async Task ConvertTheTables(string connectionString)
   {
      #region tables-held-for-a-batch
      IContainerBuilder containerBuilder = new MicrosoftContainerBuilder();
      containerBuilder.Registrar
                      .PgSqlDomainDatabase("Users", connectionString)
                      .PgSqlMemoryImageStateStoreSqlLayer();
      await using var container = containerBuilder.Build();

      var renamedRows = await container.RootResolver.Resolve<ITaggregateTables>()
                                       .RunHoldingTheTablesAsync("renaming the class name \"member\" to \"user\"", WaitTimeout.Seconds(75), async (session, cancellation) =>
                                        {
                                           await using var transaction = await session.BeginTransactionAsync(cancellation);
                                           await using var command = session.CreateCommand();
                                           command.Transaction = transaction;
                                           command.CommandText = "UPDATE MemoryImageStateStoreTaggregate SET ClassName = 'user' WHERE ClassName = 'member'";
                                           var renamed = await command.ExecuteNonQueryAsync(cancellation);
                                           await transaction.CommitAsync(cancellation);
                                           return renamed;
                                        });
      Console.WriteLine($"Renamed {renamedRows} rows.");
      #endregion
   }

   internal static EntityId Add(IDependencyInjectionContainer container)
   {
      #region adding
      var userId = container.ScopeFactory.ExecuteUnitOfWork(unitOfWork =>
      {
         var user = unitOfWork.Resolve<ITaggregateStoreUpdater>().Create<User>();
         user.Register("ada@example.com"); //Prints "Welcome, ada@example.com!" before it returns.
         return user.Id;
      });
      #endregion
      return userId;
   }

   internal static void Change(IDependencyInjectionContainer container, EntityId userId)
   {
      #region getting-for-update
      container.ScopeFactory.ExecuteUnitOfWork(unitOfWork =>
      {
         var user = unitOfWork.Resolve<ITaggregateStoreUpdater>().GetForUpdate<User>(userId);
         user.ChangeEmail("ada.lovelace@example.com"); //Prints "Your email is now ada.lovelace@example.com." before it returns.
      });
      #endregion
   }

   internal static async Task ChangeAsynchronously(IDependencyInjectionContainer container, EntityId userId)
   {
      #region getting-for-update-asynchronously
      await container.ScopeFactory.ExecuteUnitOfWorkAsync(async unitOfWork =>
      {
         var user = await unitOfWork.Resolve<ITaggregateStoreUpdater>().GetForUpdateAsync<User>(userId);
         user.ChangeEmail("countess@example.com");
      });
      #endregion
   }

   internal static (string email, bool found) Read(IDependencyInjectionContainer container, EntityId userId)
   {
      #region reading
      var taggregates = container.RootResolver.Resolve<ITaggregateStoreReader>();
      var user = taggregates.Get<User>(userId);
      //user.Email is "ada.lovelace@example.com". Calling user.ChangeEmail(...) would throw: the instance is read only.

      var found = taggregates.TryGet(EntityId.New(), out User? _);
      //found is false: no store holds a user with that id.
      #endregion
      return (user.Email, found);
   }

   internal static (string Email, EntityId[] UsersWithTheSameEmail) ConsistentRead(IDependencyInjectionContainer container, EntityId userId)
   {
      #region consistent-read
      var store = container.RootResolver.Resolve<IMemoryImageStateStore>();
      var users = container.RootResolver.Resolve<ITaggregateStoreReader>();
      var usersByEmail = container.RootResolver.Resolve<ITaggregateIndex<User, string>>();

      return store.ConsistentRead(() =>
      {
         var email = users.Get<User>(userId).Email;
         return (email, usersByEmail.Lookup(email).Select(it => it.Id).ToArray());
      });
      #endregion
   }

   internal static ITaggregateReference<User> Reference(IDependencyInjectionContainer container, EntityId userId)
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
