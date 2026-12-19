using System.Reflection;

namespace Compze.TypeIdentifiers._private.SystemBX.ReflectionBX;

///<summary>The members of Compze.Internals.SystemBX's <c>AssemblyBX</c> that the type map uses.</summary>
static class AssemblyBX
{
   extension(Assembly @this)
   {
      internal string? SimpleName => @this.GetName().Name;

      internal string PublicKeyTokenString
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
