using Compze.TypeIdentifiers;

[assembly: AssemblyTypeMapper(typeof(Compze.TypeIdentifiers.Specifications.EndToEndTestMappings))]

namespace Compze.TypeIdentifiers.Specifications;

// Test types — same assembly as the test project, so assembly-scoped mapping declarations accept them.
public class RegistrationTestEntity;
// ReSharper disable once UnusedTypeParameter Empty marker type, generic only so the specs can exercise generic-type handling via typeof(); the parameter is intentionally unused.
public class RegistrationTestGeneric<T>;

public class EndToEndTestMappings : IAssemblyTypeMapper
{
   ///<summary>The GUID of a type that no longer exists, which <see cref="RegistrationTestEntity"/> took the place of.</summary>
   public const string RetiredTypeId = "7d3f2a91-4c5b-4e8d-a6f0-1b2c3d4e5f60";
   ///<summary>The GUID <see cref="RegistrationTestEntity"/> is mapped to.</summary>
   public const string RegistrationTestEntityId = "e4a8c9f2-7b3d-4f1a-9c6e-2d8b5a0f3e7c";

   public void Map(IAssemblyTypeMappingRegistrar registrar) =>
      registrar
        .Map<RegistrationTestEntity>(RegistrationTestEntityId)
        .MapOpenGeneric(typeof(RegistrationTestGeneric<>), "a1b2c3d4-e5f6-7890-abcd-ef1234567890")
        .ReadRetiredTypeAs<RegistrationTestEntity>(RetiredTypeId);
}
