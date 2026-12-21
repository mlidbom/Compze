using System.ComponentModel;
using AccountManagement.Domain.Registration;

// ReSharper disable MemberCanBeMadeStatic.Global Because we want these members to be accessed through the fluent API we don't want to make them static.

namespace AccountManagement.Tapi;

public partial class AccountResource
{
   public partial class RegisterTommand
   {
      public class RegistrationAttemptResource
      {
         [System.Text.Json.Serialization.JsonConstructor] public RegistrationAttemptResource(RegistrationAttemptStatus status, AccountResource? registeredAccount)
         {
            if(status == RegistrationAttemptStatus.Successful && registeredAccount is null) throw new InvalidEnumArgumentException("Status cannot be successful and registered account null");
            Status = status;
            RegisteredAccount = registeredAccount;
         }

         public RegistrationAttemptStatus Status { get; private set; }
         public AccountResource? RegisteredAccount { get; private set; }
      }
   }
}
