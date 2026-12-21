using AccountManagement.Tapi.ValidationAttributes;
using Compze.Abstractions;
using JetBrains.Annotations;
using System.ComponentModel.DataAnnotations;
using Compze.Tessaging;
using Compze.Tessaging.TessageTypes;

// ReSharper disable MemberCanBeMadeStatic.Global Because we want these members to be accessed through the fluent API we don't want to make them static.

namespace AccountManagement.Tapi;

public partial class AccountResource
{
   public partial class RegisterTommand : Remotable.AtMostOnce.AtMostOnceTypermediaTommand<RegisterTommand.RegistrationAttemptResource>, IValidatableObject
   {
      public static RegisterTommand Create() => new()
                                                {
                                                   AccountId = EntityId.New(),
                                                   Id = TessageId.New()
                                                };

      //Note the use of a custom validation attributes.
      [Required(ErrorMessageResourceType = typeof(RegisterAccountTommandResources), ErrorMessageResourceName = "IdMissing")]
      public EntityId AccountId { [UsedImplicitly] get; set; } = EntityId.New();

      [Email(ErrorMessageResourceType = typeof(RegisterAccountTommandResources), ErrorMessageResourceName = "EmailInvalid")]
      [Required(ErrorMessageResourceType = typeof(RegisterAccountTommandResources), ErrorMessageResourceName = "EmailMissing")]
      public string Email { [UsedImplicitly] get; set; } = string.Empty;

      [Required(ErrorMessageResourceType = typeof(RegisterAccountTommandResources), ErrorMessageResourceName = "PasswordMissing")]
      public string Password { get; set; } = string.Empty;

      public IEnumerable<ValidationResult> Validate(ValidationContext validationContext) => Domain.Passwords.Password.Validate(Password, nameof(Password));

      internal RegisterTommand WithValues(EntityId accountId, string email, string password) => new()
                                                                                                {
                                                                                                   Id = TessageId.New(),
                                                                                                   AccountId = accountId,
                                                                                                   Email = email,
                                                                                                   Password = password
                                                                                                };
   }
}
