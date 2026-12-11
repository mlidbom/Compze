using System.ComponentModel.DataAnnotations;
using AccountManagement.Tapi.ValidationAttributes;
using Compze.Tessaging;
using Compze.Tessaging.TessageTypes;

// ReSharper disable MemberCanBeMadeStatic.Global

namespace AccountManagement.Tapi;

public partial class AccountResource
{
   public static partial class Tommand
   {
      public partial class LogIn : Remotable.AtMostOnce.AtMostOnceTypermediaTommand<LogIn.LoginAttemptResult>
      {
         public static LogIn Create() => new() {Id = TessageId.New()};

         [Required] [Email] public string Email { get; init; } = string.Empty;
         [Required] public string Password { get; init; } = string.Empty;

         public LogIn WithValues(string email, string password) => new()
                                                                   {
                                                                      Id = Id,
                                                                      Email = email,
                                                                      Password = password
                                                                   };
      }
   }
}