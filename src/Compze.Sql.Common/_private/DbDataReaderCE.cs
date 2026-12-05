namespace Compze.Sql.Common._private;

static class DbDataReaderCE
{
   internal static void ForEachSuccessfulRead<TReader>(this TReader @this, Action<TReader> forEach) where TReader : DbDataReader
   {
      while(@this.Read()) forEach(@this);
   }
}