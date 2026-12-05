namespace Compze.DbPool._internal;

///<summary>A database an <see cref="IDatabaseLender"/> lent a <see cref="IDbPool"/>: reserved for the pool and empty.</summary>
sealed class LentDatabase
{
   internal LentDatabase(string name, string connectionString)
   {
      Name = name;
      ConnectionString = connectionString;
   }

   ///<summary>The database's name on its server, for the pool's log.</summary>
   internal string Name { get; }

   ///<summary>What the pool hands out for the reservation name the database was lent for.</summary>
   internal string ConnectionString { get; }
}
