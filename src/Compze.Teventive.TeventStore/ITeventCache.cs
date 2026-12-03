namespace Compze.Teventive.TeventStore;

///<summary>The tevent store's in-memory cache of the taggregate histories it has read and written.</summary>
public interface ITeventCache
{
   ///<summary>Empties the cache, so that each taggregate's history is read from the database again.</summary>
   void Clear();
}
