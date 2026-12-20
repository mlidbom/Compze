using Compze.Teventive.Taggregates.BaseClasses;
using Compze.Teventive.TaggregateStores._internal;

namespace Compze.Teventive._internal;

///<summary>What a taggregate store needs of a taggregate beyond <see cref="ITaggregate"/>: to make an instance it serves to readers<br/>
/// read only, to know whether a publish has failed on an instance a unit of work is changing, whose state then can't be trusted,<br/>
/// and, for the store that persists taggregates as their state, to end an instance's restore from a snapshot, and to give a copy the<br/>
/// version of the instance it was copied from.</summary>
interface ITaggregateStoreInternals
{
   ///<summary>Ends this instance's restore from a snapshot, once its restoring code has returned: its entity collections take no more<br/>
   /// entities without their created tevents.</summary>
   void CompleteRestore();

   ///<summary>The unit of work holding this mutable instance, for entering its store call before a publish changes the instance.
   /// Cleared when the store releases it.</summary>
   TaggregateUnitOfWork? UnitOfWork { set; }

   ///<summary>From now on, publishing on this instance throws.</summary>
   void MakeReadOnly();

   ///<summary>The dependencies Compze passed to this instance at construction, for creating similar instances.</summary>
   TaggregateDependencies Dependencies { get; }

   ///<summary>Whether an exception has escaped a publish on this instance.</summary>
   bool HasPublicationFailure { get; }

   ///<summary>Gives this instance, just restored from a snapshot, the version of the instance the snapshot was taken of, so that<br/>
   /// the versions of its tevents continue from there.</summary>
   void ContinueVersion(int version);

   ///<summary>The class whose generic type definition, closed over each tevent, wraps the tevents this instance publishes.</summary>
   Type WrapperTeventImplementation { get; }
}
