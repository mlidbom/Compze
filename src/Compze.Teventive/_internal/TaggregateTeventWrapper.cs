using System.Runtime.CompilerServices;
using Compze.Abstractions;
using Compze.Internals.Contracts;
using Compze.Internals.SystemBX;
using Compze.Teventive.Taggregates.BaseClasses;
using Compze.Teventive.Taggregates.Tevents;
using Compze.Teventive.Taggregates.Tevents._internal;

namespace Compze.Teventive._internal;

///<summary>Wraps a tevent as a taggregate class wraps the tevents it publishes, with no instance of the class: for writing a tevent as<br/>
/// a tevent store or an endpoint stores it, without the taggregate that would publish it.</summary>
static class TaggregateTeventWrapper
{
   ///<summary><paramref name="tevent"/>, wrapped as a <paramref name="taggregateClass"/> wraps it when it publishes it.</summary>
   internal static ITaggregateTevent<ITaggregateTeventWithIdentity> Wrap(Type taggregateClass, ITaggregateTeventWithIdentity tevent) =>
      TaggregateIdentifyingTevent.WrapIn(GetWrapperTeventImplementation(taggregateClass), tevent);

   ///<summary><paramref name="tevent"/>, as a <paramref name="taggregateClass"/> publishes it: with the taggregate's id, the version and the time<br/>
   /// that publishing sets on it, and wrapped as the class wraps it.</summary>
   ///<remarks>A tevent that creates its taggregate has the taggregate's id already, and gives the taggregate version 1. Any other gets a new id,<br/>
   /// unless it was created with one, and version 2.</remarks>
   internal static ITaggregateTevent<ITaggregateTevent> WrapAsPublished(Type taggregateClass, ITaggregateTevent tevent)
   {
      var published = (IMutableTaggregateTevent)tevent;
      if(tevent.TaggregateId is null) published.SetTaggregateIdInternal(EntityId.New());
      published.SetTaggregateVersionInternal(tevent is ITaggregateCreatedTevent ? 1 : 2);
      published.SetUtcTimeStampInternal(new DateTimeOffset(DateTime.UtcNow.TruncateToMicroseconds()));
      return TaggregateIdentifyingTevent.WrapIn(GetWrapperTeventImplementation(taggregateClass), tevent);
   }

   static Type GetWrapperTeventImplementation(Type taggregateClass)
   {
      Argument.Assert(typeof(ITaggregateStoreInternals).IsAssignableFrom(taggregateClass) && !taggregateClass.IsAbstract,
                      $"{taggregateClass.FullName} is no class of taggregates that publish tevents: it derives from no Taggregate base class, or is abstract.");

      //hack: A taggregate class declares its wrapper with the protected virtual property Taggregate.WrapperTeventImplementation, of an
      //   instance, which a class derived from a taggregate overrides. It is read from an instance made without running a constructor,
      //   which gives what publishing uses for every override that returns a type and reads no state, as every override does.
      //refactor: How a class wraps its tevents is a fact of the class: declared as one, it would need no instance.
      return ((ITaggregateStoreInternals)RuntimeHelpers.GetUninitializedObject(taggregateClass)).WrapperTeventImplementation;
   }
}
