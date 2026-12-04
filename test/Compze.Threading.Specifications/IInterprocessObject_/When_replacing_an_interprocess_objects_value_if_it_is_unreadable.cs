using Compze.Threading.Specifications.TestInfrastructure;
using System.Diagnostics;
using System.Text;
using Compze.Must;
using Compze.Tests.Infrastructure;
using Compze.Threading.Exceptions;
using Compze.Threading.Interprocess.ResourceAccess;
using Compze.Threading.ResourceAccess;
using Compze.Threading.Specifications.IInterprocessObject_.TestInfrastructure;
using Xunit;
using static Compze.Must.MustActions;

namespace Compze.Threading.Specifications.IInterprocessObject_;

public class When_replacing_an_interprocess_objects_value_if_it_is_unreadable : UniversalTestBase
{
   const int MaxBytes = 4096;
   readonly DirectoryInfo _directory = Directory.CreateTempSubdirectory();
   readonly List<IDisposable> _instances = [];

   protected override void DisposeInternal()
   {
      _instances.ForEach(it => it.Dispose());
      _directory.Delete(recursive: true);
   }

   /// <summary>An instance of the object, as each process that shares it opens one of its own, which keeps it as JSON.</summary>
   IInterprocessObject<SharedObject> AnInstance() => Opened(new SharedObjectSerializer());

   /// <summary>An instance of the object as a build that keeps it in <see cref="AnotherForm"/> opens it.</summary>
   IInterprocessObject<SharedObject> AnInstanceOfABuildThatKeepsAnotherForm() => Opened(new AnotherForm());

   IInterprocessObject<SharedObject> Opened(IInterprocessObjectSerializer<SharedObject> serializer)
   {
      var opened = InterprocessObjectInScope.Open(MutexScopeMatrixAttribute.Current, _directory.Name, serializer, () => new SharedObject(), MaxBytes, _directory);
      _instances.Add(opened);
      return opened;
   }

   string[] FilesInTheDirectory() => [.. _directory.GetFiles().Select(it => it.FullName).Order()];

   public class and_its_content_can_be_read : When_replacing_an_interprocess_objects_value_if_it_is_unreadable
   {
      readonly string[] _filesBefore;
      readonly string? _keptIn;

      public and_its_content_can_be_read()
      {
         var replacer = AnInstance();
         replacer.Update(it => it.Name = "Previous");
         _filesBefore = FilesInTheDirectory();
         _keptIn = replacer.ReplaceIfUnreadable(new SharedObject { Name = "Replacement" });
      }

      [MutexScopeMatrix] public void it_returns_null_as_it_writes_nothing() => _keptIn.Must().BeNull();
      [MutexScopeMatrix] public void no_file_is_added_to_the_directory() => FilesInTheDirectory().Must().SequenceEqual(_filesBefore);
      [MutexScopeMatrix] public void another_instance_reads_the_value_the_content_held() => AnInstance().Read(it => it.Name).Must().Be("Previous");
   }

   public class and_a_build_that_keeps_another_form_wrote_its_content : When_replacing_an_interprocess_objects_value_if_it_is_unreadable
   {
      readonly IInterprocessObject<SharedObject> _ofTheOtherBuild;
      readonly IInterprocessObject<SharedObject> _replacer;
      readonly InterprocessObjectDeserializationException _readFailure;
      readonly byte[] _bytesOfTheFileTheReadFailureNames;

      public and_a_build_that_keeps_another_form_wrote_its_content()
      {
         _ofTheOtherBuild = AnInstanceOfABuildThatKeepsAnotherForm();
         _ofTheOtherBuild.Update(it => it.Name = "Of the other build");
         _replacer = AnInstance();
         _readFailure = Invoking(() => _replacer.Read(it => it.Name)).Must().Throw<InterprocessObjectDeserializationException>().Which;
         _bytesOfTheFileTheReadFailureNames = File.ReadAllBytes(_readFailure.FilePath);
      }

      [MutexScopeMatrix] public void the_read_failure_names_a_file_in_the_objects_directory() => Path.GetDirectoryName(_readFailure.FilePath).Must().Be(_directory.FullName);

      public class and_an_instance_replaces_it : and_a_build_that_keeps_another_form_wrote_its_content
      {
         readonly string? _keptIn;

         public and_an_instance_replaces_it() => _keptIn = _replacer.ReplaceIfUnreadable(new SharedObject { Name = "Replacement" });

         [MutexScopeMatrix] public void it_returns_the_path_of_a_new_file_in_the_objects_directory() => Path.GetDirectoryName(_keptIn).Must().Be(_directory.FullName);
         [MutexScopeMatrix] public void that_file_holds_the_bytes_of_the_file_the_read_failure_named() => File.ReadAllBytes(_keptIn!).Must().SequenceEqual(_bytesOfTheFileTheReadFailureNames);
         [MutexScopeMatrix] public void the_replacing_instance_reads_the_replacement() => _replacer.Read(it => it.Name).Must().Be("Replacement");
         [MutexScopeMatrix] public void another_instance_reads_the_replacement() => AnInstance().Read(it => it.Name).Must().Be("Replacement");

         public class and_the_other_build_and_then_the_instance_replace_it_again : and_an_instance_replaces_it
         {
            readonly string? _keptByTheOtherBuild;
            readonly byte[] _bytesTheOtherBuildKept;
            readonly byte[] _bytesOfTheOtherBuildsReplacement;
            readonly string? _keptTheSecondTime;

            public and_the_other_build_and_then_the_instance_replace_it_again()
            {
               _keptByTheOtherBuild = _ofTheOtherBuild.ReplaceIfUnreadable(new SharedObject { Name = "Of the other build again" });
               _bytesTheOtherBuildKept = File.ReadAllBytes(_keptByTheOtherBuild!);
               _bytesOfTheOtherBuildsReplacement = File.ReadAllBytes(_readFailure.FilePath);
               _keptTheSecondTime = _replacer.ReplaceIfUnreadable(new SharedObject { Name = "Replacement again" });
            }

            [MutexScopeMatrix] public void each_replacement_kept_a_file_of_its_own() => new[] { _keptIn, _keptByTheOtherBuild, _keptTheSecondTime }.Distinct().Must().HaveCount(3);
            [MutexScopeMatrix] public void the_first_kept_file_still_holds_what_it_kept() => File.ReadAllBytes(_keptIn!).Must().SequenceEqual(_bytesOfTheFileTheReadFailureNames);
            [MutexScopeMatrix] public void the_other_builds_kept_file_still_holds_what_it_kept() => File.ReadAllBytes(_keptByTheOtherBuild!).Must().SequenceEqual(_bytesTheOtherBuildKept);
            [MutexScopeMatrix] public void the_last_kept_file_holds_the_other_builds_replacement() => File.ReadAllBytes(_keptTheSecondTime!).Must().SequenceEqual(_bytesOfTheOtherBuildsReplacement);
            [MutexScopeMatrix] public void another_instance_reads_the_last_replacement() => AnInstance().Read(it => it.Name).Must().Be("Replacement again");
         }
      }

      public class and_an_instance_fails_to_replace_it_with_a_value_larger_than_the_object_holds : and_a_build_that_keeps_another_form_wrote_its_content
      {
         readonly string[] _filesBefore;

         public and_an_instance_fails_to_replace_it_with_a_value_larger_than_the_object_holds()
         {
            _filesBefore = FilesInTheDirectory();
            Invoking(() => _replacer.ReplaceIfUnreadable(new SharedObject { Name = new string('x', MaxBytes) })).Must().Throw<InvalidOperationException>();
         }

         [MutexScopeMatrix] public void no_file_is_added_to_the_directory() => FilesInTheDirectory().Must().SequenceEqual(_filesBefore);
         [MutexScopeMatrix] public void the_other_build_reads_what_it_wrote() => _ofTheOtherBuild.Read(it => it.Name).Must().Be("Of the other build");
      }

      public class and_another_instance_fails_to_read_it_too : and_a_build_that_keeps_another_form_wrote_its_content
      {
         readonly IInterprocessObject<SharedObject> _secondToFail;

         public and_another_instance_fails_to_read_it_too()
         {
            _secondToFail = AnInstance();
            Invoking(() => _secondToFail.Read(it => it.Name)).Must().Throw<InterprocessObjectDeserializationException>();
         }

         public class and_each_replaces_it_in_the_order_they_failed : and_another_instance_fails_to_read_it_too
         {
            readonly string[] _filesBefore;
            readonly string? _keptByTheFirst;
            readonly string? _keptByTheSecond;

            public and_each_replaces_it_in_the_order_they_failed()
            {
               _filesBefore = FilesInTheDirectory();
               _keptByTheFirst = _replacer.ReplaceIfUnreadable(new SharedObject { Name = "Of the first" });
               _keptByTheSecond = _secondToFail.ReplaceIfUnreadable(new SharedObject { Name = "Of the second" });
            }

            [MutexScopeMatrix] public void the_first_returns_the_path_of_a_file_that_holds_the_bytes_the_reads_failed_on() => File.ReadAllBytes(_keptByTheFirst!).Must().SequenceEqual(_bytesOfTheFileTheReadFailureNames);
            [MutexScopeMatrix] public void the_second_returns_null_as_it_writes_nothing() => _keptByTheSecond.Must().BeNull();
            [MutexScopeMatrix] public void the_file_the_first_returned_is_the_only_file_added_to_the_directory() => FilesInTheDirectory().Must().SequenceEqual(_filesBefore.Append(_keptByTheFirst!).Order());
            [MutexScopeMatrix] public void the_second_reads_the_value_the_first_wrote() => _secondToFail.Read(it => it.Name).Must().Be("Of the first");
            [MutexScopeMatrix] public void another_instance_reads_the_value_the_first_wrote() => AnInstance().Read(it => it.Name).Must().Be("Of the first");
         }
      }
   }

   public class and_it_has_been_deleted : When_replacing_an_interprocess_objects_value_if_it_is_unreadable
   {
      readonly string[] _filesBefore;
      readonly string? _keptIn;

      public and_it_has_been_deleted()
      {
         var replacer = AnInstance();
         replacer.Update(it => it.Name = "Previous");
         replacer.Delete();
         _filesBefore = FilesInTheDirectory();
         _keptIn = replacer.ReplaceIfUnreadable(new SharedObject { Name = "Replacement" });
      }

      [MutexScopeMatrix] public void it_returns_null_as_it_writes_nothing() => _keptIn.Must().BeNull();
      [MutexScopeMatrix] public void no_file_is_added_to_the_directory() => FilesInTheDirectory().Must().SequenceEqual(_filesBefore);
      [MutexScopeMatrix] public void an_instance_opened_afterwards_creates_it_again_with_its_default_value() => AnInstance().Read(it => it.Name).Must().Be("Default");
   }

   public class and_an_instance_on_another_thread_holds_the_objects_mutex : When_replacing_an_interprocess_objects_value_if_it_is_unreadable
   {
      readonly IInterprocessObject<SharedObject> _replacer;
      readonly IAwaitableThreadShared<HoldersProgress> _holdersProgress = IAwaitableThreadShared.New(new HoldersProgress());

      public and_an_instance_on_another_thread_holds_the_objects_mutex()
      {
         var holder = AnInstance();
         _replacer = AnInstance();
         _replacer.Update(it => it.Name = "Previous");
         _ = Task.Run(() =>
         {
            using(holder.Mutex.TakeUpdateLock())
            {
               _holdersProgress.Update(it => it.Holds = true);
               _holdersProgress.Await(it => it.MayLetGo);
            }
            _holdersProgress.Update(it => it.HasLetGo = true);
         });
         _holdersProgress.Await(it => it.Holds);
      }

      protected override void DisposeInternal()
      {
         _holdersProgress.Update(it => it.MayLetGo = true);
         _holdersProgress.Await(it => it.HasLetGo);
         base.DisposeInternal();
      }

      [MutexScopeMatrix] public void a_replacement_given_a_short_lock_timeout_throws_a_TakeLockTimeoutException_once_that_timeout_expires()
      {
         var replacing = Stopwatch.StartNew();
         Invoking(() => _replacer.ReplaceIfUnreadable(new SharedObject { Name = "Replacement" }, timeout: LockTimeout.Milliseconds(50))).Must().Throw<TakeLockTimeoutException>();
         replacing.Elapsed.Must().BeLessThan(LockTimeout.Default.Value / 4);
      }

      [MutexScopeMatrix] public void a_replacement_whose_cancellation_token_is_cancelled_throws_an_OperationCanceledException() =>
         Invoking(() => _replacer.ReplaceIfUnreadable(new SharedObject { Name = "Replacement" }, new CancellationToken(canceled: true))).Must().Throw<OperationCanceledException>();

      sealed class HoldersProgress
      {
         internal bool Holds { get; set; }
         internal bool MayLetGo { get; set; }
         internal bool HasLetGo { get; set; }
      }
   }

   public class and_other_instances_read_it_while_two_builds_keep_replacing_what_the_other_wrote : When_replacing_an_interprocess_objects_value_if_it_is_unreadable
   {
      const int RoundsOfReplacements = 50;
      const int Readers = 3;
      readonly List<string> _namesRead = [];
      readonly List<string?> _keptFiles = [];

      protected override async Task InitializeAsyncInternal()
      {
         var ofThisBuild = AnInstance();
         var ofTheOtherBuild = AnInstanceOfABuildThatKeepsAnotherForm();
         var readersThatHaveRead = IAwaitableThreadShared.New(new HashSet<int>());
         using var replacing = new CancellationTokenSource();
         var replacingEnded = replacing.Token;
         var testEnded = TestContext.Current.CancellationToken;

         var reads = Enumerable.Range(0, Readers)
                               .Select(reader => (reader, instance: Opened(new EitherForm())))
                               .Select(it => Task.Run(() => ReadUntilTheReplacingEnds(it.instance, () => readersThatHaveRead.Update(readers => readers.Add(it.reader)), replacingEnded), testEnded))
                               .ToList();
         await readersThatHaveRead.AwaitAsync(it => it.Count == Readers, testEnded);
         for(var round = 0; round < RoundsOfReplacements; round++)
         {
            _keptFiles.Add(ofTheOtherBuild.ReplaceIfUnreadable(new SharedObject { Name = $"Of the other build {round}" }));
            _keptFiles.Add(ofThisBuild.ReplaceIfUnreadable(new SharedObject { Name = $"Of this build {round}" }));
         }
         await replacing.CancelAsync();

         _namesRead.AddRange((await Task.WhenAll(reads)).SelectMany(it => it));
      }

      static IEnumerable<string> NamesTheBuildsWrote() =>
         Enumerable.Range(0, RoundsOfReplacements).SelectMany(round => new[] { $"Of the other build {round}", $"Of this build {round}" }).Prepend("Default");

      [MutexScopeMatrix] public void every_replacement_writes_as_it_finds_the_form_of_the_other_build() => _keptFiles.Must().Satisfy(it => it.All(keptFile => keptFile != null));
      [MutexScopeMatrix] public void every_read_finds_a_complete_value_one_of_the_builds_wrote() => _namesRead.Except(NamesTheBuildsWrote()).Must().BeEmpty();

      static List<string> ReadUntilTheReplacingEnds(IInterprocessObject<SharedObject> reader, Action afterTheFirstRead, CancellationToken replacingEnded)
      {
         List<string> namesRead = [reader.Read(it => it.Name)];
         afterTheFirstRead();
         while(!replacingEnded.IsCancellationRequested) namesRead.Add(reader.Read(it => it.Name));
         return namesRead;
      }
   }

   /// <summary>The form a build keeps the object in that <see cref="SharedObjectSerializer"/> can't read.</summary>
   sealed class AnotherForm : IInterprocessObjectSerializer<SharedObject>
   {
      const string Marker = "another-form:";

      public byte[] Serialize(SharedObject instance) => Encoding.UTF8.GetBytes(Marker + instance.Name);

      public SharedObject Deserialize(byte[] data) =>
         HoldsThisForm(data) ? new SharedObject { Name = Encoding.UTF8.GetString(data)[Marker.Length..] } : throw new InvalidDataException("The content is not in another form.");

      internal static bool HoldsThisForm(byte[] data) => Encoding.UTF8.GetString(data).StartsWith(Marker, StringComparison.Ordinal);
   }

   /// <summary>Reads both <see cref="AnotherForm"/> and <see cref="SharedObjectSerializer"/>'s JSON, as a build that reads what each of the other two writes.</summary>
   sealed class EitherForm : IInterprocessObjectSerializer<SharedObject>
   {
      readonly AnotherForm _anotherForm = new();
      readonly SharedObjectSerializer _json = new();

      public byte[] Serialize(SharedObject instance) => _json.Serialize(instance);

      public SharedObject Deserialize(byte[] data) => AnotherForm.HoldsThisForm(data) ? _anotherForm.Deserialize(data) : _json.Deserialize(data);
   }
}
