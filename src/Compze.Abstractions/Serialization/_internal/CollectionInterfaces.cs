namespace Compze.Abstractions.Serialization._internal;

///<summary>What Compze's serializers read back a collection declared as one of the BCL's collection interfaces as, when it was written with<br/>
/// no <c>$type</c>: a <see cref="List{T}"/>, a <see cref="HashSet{T}"/> or a <see cref="Dictionary{TKey,TValue}"/>. A collection of exactly<br/>
/// that type is written with no <c>$type</c>, since it is what is read back; any other gets its <c>$type</c>, and is read back as itself.</summary>
static class CollectionInterfaces
{
   static readonly HashSet<Type> ReadBackAsAList = [typeof(IEnumerable<>), typeof(ICollection<>), typeof(IList<>), typeof(IReadOnlyCollection<>), typeof(IReadOnlyList<>)];
   static readonly HashSet<Type> ReadBackAsASet = [typeof(ISet<>), typeof(IReadOnlySet<>)];
   static readonly HashSet<Type> ReadBackAsADictionary = [typeof(IDictionary<,>), typeof(IReadOnlyDictionary<,>)];

   ///<summary>The type a value declared as <paramref name="declaredType"/> is read back as, when it was written with no <c>$type</c>, or null<br/>
   /// if <paramref name="declaredType"/> is none of the BCL's generic collection interfaces.</summary>
   internal static Type? TheTypeReadBackAs(Type declaredType)
   {
      if(declaredType is not { IsInterface: true, IsConstructedGenericType: true }) return null;
      var definition = declaredType.GetGenericTypeDefinition();
      var arguments = declaredType.GetGenericArguments();
      return ReadBackAsAList.Contains(definition) ? typeof(List<>).MakeGenericType(arguments)
           : ReadBackAsASet.Contains(definition) ? typeof(HashSet<>).MakeGenericType(arguments)
           : ReadBackAsADictionary.Contains(definition) ? typeof(Dictionary<,>).MakeGenericType(arguments)
           : null;
   }
}
