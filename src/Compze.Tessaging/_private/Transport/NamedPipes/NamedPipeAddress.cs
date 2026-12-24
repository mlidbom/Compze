using System.Globalization;
using Compze.Internals.Contracts;
using Compze.Tessaging.Endpoints.Discovery;
using Compze.Tessaging._private.Transport.FramedConnections;

namespace Compze.Tessaging._private.Transport.NamedPipes;

///<summary>The named-pipe transport's <see cref="EndpointAddress"/> scheme: <c>compze.pipe://localhost/&lt;pipe-name&gt;</c>.<br/>
/// A pipe name is generated fresh per server start — the same-machine analog of the TCP transport's dynamically allocated ports.</summary>
static class NamedPipeAddress
{
   ///<summary>The URI scheme identifying an address served by the named-pipe transport.</summary>
   const string Scheme = "compze.pipe";

   ///<summary>What the name of every pipe begins with, whatever the version of the protocol its server speaks.</summary>
   const string UnversionedPrefix = "Compze.";

   ///<summary>Prefix for pipes using this protocol version. <see cref="FindServerProtocolVersion"/> identifies<br/>
   /// the server version before the client connects.</summary>
   static readonly string VersionedPrefix = $"{UnversionedPrefix}v{ExchangeFraming.Version}.";

   ///<summary>Creates a unique pipe identifier for a server instance.</summary>
   public static string CreateUniquePipeName() => $"{VersionedPrefix}{Guid.NewGuid():N}";

   ///<summary>The <see cref="EndpointAddress"/> a server listening on <paramref name="pipeName"/> publishes for clients to connect to.</summary>
   public static EndpointAddress CreateLocalAddressForPipe(string pipeName) => new(new Uri($"{Scheme}://localhost/{pipeName}"));

   ///<summary>The pipe name to connect to for <paramref name="address"/>. Asserts that the address belongs to this transport.</summary>
   public static string GetPipeName(EndpointAddress address)
   {
      Argument.Assert(address.Uri.Scheme == Scheme);
      return address.Uri.AbsolutePath.Trim('/');
   }

   ///<summary>Returns the protocol version encoded in <paramref name="pipeName"/>, or null for an unrecognized format.</summary>
   ///<remarks>The prefix is <c>Compze.v&lt;version&gt;.</c> followed by a unique suffix. Version 1 used<br/>
   /// <c>Compze.</c> followed by 32 hexadecimal digits.</remarks>
   internal static int? FindServerProtocolVersion(string pipeName)
   {
      if(!pipeName.StartsWithOrdinal(UnversionedPrefix)) return null;
      var suffix = pipeName[UnversionedPrefix.Length..];
      if(Guid.TryParseExact(suffix, "N", out _)) return 1;

      return suffix.Split('.', count: 2) is [['v', .. var version], { Length: > 0 }] &&
             int.TryParseInvariant(version, NumberStyles.None, out var versionNumber)
                ? versionNumber
                : null;
   }

   internal static bool Exists(string pipeName)
   {
      if(!pipeName.StartsWithOrdinal(VersionedPrefix) || !Guid.TryParseExact(pipeName[VersionedPrefix.Length..], "N", out _))
         return false;
      if(OperatingSystem.IsWindows())
         return Directory.EnumerateFiles(@"\\.\pipe\", pipeName).Any();

      //NamedPipeServerStream binds a relative name as CoreFxPipe_<name> in the runtime's temporary directory.
      try { _ = File.GetAttributes(Path.Combine(Path.GetTempPath(), "CoreFxPipe_" + pipeName)); }
      catch(FileNotFoundException) { return false; }
      catch(DirectoryNotFoundException) { return false; }
      return true;
   }
}
