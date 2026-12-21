using AccountManagement.Tapi;
using Compze.Abstractions;
using AccountManagement.Domain.Registration;
using Compze.Tessaging.Typermedia;

namespace AccountManagement.UserStories.Scenarios;

public class RegisterAccountScenario(IRemotableTypermediaNavigator navigator, string? email = null, string password = TestData.Passwords.ValidPassword) : ScenarioBase<(AccountResource.RegisterTommand.RegistrationAttemptResource Result, AccountResource? Account)>
{
   readonly IRemotableTypermediaNavigator _navigator = navigator;

   public EntityId AccountId { get; private set; } = EntityId.New();
   public string Email { get; private set; } = email ?? TestData.Emails.CreateUnusedEmail();
   public string Password  { get; private set; } = password;

   internal RegisterAccountScenario WithAccountId(EntityId acountId)
   {
      AccountId = acountId;
      return this;
   }

   internal RegisterAccountScenario WithEmail(string email)
   {
      Email = email;
      return this;
   }

   internal RegisterAccountScenario WithPassword(string password)
   {
      Password = password;
      return this;
   }

   public override (AccountResource.RegisterTommand.RegistrationAttemptResource Result, AccountResource? Account) Execute()
   {
      var registrationAttemptResult = _navigator.Navigate(Api.Tommand.Register(AccountId, Email, Password));

      return registrationAttemptResult.Status switch
      {
         RegistrationAttemptStatus.Successful             => (registrationAttemptResult, _navigator.Navigate(Api.Tuery.AccountById(AccountId))),
         RegistrationAttemptStatus.EmailAlreadyRegistered => (registrationAttemptResult, null),
         _                                                => throw new ArgumentOutOfRangeException()
      };
   }
}
