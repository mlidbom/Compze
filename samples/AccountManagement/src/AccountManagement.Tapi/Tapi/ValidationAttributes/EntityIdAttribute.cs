using AccountManagement.Tapi.ValidationAttributes.Helpers;

namespace AccountManagement.Tapi.ValidationAttributes;

public sealed class EntityIdAttribute : GuidValidationAttribute
{
   protected override bool IsValid(Guid value) => value != Guid.Empty;
}