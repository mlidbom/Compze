using Compze.Teventive;

namespace Compze.Tests.Integration.CQRS.MemoryImageStateStore;

///<summary>A note, vocab or sentence: an interface that two taggregate classes of a memory image state store implement, through which a<br/>
/// specification reads them both. A deck is no note.</summary>
interface IStoredNote : ITaggregate;
