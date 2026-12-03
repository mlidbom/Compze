namespace Compze.TypeIdentifiers.Interning._private;

///<summary>Assigns database ids and links spellings while one <see cref="IInternerWriteSession"/> holds the write lock.</summary>
sealed class InternedTypeWriter(IInternerWriteSession session, ITypeMap typeMap)
{
   readonly IInternerWriteSession _session = session;
   readonly ITypeMap _typeMap = typeMap;
   InternerSnapshot? _snapshot;

   internal int GetOrInternId(TypeId typeId) =>
      FindOrLinkCurrentSpelling(typeId) ?? _session.InsertType(TypeNameNormalization.NameOf(typeId.Type), typeId.CanonicalString);

   /// <summary>Links the current spelling to the id of a spelling this deployment can resolve. A new id can be
   /// assigned only after checking all stored spellings on the connection holding the write lock.</summary>
   internal int? FindOrLinkCurrentSpelling(TypeId typeId)
   {
      if(_session.FindBySpelling(typeId.CanonicalString) is {} alreadyLinked) return alreadyLinked;

      _snapshot ??= _session.LoadAll();
      var identities = _snapshot.IdentitiesOf(typeId, _typeMap, underWriteLock: true);
      var original = InternerSnapshot.ResolvedIdentity.ForWriting(identities);
      if(original == null) return null;
      var id = original.Id;

      _session.AddSpelling(id, typeId.CanonicalString);
      RecordNameIfChanged(id, TypeNameNormalization.NameOf(typeId.Type));
      return id;
   }

   internal void RecordNameIfChanged(int id, string name)
   {
      if(_session.CurrentNameOf(id) != name) _session.RecordName(id, name);
   }
}
