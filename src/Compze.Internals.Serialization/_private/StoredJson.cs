using Compze.TypeIdentifiers;

namespace Compze.Internals.Serialization._private;

sealed class StoredJson : IStoredJson
{
   readonly LossesOfAReadBack _losses;
   readonly MembersOfStoredJson _members;

   internal StoredJson(ITypeMap typeMap, Func<Type, bool> isAnAbsenceOfAValue)
   {
      var types = new TypesInStoredJson(typeMap);
      _losses = new LossesOfAReadBack(types);
      _members = new MembersOfStoredJson(types, isAnAbsenceOfAValue);
   }

   public IReadOnlyList<string> WhatTheRewriteLost(Type type, string stored, string rewritten) => _losses.Between(type, stored, rewritten);

   public IReadOnlyList<StoredMember> MembersIn(Type type, string json) => _members.In(type, json);
}
