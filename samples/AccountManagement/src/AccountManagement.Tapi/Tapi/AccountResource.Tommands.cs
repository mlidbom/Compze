
namespace AccountManagement.Tapi;

public partial class AccountResource
{
   public class AccountTommands
   {
#pragma warning disable IDE0051 // Remove unused private members
      [System.Text.Json.Serialization.JsonConstructor] AccountTommands(ChangeEmailTommand changeEmail, ChangePasswordTommand changePassword)
#pragma warning restore IDE0051 // Remove unused private members
      {
         ChangeEmail = changeEmail;
         ChangePassword = changePassword;
      }

      public AccountTommands(AccountResource accountResource)
      {
         ChangeEmail = new ChangeEmailTommand(accountResource.Id);
         ChangePassword = new ChangePasswordTommand(accountResource.Id);
      }

      public ChangeEmailTommand ChangeEmail { get; private set; }

      public ChangePasswordTommand ChangePassword { get; private set; }
   }
}