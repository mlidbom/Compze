using Compze.DependencyInjection.Abstractions;
using Compze.Teventive.MemoryImageStateStore._private.Storage;
using Compze.Teventive.TaggregateStores._internal;
using Compze.Threading;

namespace Compze.Teventive.MemoryImageStateStore._private.Declarations;

///<summary>One storage of a memory image state store as it is declared where the store is composed: the classes it stores, and its options.</summary>
interface IStorageDeclaration
{
   ///<summary>Asserts, once everything is declared, that the storage's declarations fit together.</summary>
   void AssertValid();

   ///<summary>Declares to <paramref name="registrar"/> that the container's type map covers the assembly of each class the storage holds by its type identity,<br/>
   /// as that assembly maps its types.</summary>
   void RequireTypeMappings(IComponentRegistrar registrar);

   ///<summary>The storage, with its services resolved by <paramref name="resolver"/>, and its classes' instances built by <paramref name="instantiator"/>.<br/>
   /// Its first load waits at most <paramref name="lockTimeout"/> for another memory image to release it. Each load runs on <paramref name="loadingThreads"/>.</summary>
   ITaggregateStorage CreateStorage(IRootResolver resolver, TaggregateInstantiator instantiator, WaitTimeout lockTimeout, LoadingThreads loadingThreads);
}
