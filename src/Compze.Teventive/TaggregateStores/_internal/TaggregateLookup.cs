using System.Diagnostics.CodeAnalysis;
using Compze.Abstractions;
using Compze.Teventive.TaggregateStores._private;

namespace Compze.Teventive.TaggregateStores._internal;

///<summary>What a taggregate store found for a typed lookup by id, for which the class asked for and the id together are the key: the<br/>
/// taggregate, when the store holds the id as a <typeparamref name="TTaggregate"/>; otherwise nothing, whether the store holds no<br/>
/// taggregate with the id, or holds it as another class. Every typed lookup of the stores answers with one, from which<br/>
/// <see cref="ITaggregateStoreReader.TryGet{TTaggregate}"/> gives false and <see cref="ITaggregateStoreReader.Get{TTaggregate}"/> throws.</summary>
///<remarks>For an id the store holds as another class, it keeps that class, for the message of the <see cref="TaggregateNotFoundException"/><br/>
/// that <see cref="Taggregate"/> throws.</remarks>
readonly struct TaggregateLookup<TTaggregate> where TTaggregate : class, ITaggregate
{
   readonly EntityId _id;
   readonly Type? _classTheIdIsHeldAs;

   TaggregateLookup(EntityId id, TTaggregate? taggregate, Type? classTheIdIsHeldAs)
   {
      _id = id;
      TaggregateOrNull = taggregate;
      _classTheIdIsHeldAs = classTheIdIsHeldAs;
   }

   ///<summary>The store holds <paramref name="taggregate"/> as the taggregate <paramref name="id"/>.</summary>
   internal static TaggregateLookup<TTaggregate> Found(EntityId id, TTaggregate taggregate) => new(id, taggregate, null);

   ///<summary>The store holds no taggregate <paramref name="id"/>.</summary>
   internal static TaggregateLookup<TTaggregate> NotHeld(EntityId id) => new(id, null, null);

   ///<summary>The store holds the taggregate <paramref name="id"/> as another class than <typeparamref name="TTaggregate"/>:<br/>
   /// <paramref name="anotherClass"/>, or null when the store can't tell which.</summary>
   internal static TaggregateLookup<TTaggregate> HeldAsAnotherClass(EntityId id, Type? anotherClass) => new(id, null, anotherClass);

   ///<summary>What the store found, when it holds <paramref name="held"/> as the taggregate <paramref name="id"/>, of whatever class, or<br/>
   /// holds none when it is null.</summary>
   internal static TaggregateLookup<TTaggregate> ForTheInstanceHeld(EntityId id, ITaggregate? held) => held switch
   {
      TTaggregate taggregate => Found(id, taggregate),
      null => NotHeld(id),
      _ => HeldAsAnotherClass(id, held.GetType())
   };

   ///<summary>The taggregate found, or null when none was.</summary>
   internal TTaggregate? TaggregateOrNull { get; }

   ///<summary>The taggregate found. Throws a <see cref="TaggregateNotFoundException"/> when none was.</summary>
   internal TTaggregate Taggregate => TaggregateOrNull ?? throw new TaggregateNotFoundException(_id, typeof(TTaggregate), _classTheIdIsHeldAs);

   ///<summary>Whether a taggregate was found, and if so, <paramref name="taggregate"/>.</summary>
   internal bool WasFound([NotNullWhen(true)] out TTaggregate? taggregate)
   {
      taggregate = TaggregateOrNull;
      return taggregate != null;
   }
}
