// ReSharper disable All

#region usings
using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.DependencyInjection.Microsoft;
using Compze.Tessaging.Engine;
using Compze.Tessaging.Engine.Wiring;
using Compze.Tessaging.TessageTypes;
using Compze.UnitOfWork;
#endregion

#pragma warning disable // Documentation example code: deliberately illustrative, not production code.

namespace Compze.Tessaging.Typermedia.Documentation.InOneProcess;

#region strictly_local_tessages
public class GetAccountSettingsTuery : StrictlyLocal.Tueries.StrictlyLocalTuery<GetAccountSettingsTuery, AccountSettingsResource>;

public class AccountSettingsResource(string displayName, bool receivesNewsletter)
{
   public string DisplayName { get; } = displayName;
   public bool ReceivesNewsletter { get; } = receivesNewsletter;

   public ChangeDisplayNameTommand ChangeDisplayName(string displayName) => new(displayName);
   public ToggleNewsletterTommand ToggleNewsletter() => new();
}

//Returns nothing.
public class ChangeDisplayNameTommand(string displayName) : StrictlyLocal.Tommands.StrictlyLocalTommand
{
   public string DisplayName { get; } = displayName;
}

//Returns the settings as they are after the change.
public class ToggleNewsletterTommand : StrictlyLocal.Tommands.StrictlyLocalTommand<AccountSettingsResource>;
#endregion

static class InOneProcessExample
{
   internal static async Task RunAsync()
   {
      #region composing
      IContainerBuilder containerBuilder = new MicrosoftContainerBuilder();
      containerBuilder.Registrar
                      .Register(Singleton.For<SettingsStore>().CreatedBy(() => new SettingsStore()))
                      .LocalTessagingEngine(engine => engine
                         .RegisterTypermediaHandlers(handle =>
                         {
                            handle.Tueries.ForTuery((GetAccountSettingsTuery _, SettingsStore store) => store.Current);
                            handle.Tommands.ForTommand((ChangeDisplayNameTommand tommand, SettingsStore store) => store.ChangeDisplayName(tommand.DisplayName))
                               .ForTommand((ToggleNewsletterTommand _, SettingsStore store) => store.ToggleNewsletter());
                         }));

      await using var container = containerBuilder.Build();
      #endregion

      #region executing_independently
      var navigator = container.RootResolver.Resolve<IIndependentLocalTypermediaNavigator>();

      var settings = navigator.Execute(new GetAccountSettingsTuery());
      navigator.Execute(settings.ChangeDisplayName("Ada"));
      settings = navigator.Execute(settings.ToggleNewsletter());
      #endregion

      #region executing_in_a_unit_of_work
      container.ScopeFactory.ExecuteUnitOfWork(unitOfWork =>
      {
         var session = unitOfWork.Resolve<ILocalTypermediaNavigatorSession>();
         var settings = session.Execute(new GetAccountSettingsTuery());
         session.Execute(settings.ChangeDisplayName("Ada Lovelace")); //Commits, or rolls back, with the unit of work.
      });
      #endregion

      #region executing_asynchronously
      settings = await navigator.ExecuteAsync(new GetAccountSettingsTuery());
      await navigator.ExecuteAsync(settings.ChangeDisplayName("Ada"));

      await container.ScopeFactory.ExecuteUnitOfWorkAsync(async unitOfWork =>
      {
         var session = unitOfWork.Resolve<ILocalTypermediaNavigatorSession>();
         var current = await session.ExecuteAsync(new GetAccountSettingsTuery());
         await session.ExecuteAsync(current.ChangeDisplayName("Ada Lovelace"));
      });
      #endregion

      Console.WriteLine($"{navigator.Execute(new GetAccountSettingsTuery()).DisplayName}, newsletter: {settings.ReceivesNewsletter}");
      await container.RootResolver.Resolve<ILocalTessagingEngine>().StopAsync();
   }
}

class SettingsStore
{
   public AccountSettingsResource Current { get; private set; } = new("", receivesNewsletter: false);

   public void ChangeDisplayName(string displayName) => Current = new AccountSettingsResource(displayName, Current.ReceivesNewsletter);

   public AccountSettingsResource ToggleNewsletter() => Current = new AccountSettingsResource(Current.DisplayName, !Current.ReceivesNewsletter);
}
