namespace Compze.Tests.Infrastructure.Matrix;

/// <summary>
/// Extension methods for SqlLayer to provide convenient access to layer-specific values in tests.
/// </summary>
public static class SqlLayerExtensions
{
   public static TValue ValueFor<TValue>(
      this SqlLayer sqlLayer,
      TValue msSql,
      TValue mySql,
      TValue pgSql) where TValue : notnull
   {
      return sqlLayer switch
      {
         SqlLayer.MsSql        => msSql,
         SqlLayer.MySql        => mySql,
         SqlLayer.PgSql        => pgSql,
         _                     => throw new ArgumentOutOfRangeException(nameof(sqlLayer), sqlLayer, $"Unsupported sql layer: {sqlLayer}")
      };
   }
}
