using Compze.Contracts;
using Compze.Underscore;

namespace Compze.Sql.PostgreSql._private.SystemBX;

static class DateTimeBX
{
   ///<summary>Like <see cref="DateTime.ToUniversalTime"/> except it will throw an exception if <paramref name="this"/>.Kind == <see cref="DateTimeKind.Unspecified"/> instead of assuming that Kind == <see cref="DateTimeKind.Local"/> and converting based on that assumption like <see cref="DateTime.ToUniversalTime"/> does.</summary>
   internal static DateTime ToUniversalTimeSafely(this DateTime @this) => @this.AssertHasKind().ToUniversalTime();

   ///<summary>Ensures that a DateTime instance has a Kind specified so that it can be accurately stored, restored, and passed between systems with different time zones without losing information</summary>
   static DateTime AssertHasKind(this DateTime @this) =>
      Contract.Argument.Assert(@this.Kind != DateTimeKind.Unspecified,
                               () => """
                                     This DateTime instance does not have a Kind specified. 
                                     This means that it is impossible to accurately persist and restore, or serialize between systems, because it is impossible to know if it refers to the current TimeZone or to UTC timezone. 
                                     Please make sure that all DateTime instances passed to methods which will result in them being persisted or serialized contains a Kind
                                     """).__(@this);
}
