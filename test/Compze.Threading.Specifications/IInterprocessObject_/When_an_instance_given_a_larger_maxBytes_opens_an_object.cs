using Compze.Must;
using Compze.Tests.Infrastructure;
using Compze.Threading.Interprocess.ResourceAccess;
using Compze.Threading.Specifications.IInterprocessObject_.TestInfrastructure;
using JetBrains.Annotations;
using Xunit;
using static Compze.Must.MustActions;

namespace Compze.Threading.Specifications.IInterprocessObject_;

///<summary>An object that instances given a smaller maxBytes created and updated, which an instance given a larger maxBytes then opens and<br/>
/// updates with a value larger than the smaller maxBytes, while an instance given the smaller one still has it open.</summary>
public abstract class When_an_instance_given_a_larger_maxBytes_opens_an_object : UniversalTestBase
{
   const int SmallerMaxBytes = 1024;
   const int LargerMaxBytes = 16 * 1024;
   static readonly string ANameLargerThanTheSmallerMaxBytes = new('x', 4 * SmallerMaxBytes);
   readonly DirectoryInfo _directory = Directory.CreateTempSubdirectory();
   readonly List<IDisposable> _instances = [];
   readonly IInterprocessObject<SharedObject> _givenTheSmallerMaxBytes;
   readonly string _nameTheLastUpdateWrote;
   readonly string _nameTheInstanceGivenTheLargerMaxBytesReadFirst;

   protected When_an_instance_given_a_larger_maxBytes_opens_an_object(int updatesThroughAnInstanceGivenTheSmallerMaxBytes)
   {
      _givenTheSmallerMaxBytes = Opened(SmallerMaxBytes);
      _nameTheLastUpdateWrote = _givenTheSmallerMaxBytes.Read(it => it.Name);
      for(var update = 1; update <= updatesThroughAnInstanceGivenTheSmallerMaxBytes; update++)
         _nameTheLastUpdateWrote = _givenTheSmallerMaxBytes.Update(it => it.Name = $"Update {update}");

      var givenTheLargerMaxBytes = Opened(LargerMaxBytes);
      _nameTheInstanceGivenTheLargerMaxBytesReadFirst = givenTheLargerMaxBytes.Read(it => it.Name);
      givenTheLargerMaxBytes.Update(it => it.Name = ANameLargerThanTheSmallerMaxBytes);
   }

   protected override void DisposeInternal()
   {
      _instances.ForEach(it => it.Dispose());
      _directory.Delete(recursive: true);
   }

   IInterprocessObject<SharedObject> Opened(int maxBytes)
   {
      var opened = InterprocessObjectIn.Open(_directory.Name, new SharedObjectSerializer(), () => new SharedObject(), maxBytes, _directory);
      _instances.Add(opened);
      return opened;
   }

   [Fact] public void the_instance_given_the_larger_maxBytes_first_reads_the_value_the_last_update_wrote() =>
      _nameTheInstanceGivenTheLargerMaxBytesReadFirst.Must().Be(_nameTheLastUpdateWrote);

   [Fact] public void the_instance_given_the_smaller_maxBytes_reads_the_value_larger_than_its_maxBytes() =>
      _givenTheSmallerMaxBytes.Read(it => it.Name, TestContext.Current.CancellationToken).Must().Be(ANameLargerThanTheSmallerMaxBytes);

   [Fact] public void a_new_instance_given_the_smaller_maxBytes_reads_the_value_larger_than_its_maxBytes() =>
      Opened(SmallerMaxBytes).Read(it => it.Name, TestContext.Current.CancellationToken).Must().Be(ANameLargerThanTheSmallerMaxBytes);

   [Fact] public void the_instance_given_the_smaller_maxBytes_cannot_write_a_value_larger_than_its_maxBytes() =>
      Invoking(() => _givenTheSmallerMaxBytes.Update(it => it.Name += "y")).Must().Throw<InvalidOperationException>();

   [UsedImplicitly] public class after_no_updates : When_an_instance_given_a_larger_maxBytes_opens_an_object
   {
      public after_no_updates() : base(updatesThroughAnInstanceGivenTheSmallerMaxBytes: 0) {}
   }

   [UsedImplicitly] public class after_one_update_through_an_instance_given_the_smaller_maxBytes : When_an_instance_given_a_larger_maxBytes_opens_an_object
   {
      public after_one_update_through_an_instance_given_the_smaller_maxBytes() : base(updatesThroughAnInstanceGivenTheSmallerMaxBytes: 1) {}
   }

   [UsedImplicitly] public class after_two_updates_through_an_instance_given_the_smaller_maxBytes : When_an_instance_given_a_larger_maxBytes_opens_an_object
   {
      public after_two_updates_through_an_instance_given_the_smaller_maxBytes() : base(updatesThroughAnInstanceGivenTheSmallerMaxBytes: 2) {}
   }
}
