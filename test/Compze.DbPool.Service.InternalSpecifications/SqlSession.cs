namespace Compze.DbPool.Service.InternalSpecifications;

///<summary>A session of a SQL instance, which a connection to it has: its id, by which the server ends it, and when it began, since a server may<br/>
/// give a later session the id of an ended one.</summary>
sealed class SqlSession
{
   internal SqlSession(long id, string began)
   {
      Id = id;
      Began = began;
   }

   internal long Id { get; }

   ///<summary>When the session began, as the server tells it, or nothing where the server never gives an id twice.</summary>
   internal string Began { get; }

   ///<summary>What tells the session from every other of the instance.</summary>
   internal string Identity => $"{Id} since '{Began}'";
}
