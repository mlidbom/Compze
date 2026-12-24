using Compze.Internals.SystemBX.ReflectionBX;
using Compze.Tessaging.TessageBus;
using Compze.Tessaging.TessageTypes;

namespace Compze.Teventive._private;

///<summary>Creates the wrapper tevents that publishers declare, and gives the type of the wrapper of a publisher that declares none.</summary>
static class WrapperTevent
{
   ///<summary>Wraps <paramref name="tevent"/> in <paramref name="wrapperTeventImplementation"/>'s generic type definition closed over the tevent's runtime type,<br/>
   /// so that the wrapper is assignable to the wrapper interface of every tevent type the wrapped tevent itself is assignable to.<br/>
   /// This is the one home of publisher-declared wrapping: a taggregate wrapping in its declared wrapper implementation and a shared tomponent's slot<br/>
   /// wrapping in its adopting wrapper tevent both close their wrapper type here.</summary>
   internal static IPublisherTevent<ITevent> Create(Type wrapperTeventImplementation, ITevent tevent) =>
      (IPublisherTevent<ITevent>)Constructor.ForGenericType(wrapperTeventImplementation)
                                            .WithArgument(tevent.GetType())
                                            .Invoke(tevent);

   ///<summary>The wrapper type <see cref="PublisherTevent.WrapTevent{TTevent}"/> produces for a tevent of <paramref name="teventType"/>: <see cref="PublisherTevent{TTevent}"/> closed over it.</summary>
   internal static Type GetDefaultWrapperType(Type teventType) => typeof(PublisherTevent<>).MakeGenericType(teventType);
}
