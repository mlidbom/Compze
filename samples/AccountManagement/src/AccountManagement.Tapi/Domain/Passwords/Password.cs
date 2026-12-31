using System.ComponentModel.DataAnnotations;
using AccountManagement.Domain.Passwords._private;

namespace AccountManagement.Domain.Passwords;

/// <summary>Note how all the business logic of a password is encapsulated and the instance is immutable after being created.</summary>
public partial class Password
{
   readonly byte[] _hash;
   readonly byte[] _salt;
   public byte[] GetHash() => _hash;
   public byte[] GetSalt() => _salt;

#pragma warning disable IDE0051 // Remove unused private members
   [System.Text.Json.Serialization.JsonConstructor] Password(byte[] hash, byte[] salt)
   {
      _hash = hash;
      _salt = salt;
   }
#pragma warning restore IDE0051 // Remove unused private members

   public Password(string password)
   {
      Policy.AssertPasswordMatchesPolicy(password); //Use a nested class to make the policy easily discoverable while keeping this class short and expressive.
      _salt = Guid.NewGuid().ToByteArray();
      _hash = PasswordHasher.HashPassword(salt: GetSalt(), password: password);
   }

   public bool IsCorrectPassword(string password) => GetHash().SequenceEqual(PasswordHasher.HashPassword(GetSalt(), password));

   public void AssertIsCorrectPassword(string attemptedPassword)
   {
      if(!IsCorrectPassword(attemptedPassword))
      {
         throw new WrongPasswordException();
      }
   }

   internal static IEnumerable<ValidationResult> Validate(string password, string passwordMemberName) => Policy.Validate(password, passwordMemberName);
}