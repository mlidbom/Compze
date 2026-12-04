using Compze.DbPool.MicrosoftSql;
using Compze.DbPool.MySql;
using Compze.DbPool.PostgreSql;
using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.Internals.Testing;
using Compze.Must;
using Compze.Tests.Infrastructure;
using Compze.Tests.Infrastructure.Matrix;
using Compze.Tests.Infrastructure.XUnit;
using Compze.Underscore;
using Xunit;

#pragma warning disable IDE1006 //Reviewed OK: Test Naming Styles

namespace Compze.DbPool.ServiceClient.Specifications;

///<summary>A pool in this project, whose build property <c>CompzeDbPoolService</c> names its DbPool service: <see cref="TheProjectsSetting"/>,<br/>
/// where nothing listens. The environment variable <c>COMPOSABLE_DBPOOL_SERVICE</c> names another machine meanwhile. SQLite's pools use no<br/>
/// service.</summary>
public abstract class A_pool_of_a_project_whose_setting_names_its_DbPool_service : UniversalTestBase
{
   ///<summary>What this project's file sets <c>CompzeDbPoolService</c> to.</summary>
   protected const string TheProjectsSetting = "127.0.0.2:9";

   ///<summary>The name the setting goes by in the project's runtimeconfig.json.</summary>
   protected const string TheSettingsRuntimeName = "Compze.DbPool.Service";

   const string ServiceAddressVariable = "COMPOSABLE_DBPOOL_SERVICE";

   IDependencyInjectionContainer? _container;

   protected Exception? Thrown { get; private set; }

   ///<summary>What the process reads as the setting while the pool is used, in place of the project's, as a process whose runtimeconfig.json<br/>
   /// held it would: null to leave the project's in place.</summary>
   protected virtual string? SettingInPlaceOfTheProjects => null;

   protected override async Task InitializeAsyncInternal()
   {
      if(TestEnv.SqlLayer is SqlLayer.Sqlite or SqlLayer.SqliteMemory) return;
      Environment.SetEnvironmentVariable(ServiceAddressVariable, "no-dbpool-service-here.invalid:7531");
      if(SettingInPlaceOfTheProjects is {} setting) AppContext.SetData(TheSettingsRuntimeName, setting);
      Thrown = await CaughtAsync(async () =>
      {
         _container = TestEnv.DIContainer.CreateTestingContainerBuilder()
                             ._mutate(it => RegisterTheProvider(it.Registrar.DbPool(TimeSpan.FromMinutes(2))))
                             .Build();
         await _container.Resolve<DbPool>().ConnectionStringForAsync("reserved where the project's setting points");
      });
   }

   protected override async Task DisposeAsyncInternal()
   {
      if(_container != null) await _container.DisposeAsync();
      Environment.SetEnvironmentVariable(ServiceAddressVariable, null);
      if(SettingInPlaceOfTheProjects != null) AppContext.SetData(TheSettingsRuntimeName, TheProjectsSetting);
   }

   protected static void SkipOnSqlite() =>
      Assert.SkipWhen(TestEnv.SqlLayer is SqlLayer.Sqlite or SqlLayer.SqliteMemory, "SQLite's pools use no DbPool service.");

   ///<summary>The exception of type <typeparamref name="TException"/> among what was thrown and what it wraps: a DI container may wrap what<br/>
   /// a component's creation threw in an exception of its own.</summary>
   protected TException TheThrown<TException>() where TException : Exception
   {
      for(var exception = Thrown; exception is not null; exception = exception.InnerException)
         if(exception is TException wanted) return wanted;
      throw new InvalidOperationException($"No {typeof(TException).Name} in what was thrown: {Thrown}");
   }

   ///<summary>The message of what was thrown, and of each exception it wraps, one a line.</summary>
   protected string TheMessagesOfWhatWasThrown()
   {
      var messages = new List<string>();
      for(var exception = Thrown; exception is not null; exception = exception.InnerException) messages.Add(exception.Message);
      return string.Join(Environment.NewLine, messages);
   }

   static async Task<Exception?> CaughtAsync(Func<Task> action)
   {
      try
      {
         await action();
         return null;
      }
#pragma warning disable CA1031 // What the pool threw is what the specifications assert on.
      catch(Exception thrown)
#pragma warning restore CA1031
      {
         return thrown;
      }
   }

   static IComponentRegistrar RegisterTheProvider(IComponentRegistrar registrar) => TestEnv.SqlLayer switch
   {
      SqlLayer.PgSql => registrar.PgSqlDbPoolSqlLayer(),
      SqlLayer.MySql => registrar.MySqlDbPoolSqlLayer(),
      SqlLayer.MsSql => registrar.MsSqlDbPoolSqlLayer(),
      var sqlite => throw new ArgumentOutOfRangeException(nameof(sqlite), sqlite, "SQLite's pools use no DbPool service.")
   };

   public class as_the_project_sets_it : A_pool_of_a_project_whose_setting_names_its_DbPool_service
   {
      [PCT] public void the_projects_runtime_configuration_holds_the_setting()
      {
         SkipOnSqlite();
         AppContext.GetData(TheSettingsRuntimeName).Must().Be(TheProjectsSetting);
      }

      [PCT] public void it_is_told_that_nothing_listens_at_the_address_the_setting_names_whatever_COMPOSABLE_DBPOOL_SERVICE_names()
      {
         SkipOnSqlite();
         TheThrown<DbPoolServiceNotFoundException>().Message.Must().Contain($"nothing listens at {TheProjectsSetting}, which the project's setting CompzeDbPoolService names");
      }
   }

   public class set_to_no_address : A_pool_of_a_project_whose_setting_names_its_DbPool_service
   {
      const string NoAddress = "threadripper";

      protected override string SettingInPlaceOfTheProjects => NoAddress;

      [PCT] public void its_creation_fails_naming_the_setting_and_what_it_holds()
      {
         SkipOnSqlite();
         TheMessagesOfWhatWasThrown().Must().Contain($"'{NoAddress}', which the project's setting CompzeDbPoolService names, is no address of a DbPool service");
      }
   }
}
