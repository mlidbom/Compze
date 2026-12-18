using Compze.Contracts;
using System.Runtime.CompilerServices;
using Compze.Teventive.Taggregates.BaseClasses;
using Compze.Teventive.Taggregates.Tevents;

namespace Compze.Teventive._internal;

///<summary>Wraps a tevent as a taggregate class wraps the tevents it publishes, with no instance of the class: for writing a tevent as<br/>
/// a tevent store keeps it, without the taggregate that would publish it.</summary>
static class TeventsAsTheirTaggregateClassPublishesThem
{
   ///<summary><paramref name="tevent"/>, wrapped as a <paramref name="taggregateClass"/> wraps it when it publishes it.</summary>
   internal static ITaggregateTevent<ITaggregateTeventWithIdentity> Wrap(Type taggregateClass, ITaggregateTeventWithIdentity tevent) =>
      TaggregateIdentifyingTevent.WrapIn(WrapperTeventImplementationOf(taggregateClass), tevent);

   static Type WrapperTeventImplementationOf(Type taggregateClass)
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
