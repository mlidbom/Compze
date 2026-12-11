using AccountManagement.Tapi;
using AccountManagement.Domain;
using Compze.Tessaging.Typermedia;

namespace AccountManagement.UserStories.Scenarios;

class ChangeAccountEmailScenario : ScenarioBase<AccountResource>
{
   readonly IRemotableTypermediaNavigator _navigator;

   internal string NewEmail { get; private set;} = TestData.Emails.CreateUnusedEmail();
   internal Email OldEmail { get; }

   internal ChangeAccountEmailScenario WithNewEmail(string newEmail)
   {
      NewEmail = newEmail;
      return this;
   }

   internal AccountResource Account { get; private set; }

   internal static ChangeAccountEmailScenario Create(IRemotableTypermediaNavigator navigator) => new(navigator, new RegisterAccountScenario(navigator).Execute().Account!);

   internal ChangeAccountEmailScenario(IRemotableTypermediaNavigator navigator, AccountResource account)
   {
      _navigator = navigator;
      Account = account;
      OldEmail = Account.Email;
   }

   public override AccountResource Execute()
   {
      Account.Tommands.ChangeEmail.WithEmail(NewEmail).Post().NavigateOn(_navigator);

      return Account = _navigator.Navigate(Api.Tuery.AccountById(Account.Id));
   }
}