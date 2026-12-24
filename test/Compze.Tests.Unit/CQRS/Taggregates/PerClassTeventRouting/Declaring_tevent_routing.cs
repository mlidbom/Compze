using Compze.Internals.Contracts.Exceptions;
using Compze.Must;
using Compze.Teventive;
using Compze.Teventive.Taggregates.BaseClasses;
using Compze.xUnitBDD;
using static Compze.Must.MustActions;

#pragma warning disable IDE1006 //Reviewed OK: Test Naming Styles

namespace Compze.Tests.Unit.CQRS.Taggregates.PerClassTeventRouting;

///<summary>The mistakes in declaring tevent routing that would silently lose a class's appliers, components or slots, rejected with an exception.</summary>
public static class Declaring_tevent_routing
{
   public static class A_note_class_that_inherits_its_base_classes_routing_without_declaring_its_own
   {
      [XF] public static void throws_when_constructed_naming_both_classes() =>
         Invoking(() => new NoteWithInheritedRouting(ContainerTaggregateDependencies.SystemClockDependencies)).Must().Throw<Exception>()
                                                          .Which.Message.Must().Contain($"{typeof(NoteWithInheritedRouting).FullName} uses the tevent routing declared for {typeof(Note).FullName}");
   }

   public static class Extending_the_routing_of_a_class_that_is_not_the_direct_base_class
   {
      [XF] public static void throws_naming_the_direct_base_class() =>
         Invoking(SkippingNote.ExtendRoutingFromIndirectBaseClass).Must().Throw<ArgumentException>()
                                                                     .Which.Message.Must().Contain($"{typeof(NoteBetween).FullName} is");
   }

   public static class A_taggregate_class_whose_TeventAppliers_returns_none
   {
      [XF] public static void throws_when_constructed_naming_the_class() =>
         Invoking(() => new NoteWithoutTeventAppliers(ContainerTaggregateDependencies.SystemClockDependencies)).Must().Throw<StateAssertionFailedException>()
                                                        .Which.Message.Must().Contain($"{typeof(NoteWithoutTeventAppliers).FullName} declares no tevent appliers");
   }

   public static class A_component_whose_parents_routing_has_no_entry_for_it
   {
      [XF] public static void throws_when_constructed_naming_the_component() =>
         Invoking(() => new NoteWithUnroutedComponent(ContainerTaggregateDependencies.SystemClockDependencies)).Must().Throw<StateAssertionFailedException>()
                                                          .Which.Message.Must().Contain(typeof(ForgottenComponent).FullName!);
   }

   ///<summary>A taggregate class whose override of <c>TeventAppliers</c> returns no routing.</summary>
   class NoteWithoutTeventAppliers : Taggregate<NoteWithoutTeventAppliers, INoteTevent, NoteTevent, INoteTevent<INoteTevent>, NoteTevent<NoteTevent>>
   {
      public NoteWithoutTeventAppliers(TaggregateDependencies dependencies) : base(dependencies) {}

      protected override TeventRouting TeventAppliers => null!;
   }

   ///<summary>A note class that declares no routing of its own, and so inherits <see cref="Note"/>'s.</summary>
   class NoteWithInheritedRouting(TaggregateDependencies dependencies) : Note(dependencies);

   ///<summary>A note class with a component whose entry its routing forgot.</summary>
   class NoteWithUnroutedComponent : Note
   {
      static readonly TeventRouting<NoteWithUnroutedComponent, INoteTevent> Appliers = NoteAppliers.Extend<NoteWithUnroutedComponent>(_ => {});
      static readonly TeventRouting<NoteWithUnroutedComponent, INoteTevent> Handlers = NoteHandlers.Extend<NoteWithUnroutedComponent>(_ => {});

      protected override TeventRouting TeventAppliers => Appliers;
      protected override TeventRouting TeventHandlers => Handlers;

      ///<summary>Constructs its component, as a note does, and construction fails there. The component is never retained.</summary>
      internal NoteWithUnroutedComponent(TaggregateDependencies dependencies) : base(dependencies) => _ = new ForgottenComponent(this);
   }

   class ForgottenComponent : TeventiveComponent<NoteWithUnroutedComponent, INoteTevent, NoteTevent, ForgottenComponent, IVocabTevent.Forms, VocabTevent.Forms>
   {
      static readonly TeventRouting<ForgottenComponent, IVocabTevent.Forms> Appliers = DeclareAppliers(_ => {});

      protected override TeventRouting TeventAppliers => Appliers;

      public ForgottenComponent(NoteWithUnroutedComponent note) : base(note) {}
   }

   abstract class NoteBetween(TaggregateDependencies dependencies) : Note(dependencies);

   abstract class SkippingNote : NoteBetween
   {
      protected SkippingNote(TaggregateDependencies dependencies) : base(dependencies) {}

      internal static void ExtendRoutingFromIndirectBaseClass() => NoteAppliers.Extend<SkippingNote>(_ => {});
   }
}
