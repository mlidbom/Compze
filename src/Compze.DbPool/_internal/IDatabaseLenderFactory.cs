namespace Compze.DbPool._internal;

///<summary>Where the <see cref="DbPool"/>s of a container borrow their databases: what a provider's registration, such as<br/>
/// <c>PgSqlDbPoolSqlLayer()</c>, registers. It creates one <see cref="IDatabaseLender"/> for each pool.</summary>
interface IDatabaseLenderFactory
{
   ///<summary>The lender of a pool whose reservations last <paramref name="reservationLength"/>.</summary>
   IDatabaseLender CreateLender(TimeSpan reservationLength);
}
