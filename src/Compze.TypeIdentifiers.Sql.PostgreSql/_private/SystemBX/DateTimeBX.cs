using Compze.Contracts;

namespace Compze.TypeIdentifiers.Sql.PostgreSql._private.SystemBX;

///<summary>The member of Compze.Internals.SystemBX's <c>DateTimeBX</c> that this copy of Compze.Sql.PostgreSql uses.</summary>
static class DateTimeBX
{
   ///<summary>Like <see cref="DateTime.ToUniversalTime"/> except it will throw an exception if <paramref name="this"/>.Kind == <see cref="DateTimeKind.Unspecified"/> instead of assuming that Kind == <see cref="DateTimeKind.Local"/> and converting based on that assumption like <see cref="DateTime.ToUniversalTime"/> does.</summary>
   internal static DateTime ToUniversalTimeSafely(this DateTime @this)
   {
      Contract.Argument.Assert(@this.Kind != DateTimeKind.Unspecified,
                               () => """
                                     This DateTime instance does not have a Kind specified.
                                     This means that it is impossible to accurately persist and restore, or serialize between systems, because it is impossible to know if it refers to the current TimeZone or to UTC timezone.
                                     Please make sure that all DateTime instances passed to methods which will result in them being persisted or serialized contains a Kind
                                     """);
      return @this.ToUniversalTime();
   }
}
