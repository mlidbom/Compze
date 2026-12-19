using Compze.Abstractions;
using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.Must;
using Compze.Tests.Infrastructure;
using Compze.Tests.Infrastructure.Matrix;
using Compze.Teventive.Taggregates.BaseClasses;
using Compze.Teventive.Taggregates.Tevents;
using Compze.Teventive.Taggregates.Tevents._internal;
using Compze.Teventive.TeventStore._internal;
using Compze.TypeIdentifiers.DependencyInjection;
using Compze.xUnitBDD;

namespace Compze.Teventive.TeventStore.InternalSpecifications;

///<summary>The tevent store keeps what <see cref="TaggregateTevent"/> and <see cref="TaggregateTeventWithIdentity"/> declare, such as the<br/>
/// taggregate's id and version and the time stamp, in columns of its own: its serializer writes only what the tevent's own class declares.</summary>
public class TeventStoreSerializerSpecification : UniversalTestBase
{
   readonly IDependencyInjectionContainer _container;
   readonly TeventStoreSerializer _serializer;

   readonly TestTevent _teventWithEveryValueSet = new(test1: "Test1",
                                                      test2: "Test2",
                                                      taggregateId: EntityId.New(),
                                                      taggregateVersion: 2,
                                                      utcTimeStamp: DateTimeOffset.UtcNow + TimeSpan.FromMinutes(1));

   readonly TestTevent _teventWithOnlyItsOwnValuesSet = new("Test1", "Test2");

   readonly string _writtenWithEveryValueSet;
   readonly string _writtenWithOnlyItsOwnValuesSet;

   public TeventStoreSerializerSpecification()
   {
      var builder = DIContainer.Microsoft.CreateTestingContainerBuilder();
      TeventStoreSerializer.RegisterWith(builder.Registrar).RequireMappedTypesFromAssemblyContaining<TestTevent>();
#pragma warning disable CA2000 // We are disposing this disposable in DisposeInternal
      _container = builder.Build();
#pragma warning restore CA2000
      _serializer = _container.RootResolver.Resolve<TeventStoreSerializer>();

      ((IMutableTaggregateTevent)_teventWithOnlyItsOwnValuesSet).SetUtcTimeStampInternal(DateTimeOffset.MinValue);
      _writtenWithEveryValueSet = _serializer.Serialize(new TaggregateTevent<TestTevent>(_teventWithEveryValueSet));
      _writtenWithOnlyItsOwnValuesSet = _serializer.Serialize(new TaggregateTevent<TestTevent>(_teventWithOnlyItsOwnValuesSet));
   }

   [XF] public void it_writes_only_the_members_the_tevents_own_class_declares() =>
      _writtenWithEveryValueSet.Must().Be("""
                                          {
                                            "Tevent": {
                                              "Test1": "Test1",
                                              "Test2": "Test2"
                                            }
                                          }
                                          """);

   [XF] public void a_tevent_with_only_its_own_members_set_is_written_the_same() => _writtenWithEveryValueSet.Must().Be(_writtenWithOnlyItsOwnValuesSet);

   [XF] public void what_it_reads_back_holds_the_members_the_tevents_own_class_declares() =>
      ((TestTevent)_serializer.Deserialize(typeof(TaggregateTevent<TestTevent>), _writtenWithEveryValueSet).Tevent)
        .Must(serialization: it => it.ExcludeMember(tevent => tevent.UtcTimeStamp) //The tevent store stores the time stamp apart from the tevent.
                                     .ExcludeMember(tevent => tevent.Id))
        .DeepEqual(_teventWithOnlyItsOwnValuesSet);

   protected override void DisposeInternal() => _container.Dispose();

   public class TestTevent : TaggregateTeventWithIdentity
   {
      [System.Text.Json.Serialization.JsonConstructor] public TestTevent(string test1, string test2)
      {
         Test1 = test1;
         Test2 = test2;
      }

      public TestTevent(
         string test1,
         string test2,
         int taggregateVersion,
         EntityId taggregateId,
         DateTimeOffset utcTimeStamp) : base(taggregateId)
      {
         Test1 = test1;
         Test2 = test2;

         ((IMutableTaggregateTevent)this).SetTaggregateVersionInternal(taggregateVersion);
         ((IMutableTaggregateTevent)this).SetUtcTimeStampInternal(utcTimeStamp);
      }

      public string Test1 { get; }

      public string Test2 { get; }
   }
}
