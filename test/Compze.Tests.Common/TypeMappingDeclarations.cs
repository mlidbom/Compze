using Compze.TypeIdentifiers;

[assembly: AssemblyTypeMapper(typeof(Compze.Tests.Common.AssemblyTypeMapper))]

namespace Compze.Tests.Common;

#pragma warning disable CA1812 // Instantiated via reflection through the [assembly: AssemblyTypeMapper(typeof(...))] attribute.
class AssemblyTypeMapper : IAssemblyTypeMapper
{
   public void Map(IAssemblyTypeMappingRegistrar map)
   {
      map.Map<CQRS.TeventRefactoring.Migrations.ITestTaggregateTevent>("11e69911-38c6-4dd9-9798-0ac8014e52fe")
         .Map<CQRS.TeventRefactoring.Migrations.ITestTaggregateTevent.Created>("5f9f73ca-c2a6-4768-82db-be6048c26a81")
         .Map<CQRS.TeventRefactoring.Migrations.ITestTaggregateTevent.Created.Ec1>("01489295-968c-4b1c-9cee-41b88f40f31d")
         .Map<CQRS.TeventRefactoring.Migrations.ITestTaggregateTevent.Created.Ec2>("f573f3d0-6eaa-4830-82f5-a0cce29660e9")
         .Map<CQRS.TeventRefactoring.Migrations.ITestTaggregateTevent.Created.Ec3>("b97eec64-c5ab-4337-b149-548415a366ab")
         .Map<CQRS.TeventRefactoring.Migrations.ITestTaggregateTevent.E1>("2271f1a6-6cfa-41f6-9fb7-c503ae6d5118")
         .Map<CQRS.TeventRefactoring.Migrations.ITestTaggregateTevent.E2>("da68d980-f307-42e9-b298-2d45e4ad5d6a")
         .Map<CQRS.TeventRefactoring.Migrations.ITestTaggregateTevent.E3>("e344f768-7510-47bf-b6bf-3010ae7d0757")
         .Map<CQRS.TeventRefactoring.Migrations.ITestTaggregateTevent.E4>("5fa933ab-a739-45e6-89a9-49f6724935a2")
         .Map<CQRS.TeventRefactoring.Migrations.ITestTaggregateTevent.E5>("357cd79a-512c-4bba-970e-ab1eecf90ffa")
         .Map<CQRS.TeventRefactoring.Migrations.ITestTaggregateTevent.E6>("9c058ff3-6479-40d5-b0aa-2dd4bd91d53d")
         .Map<CQRS.TeventRefactoring.Migrations.ITestTaggregateTevent.E7>("2adb1089-15f7-4485-b153-f98178363b6b")
         .Map<CQRS.TeventRefactoring.Migrations.ITestTaggregateTevent.E8>("2216763a-8db5-4bb2-ad36-a5ea8b99fa21")
         .Map<CQRS.TeventRefactoring.Migrations.ITestTaggregateTevent.E9>("b2861336-20fd-4e90-8d0a-b46f9fc739c8")
         .Map<CQRS.TeventRefactoring.Migrations.ITestTaggregateTevent.Ef>("d2268298-6708-4fb1-aa77-f90483f0be0c")
         .Map<CQRS.TeventRefactoring.Migrations.TestTaggregate>("858998a5-20d9-474a-9ec9-595d60cf2a3f")
         .Map<CQRS.TeventRefactoring.Migrations.TestTaggregateTevent>("e97aa97c-3761-404f-a8b4-6689e22c9aa3")
         .MapOpenGeneric(typeof(CQRS.TeventRefactoring.Migrations.TestTaggregateTevent<>), "992abea6-3186-4280-a6af-e8f36a7f259c")
         .Map<CQRS.TeventRefactoring.Migrations.Tevents.E1>("e5e9e630-3b2c-4323-9bf2-a4d2270157aa")
         .Map<CQRS.TeventRefactoring.Migrations.Tevents.E2>("32eb31d6-e61a-41ae-8f4c-4ca275c056a6")
         .Map<CQRS.TeventRefactoring.Migrations.Tevents.E3>("fd649708-a138-4d22-abb2-15c3c38e1af4")
         .Map<CQRS.TeventRefactoring.Migrations.Tevents.E4>("bf452ac4-a6ec-417b-adb7-b6760aca1f91")
         .Map<CQRS.TeventRefactoring.Migrations.Tevents.E5>("d95c69d5-ca1a-47ba-920c-fbdc3ee673bf")
         .Map<CQRS.TeventRefactoring.Migrations.Tevents.E6>("862f902c-5e2c-4fa7-bba3-1b5853e6dbf9")
         .Map<CQRS.TeventRefactoring.Migrations.Tevents.E7>("f6ea065a-8ea5-4ef4-8d27-cf8b427d5be7")
         .Map<CQRS.TeventRefactoring.Migrations.Tevents.E8>("4df3c2de-a77f-4e3e-9c33-7bc213213bf4")
         .Map<CQRS.TeventRefactoring.Migrations.Tevents.E9>("5467fe0f-0c6f-4ca6-b0f7-3e5a154704d4")
         .Map<CQRS.TeventRefactoring.Migrations.Tevents.Ec1>("2d1f06a3-2a0b-42c3-8105-226bfd8f1bd8")
         .Map<CQRS.TeventRefactoring.Migrations.Tevents.Ec2>("a87101d3-38a0-4c2d-b50d-e28adf9f4ddd")
         .Map<CQRS.TeventRefactoring.Migrations.Tevents.Ec3>("361c1132-caa7-4261-909c-d16a02dfb153")
         .Map<CQRS.TeventRefactoring.Migrations.Tevents.EcAbstract>("41ac6559-69b3-4868-abf3-64b2c2f14151")
         .Map<CQRS.TeventRefactoring.Migrations.Tevents.Ef>("437c3500-ece7-46bf-bc58-3b3fcd8cac1b")
         .Map<Sql.DocumentDb.Dog>("9cdd62b2-e7e6-4443-a5ce-900a610ef8e3")
         .Map<Sql.DocumentDb.Email>("b0c1d2e3-f4a5-6789-0abc-def012345678")
         .Map<Sql.DocumentDb.Person>("95204c89-46f6-4dac-af3e-957fb547cc3a")
         .Map<Sql.DocumentDb.User>("d40010d2-912a-4496-b7c8-2b1cec7297d2")
         .Map<Sql.DocumentDb.UserSet>("A4F4E620-1889-4C0C-90F1-772B16C65075")
         .Map<Serialization.IDiscount>("3e445905-58a0-49d7-aeb8-20530c4bfcd8")
         .Map<Serialization.PercentOff>("4e4ae61e-79aa-4cee-96c8-81958d916b00");
   }
}
