using AccountManagement.Tapi;
using Compze.Tessaging.Typermedia;

namespace AccountManagement.UserStories.Scenarios;

public class LoginScenario(IRemotableTypermediaNavigator navigator, string email, string password) : ScenarioBase<AccountResource.LogInTommand.LoginAttemptResource>
{
   readonly IRemotableTypermediaNavigator _navigator = navigator;
   string Password { get; set; } = password;
   string Email { get; set; } = email;

   internal LoginScenario WithEmail(string email)
   {
      Email = email;
      return this;
   }

   internal LoginScenario WithPassword(string password)
   {
      Password = password;
      return this;
   }

   public override AccountResource.LogInTommand.LoginAttemptResource Execute() => _navigator.Navigate(Api.Tommand.Login(Email, Password));
}