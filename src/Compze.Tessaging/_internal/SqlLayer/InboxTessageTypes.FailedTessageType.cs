using System.Reflection.Metadata;
using Compze.Contracts;
using Compze.Internals.SystemBX.ReflectionBX;
using Compze.Tessaging._private.SystemBX.ReflectionBX;
using Compze.Tessaging.TessageTypes;
using Compze.TypeIdentifiers;

namespace Compze.Tessaging._internal.SqlLayer;

partial class InboxTessageTypes
{
   ///<summary>The type of a failed tessage. It can be gone from this deployment, and then only its last known name is left.</summary>
   internal sealed class FailedTessageType
   {
      readonly TypeId? _storedType;
      readonly string? _goneTypesLastKnownName;

      internal static FailedTessageType Create(TypeId storedType, TypeId? wrappedType) => new(storedType, wrappedType?.Type ?? DeclaredApplicationType(storedType.Type), goneTypesLastKnownName: null);
      internal static FailedTessageType CreateGone(string lastKnownName) => new(storedType: null, applicationType: null, lastKnownName);
      internal static FailedTessageType CreateWithGoneWrappedType(TypeId storedType, string wrappedTypesLastKnownName) => new(storedType, applicationType: null, wrappedTypesLastKnownName);

      FailedTessageType(TypeId? storedType, Type? applicationType, string? goneTypesLastKnownName)
      {
         _storedType = storedType;
         ApplicationType = applicationType;
         _goneTypesLastKnownName = goneTypesLastKnownName;
      }

      ///<summary>The type the tessage is stored under: for a tevent, that of its publisher wrapper. Only for a type that isn't gone.</summary>
      internal TypeId StoredType => _storedType._assert().NotNull();

      ///<summary>The tessage's own type: for a tevent, that of the tevent in the publisher wrapper. Null when it <see cref="IsGone"/>.</summary>
      internal Type? ApplicationType { get; }

      ///<summary>Whether this deployment lacks the type the tessage is stored under, or that of the tevent in it. Nothing can<br/>
      /// deserialize the tessage then, so nothing can handle it.</summary>
      internal bool IsGone => _goneTypesLastKnownName != null;

      ///<summary>The full name of the type that is gone, in the form of <see cref="Name"/>. Only for a type that <see cref="IsGone"/>.</summary>
      internal string GoneTypeName => TypeName.Parse(_goneTypesLastKnownName._assert().NotNull(), new TypeNameParseOptions { MaxNodes = int.MaxValue }).GetFullNameCompilable();

      ///<summary>The full name of the type the tessage is stored under, in one form whether or not the type is gone.</summary>
      internal string Name => _storedType?.Type.GetFullNameCompilable() ?? GoneTypeName;

      ///<summary>Whether the inbox can handle the tessage again. It can't while the type <see cref="IsGone"/>. A nontransactional tommand<br/>
      /// is never handled again: its terminal failure has already committed its outcome.</summary>
      internal bool CanBeRetried => !IsGone && !IsNonTransactionalTommand;

      bool IsNonTransactionalTommand => typeof(IAtLeastOnceTommand).IsAssignableFrom(StoredType.Type) && !typeof(IExactlyOnceTommand).IsAssignableFrom(StoredType.Type);

      static Type DeclaredApplicationType(Type storedType) =>
         storedType.GetInterfaces().FirstOrDefault(it => it.IsGenericType && it.GetGenericTypeDefinition() == typeof(IPublisherTevent<>))?.GenericTypeArguments[0] ?? storedType;
   }
}
