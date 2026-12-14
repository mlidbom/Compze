using System.Reflection;

namespace Compze.Internals.SystemBX.ReflectionBX;

public static class AssemblyBX
{
   extension(Assembly @this)
   {
      public string? SimpleName => @this.GetName().Name;

      public string PublicKeyTokenString
      {
         get
         {
            var tokenBytes = @this.GetName().GetPublicKeyToken();
            if(tokenBytes == null || tokenBytes.Length == 0)
               return "";

            return Convert.ToHexStringLower(tokenBytes);
         }
      }
   }
}
