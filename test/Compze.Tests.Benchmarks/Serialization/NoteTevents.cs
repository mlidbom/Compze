using Compze.Abstractions;
using Compze.Teventive.Taggregates.BaseClasses;
using Compze.Teventive.Taggregates.Tevents;

namespace Compze.Tests.Benchmarks.Serialization;

interface INoteTevent : ITaggregateTeventWithIdentity
{
   interface ICreated : INoteTevent, ITaggregateCreatedTevent
   {
      NoteContent Content { get; }
   }
}

interface INoteTevent<out T> : ITaggregateTevent<T> where T : INoteTevent;

abstract class NoteTevent : TaggregateTeventWithIdentity, INoteTevent
{
   protected NoteTevent() {}
   NoteTevent(TaggregateId noteId) : base(noteId) {}

   internal class Created(TaggregateId noteId, NoteContent content) : NoteTevent(noteId), INoteTevent.ICreated
   {
      public NoteContent Content { get; } = content;
   }
}

#pragma warning disable CA1812 // Instantiated via reflection: the taggregate wraps each tevent it publishes in it, closed over the tevent's type.
class NoteTevent<T>(T tevent) : TaggregateTevent<T>(tevent), INoteTevent<T> where T : INoteTevent;
