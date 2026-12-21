using AccountManagement.Tapi.ValidationAttributes;
using Compze.Abstractions;
using System.ComponentModel.DataAnnotations;
using Compze.Tessaging.TessageTypes;

// ReSharper disable PropertyCanBeMadeInitOnly.Global

namespace AccountManagement.Tapi;

public partial class AccountResource
{
   public class ChangeEmailTommand : Remotable.AtMostOnce.AtMostOnceTypermediaTommand
   {
      [System.Text.Json.Serialization.JsonConstructor] public ChangeEmailTommand(EntityId accountId, string email)
      {
         AccountId = accountId;
         Email = email;
      }

      internal ChangeEmailTommand(EntityId accountId) => AccountId = accountId;

      [Required] public EntityId AccountId { get; private set; }
      [Required] [Email] public string Email { get; private set; } = string.Empty;

      public ChangeEmailTommand WithEmail(string email) => new(AccountId)
                                                           {
                                                              Email = email
                                                           };
   }
}
