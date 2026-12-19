using Compze.Threading.Tasks;

namespace Compze.TypeIdentifiers.Sql.Common._private;

static class DbDataReaderBX
{
   extension<TReader>(TReader @this) where TReader : DbDataReader
   {
      ///<summary>What <paramref name="selectRow"/> selects of each row the reader reads, in the order it reads them.</summary>
      internal IReadOnlyList<TRow> SelectEachRow<TRow>(Func<TReader, TRow> selectRow)
      {
         var rows = new List<TRow>();
         while(@this.Read()) rows.Add(selectRow(@this));
         return rows;
      }

      ///<summary><see cref="DbDataReaderBX.extension{TReader}(TReader).SelectEachRow{TRow}"/>, reading each row asynchronously.</summary>
      internal async Task<IReadOnlyList<TRow>> SelectEachRowAsync<TRow>(Func<TReader, TRow> selectRow, CancellationToken cancellationToken)
      {
         var rows = new List<TRow>();
         while(await @this.ReadAsync(cancellationToken).caf()) rows.Add(selectRow(@this));
         return rows;
      }
   }
}
