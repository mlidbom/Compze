using System.Security.Cryptography;
using System.Text;
using CommunityToolkit.Diagnostics;

namespace AccountManagement.Domain.Passwords;

public partial class Password
{
   //The nested class encapsulates password hashing.
   static class PasswordHasher
   {
      public static byte[] HashPassword(byte[] salt, string password) //Extract to a private nested PasswordHasher class if this class gets uncomfortably long.
      {
         Guard.IsNotNull(salt);
         Guard.IsNotEmpty(salt);
         Guard.IsNotNullOrWhiteSpace(password);

         var encodedPassword = Encoding.Unicode.GetBytes(password);
         var saltedPassword = salt.Concat(encodedPassword).ToArray();

         return SHA256.HashData(saltedPassword);
      }
   }
}