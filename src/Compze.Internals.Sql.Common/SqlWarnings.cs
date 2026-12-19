namespace Compze.Internals.Sql.Common;

///<summary>Where Compze.Internals.Sql writes its warnings, for every connection in the process: of a database call that took two seconds or more,<br/>
/// and of a database process lock whose session ended before its hold released it. Nowhere until the host says where, with<br/>
/// <see cref="WriteTo"/>.</summary>
public static class SqlWarnings
{
   //review-naming: SqlWarnings and SqlWarnings.WriteTo, chosen without asking.
   static Action<Exception?, string> _write = (_, _) => {};

   ///<summary>Has each warning from now on go to <paramref name="write"/>, with the exception that caused it, if there was one.</summary>
   public static void WriteTo(Action<Exception?, string> write) => Volatile.Write(ref _write, write);

   internal static void Write(string warning) => Volatile.Read(ref _write)(null, warning);

   internal static void Write(Exception cause, string warning) => Volatile.Read(ref _write)(cause, warning);
}
