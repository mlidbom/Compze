using System.Collections.Concurrent;
using Compze.Contracts;

namespace Compze.Internals.SystemBX.ReflectionBX;

/// <summary>A collection of extensions to work with <see cref="Type"/></summary>
public static partial class TypeBX
{
   internal static string FullNameNotNull(this Type @this) => @this.FullName._assert().NotNull();

   ///<returns>true if <paramref name="me"/> implements the interface: <typeparamref name="TImplemented"/>. By definition true if <paramref name="me"/> == <typeparamref name="TImplemented"/>.</returns>
   public static bool Implements<TImplemented>(this Type me)
   {
      Argument.NotNull(me);
      Argument.Assert(typeof(TImplemented).IsInterface);

      return typeof(TImplemented).IsAssignableFrom(me);
   }

   ///<returns>true if <paramref name="me"/> implements the interface: <paramref name="implemented"/>. By definition true if <paramref name="me"/> == <paramref name="implemented"/>.</returns>
   public static bool Implements(this Type me, Type implemented) => Argument.NotNull2(me, implemented).Assert(implemented.IsInterface).__(() =>
   {
      if(me == implemented) { return true; }

      if(me is { IsInterface: true, IsGenericType: true } && me.GetGenericTypeDefinition() == implemented)
      {
         return true;
      }

      if(implemented.IsGenericTypeDefinition)
      {
         return me.ImplementsGenericInterface(implemented);
      }

      return me.GetInterfaces().Contains(implemented);
   });

   static IEnumerable<Type> ListGenericInterfaces(this Type @this, Type genericInterface)
   {
      return @this.ListGenericInterfaces()
                  .Where(it => it.GetGenericTypeDefinition() == genericInterface);
   }

   static readonly ConcurrentDictionary<Type, List<Type>> GenericInterfacesByType = new();

   static IEnumerable<Type> ListGenericInterfaces(this Type @this) =>
      GenericInterfacesByType.GetOrAdd(@this, it => it.GetInterfaces().Where(it2 => it2.IsGenericType).ToList());

   public static bool ImplementsGenericInterface(this Type @this, Type implementedGenericInterface) =>
      @this.ListGenericInterfaces(implementedGenericInterface).Any();

   public static IEnumerable<Type> ClassInheritanceChain(this Type me)
   {
      var current = me;
      while(current != null)
      {
         yield return current;
         current = current.BaseType;
      }
   }

   public static bool Is<TOther>(this Type @this) => typeof(TOther).IsAssignableFrom(@this);

   public static string GetFullNameCompilable(this Type @this)
   {
      if(@this.IsGenericTypeDefinition)
      {
         var baseName = @this.FullName!.ReplaceOrdinal("+", ".");
         var arity = @this.GetGenericArguments().Length;
         var commas = new string(',', arity - 1);
         return baseName.ReplaceOrdinal($"`{arity}", $"<{commas}>");
      }

      //refactor: Compze.Tessaging's TypeNameBX.GetFullNameCompilable writes the name of a type that is gone by the same rules, and the two
      //   must always agree. TypeNameBX belongs beside this class.
      if(@this.IsArray)
      {
         var elementType = @this;
         var ranks = "";
         while(elementType.IsArray)
         {
            ranks += $"[{new string(',', elementType.GetArrayRank() - 1)}]";
            elementType = elementType.GetElementType()!;
         }

         return $"{elementType.GetFullNameCompilable()}{ranks}";
      }

      if(!@this.IsConstructedGenericType) return @this.FullName!.ReplaceOrdinal("+", ".");

      var typeArguments = @this.GenericTypeArguments;
      var genericDefinitionFullName = @this.GetGenericTypeDefinition().FullName!.ReplaceOrdinal("+", ".");
      var genericTypeName = genericDefinitionFullName.ReplaceOrdinal($"`{typeArguments.Length}", "");

      var name = $"{genericTypeName}<{typeArguments.Select(type => type.GetFullNameCompilable()).Join(",")}>";

      return name;
   }

   public static bool IsAssignableToOrFrom(this Type @this, Type other) => @this.IsAssignableFrom(other) || @this.IsAssignableTo(other);
}
