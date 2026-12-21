// ReSharper disable MemberCanBeMadeStatic.Global

namespace AccountManagement.Tapi;

public partial class AccountResource
{
   public partial class LogInTommand
   {
      public class LoginAttemptResource
      {
         public string AuthenticationToken { get; private set; } = string.Empty;
         public bool Succeeded { get; private set; }

         public static LoginAttemptResource Success(string authenticationToken) => new()
                                                                                   {
                                                                                      AuthenticationToken = authenticationToken,
                                                                                      Succeeded = true
                                                                                   };

         public static LoginAttemptResource Failure() => new()
                                                         {
                                                            Succeeded = false
                                                         };
      }
   }
}
