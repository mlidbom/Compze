// ReSharper disable MemberCanBeMadeStatic.Global we want the fluid navigation to be composable with other APIs (AccountApi as a member property in a composite API for a composite UI etc) so static navigation is out.
// ReSharper disable MemberCanBeMadeStatic.Local

using Compze.Abstractions;
using Compze.Internals.SystemBX;
using Compze.Tessaging.TessageTypes;
using Compze.Tessaging.Typermedia;

namespace AccountManagement.Tapi;

/// <summary>
/// The start of the AccountManagement tapi: the one tuery a client needs to know. Everything else the tapi offers is<br/>
/// reached from the <see cref="StartResource"/> it gets. <see cref="AccountApi"/> offers the navigations from it.
/// </summary>
static class AccountWebClientApi
{
   //refactor: AccountWebClientApi is named after, and kept apart from AccountApi for, a client that isn't .NET, navigating the
   //   tapi from TypeScript in a browser. Compze has no plans for such clients (Magnus, 2026-12-14). Its Start belongs in AccountApi.
   public static Remotable.NonTransactional.Tueries.NewableResultLink<StartResource> Start => new();
}


/// <summary>
/// This is the entry point to the AccountManagement tapi for all .Net clients. It provides a simple intuitive fluent API for accessing all the functionality in the AccountManagement application.
/// </summary>
public class AccountApi : IStaticInstancePropertySingleton<AccountApi>
{
   public static AccountApi Instance { get; } = new();

   NavigationSpecification<StartResource> Start => NavigationSpecification.Get(AccountWebClientApi.Start);

   public TuerySection Tuery => new();
   public TommandsSection Tommand => new();

   public class TuerySection
   {
      static readonly NavigationSpecification<StartResource.TueriesResource> Tueries = Instance.Start.Select(start => start.Tueries);

      public NavigationSpecification<AccountResource> AccountById(EntityId accountId) => Tueries.Get(tueries => tueries.AccountById(accountId));
   }

   public class TommandsSection
   {
      static NavigationSpecification<StartResource.TommandsResource> Tommands => Instance.Start.Select(start => start.TommandsResources);

      public NavigationSpecification<AccountResource.Tommand.Register> Register() => Tommands.Select(tommands => tommands.Register);
      public NavigationSpecification<AccountResource.Tommand.Register.RegistrationAttemptResult> Register(EntityId accountId, string email, string password) => Tommands.Post(tommands => tommands.Register.WithValues(accountId, email, password));

      public NavigationSpecification<AccountResource.Tommand.LogIn> Login() => Tommands.Select(tommands => tommands.Login);
      public NavigationSpecification<AccountResource.Tommand.LogIn.LoginAttemptResult> Login(string email, string password) => Tommands.Post(tommands => tommands.Login.WithValues(email, password));
   }

}
