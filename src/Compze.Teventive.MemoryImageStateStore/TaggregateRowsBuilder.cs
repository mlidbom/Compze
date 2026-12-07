using Compze.Contracts;
using Compze.Teventive.MemoryImageStateStore._internal;
using Compze.Teventive.MemoryImageStateStore._internal.SqlLayer;
using Compze.Teventive.MemoryImageStateStore._private.Tables;
using static Compze.Contracts.Contract;

namespace Compze.Teventive.MemoryImageStateStore;

///<summary>Declares, for a memory image state store kept in the domain database's tables<br/>
/// (<see cref="MemoryImageStateStoreBuilder.StoredInTheDomainDatabase"/>), the name by which each taggregate class's rows hold it, and the<br/>
/// cache the store starts from, if any.</summary>
///<remarks>A cache is plugged in by a package of its own, such as Compze.Teventive.MemoryImageStateStore.MemoryPack's<br/>
/// <c>StartingFromAMemoryPackCache(folder)</c>.</remarks>
public sealed class TaggregateRowsBuilder
{
   readonly Dictionary<Type, string> _namesByClass = new();

   internal TaggregateRowsBuilder() {}

   ///<summary>Declares that the rows of <typeparamref name="TTaggregate"/> hold its class by <paramref name="name"/>, as<br/>
   /// <see cref="TaggregateFilesBuilder.FolderOf{TTaggregate}"/> names a class's folder: a name of the consumer's own, not the class's<br/>
   /// .NET name, so that the class can be renamed or moved and its rows still be read. Each class the store keeps is named, and no two<br/>
   /// share a name.</summary>
   ///<remarks>A store reads only the rows of the names it declares: the rows of a class it no longer keeps are left as they are.</remarks>
   public TaggregateRowsBuilder ClassNamed<TTaggregate>(string name) where TTaggregate : class, ITaggregate
   {
      Argument.Assert(!string.IsNullOrWhiteSpace(name) && name.Length <= IMemoryImageStateStoreSqlLayer.TableSchemaStrings.ClassNameLength,
                      () => $"The name of {typeof(TTaggregate).FullName} in the rows, \"{name}\", must be a name of at most {IMemoryImageStateStoreSqlLayer.TableSchemaStrings.ClassNameLength} characters.");
      State.Assert(!_namesByClass.ContainsKey(typeof(TTaggregate)), () => $"The name of {typeof(TTaggregate).FullName} in the rows is declared twice.");
      var sharing = _namesByClass.FirstOrDefault(it => it.Value == name).Key;
      State.Assert(sharing == null, () => $"{typeof(TTaggregate).FullName} and {sharing!.FullName} are both named \"{name}\" in the rows. Each class needs a name of its own.");
      _namesByClass.Add(typeof(TTaggregate), name);
      return this;
   }

   internal IReadOnlyDictionary<Type, string> NamesByClass => _namesByClass;

   ///<summary>The cache the store starts from, if a package of its own plugged one in, such as Compze.Teventive.MemoryImageStateStore.MemoryPack.</summary>
   internal LoadCacheOfTheRows? LoadCache { get; private set; }

   ///<summary>Has the store start from a cache in <paramref name="format"/>, kept in <paramref name="folder"/>, reading the snapshots of only the<br/>
   /// rows that changed since it was written.</summary>
   internal TaggregateRowsBuilder StartFrom(ILoadCacheFormat format, DirectoryInfo folder)
   {
      State.Assert(LoadCache == null, () => "A cache for the store's start is declared twice.");
      LoadCache = new LoadCacheOfTheRows(format, folder);
      return this;
   }
}
