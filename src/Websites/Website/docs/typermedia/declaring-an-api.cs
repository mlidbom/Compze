// ReSharper disable All

#region usings
using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.Tessaging.Endpoints;
using Compze.Tessaging.Endpoints.BestEffort;
using Compze.Tessaging.TessageTypes;
using Compze.TypeIdentifiers.DependencyInjection;
#endregion

#pragma warning disable // Documentation example code: deliberately illustrative, not production code.

namespace Compze.Tessaging.Typermedia.Documentation.DeclaringAnApi;

#region start
//The API's front door. Getting it takes no round trip: the caller creates the start resource itself.
public static class AccountsApi
{
   public static Remotable.NonTransactional.Tueries.NewableResultLink<AccountsStartResource> Start => new();
}

public class AccountsStartResource
{
   //A link: the tuery that gets an account.
   public GetAccountTuery Account(Guid accountId) => new(accountId);

   //A form: the tommand that opens an account.
   public OpenAccountTommand OpenAccount(string email) => new(email);
}
#endregion

#region resource
public class GetAccountTuery(Guid accountId) : Remotable.NonTransactional.Tueries.Tuery<AccountResource>
{
   public Guid AccountId { get; private set; } = accountId;
}

public class AccountResource(Guid accountId, string email)
{
   public Guid AccountId { get; private set; } = accountId;
   public string Email { get; private set; } = email;

   //A form the account hands out already filled in with its own id: the caller supplies only the new email.
   public ChangeEmailTommand ChangeEmail(string newEmail) => new(AccountId, newEmail);

   //A form whose handler acts outside the database: it sends an email.
   public SendPasswordResetEmailTommand SendPasswordResetEmail() => new(AccountId);
}
#endregion

#region tommands
public class OpenAccountTommand(string email) : Remotable.AtMostOnce.AtMostOnceTypermediaTommand<AccountResource>
{
   public string Email { get; private set; } = email;
}

public class ChangeEmailTommand(Guid accountId, string newEmail) : Remotable.AtMostOnce.AtMostOnceTypermediaTommand<AccountResource>
{
   public Guid AccountId { get; private set; } = accountId;
   public string NewEmail { get; private set; } = newEmail;
}

//Sending an email is no database work: its handler runs outside any transaction.
public class SendPasswordResetEmailTommand(Guid accountId) : Remotable.NonTransactional.Tommands.TypermediaTommand
{
   public Guid AccountId { get; private set; } = accountId;
}
#endregion

#region serving_endpoint
class AccountsApiEndpoint : BestEffortEndpointDeclaration<AccountsApiEndpoint>, IEndpointIdentity
{
   public static string Name => "AccountsApi";
   public static EndpointId Id { get; } = new(Guid.Parse("2F6B9E1D-7C43-4A85-B0D2-93E1C8A54F07"));

   protected override void RegisterComponents(IComponentRegistrar registrar) => registrar
      .RequireMappedTypesFromAssemblyContaining<GetAccountTuery>()
      .Register(Singleton.For<Accounts>().CreatedBy(() => new Accounts()),
                Singleton.For<Mailer>().CreatedBy(() => new Mailer()));

   protected override void RegisterTueryHandlers(ITueryHandlerRegistrar handle) => handle
      .ForTuery((GetAccountTuery tuery, Accounts accounts) => accounts.Get(tuery.AccountId));

   protected override void RegisterTypermediaTommandHandlers(ITypermediaTommandHandlerRegistrar handle) => handle
      .ForTommand((OpenAccountTommand tommand, Accounts accounts) => accounts.Open(tommand.Email))
      .ForTommand((ChangeEmailTommand tommand, Accounts accounts) => accounts.ChangeEmail(tommand.AccountId, tommand.NewEmail));

   //The handler takes the call's token last: the call's deadline cancels it.
   protected override void RegisterNonTransactionalTypermediaTommandHandlers(INonTransactionalTypermediaTommandHandlerRegistrar handle) => handle
      .ForTommand((SendPasswordResetEmailTommand tommand, Accounts accounts, Mailer mailer, CancellationToken cancellationToken) =>
                     mailer.SendPasswordResetAsync(accounts.Get(tommand.AccountId).Email, cancellationToken));
}
#endregion

#region accounts
class Accounts
{
   readonly System.Collections.Concurrent.ConcurrentDictionary<Guid, AccountResource> _accounts = new();

   public AccountResource Get(Guid accountId) => _accounts[accountId];

   public AccountResource Open(string email)
   {
      var account = new AccountResource(Guid.NewGuid(), email);
      _accounts[account.AccountId] = account;
      return account;
   }

   public AccountResource ChangeEmail(Guid accountId, string newEmail) => _accounts[accountId] = new AccountResource(accountId, newEmail);
}

class Mailer
{
   public Task SendPasswordResetAsync(string email, CancellationToken cancellationToken) => Task.Delay(TimeSpan.FromMilliseconds(10), cancellationToken);
}
#endregion
