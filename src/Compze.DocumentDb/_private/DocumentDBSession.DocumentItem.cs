using Compze.Internals.Contracts;

namespace Compze.DocumentDb._private;

// ReSharper disable once ClassCannotBeInstantiated rider is plain confused
partial class DocumentDbSession
{
   public class DocumentItem
   {
      readonly IDocumentDb _backingStore;
      readonly Dictionary<Type, Dictionary<string, string>> _persistentValues;
      DocumentKey Key { get; set; }

      internal DocumentItem(DocumentKey key, IDocumentDb backingStore, Dictionary<Type, Dictionary<string, string>> persistentValues)
      {
         _backingStore = backingStore;
         _persistentValues = persistentValues;
         Key = key;
      }

      object? Document { get; set; }
      internal bool IsDeleted { get; private set; }
      bool IsInBackingStore { get; set; }

      bool IsScheduledForInsertion => !IsInBackingStore && !IsDeleted && Document != null;
      bool IsScheduledForRemoval => IsInBackingStore && IsDeleted;
      bool IsScheduledForUpdate => IsInBackingStore && !IsDeleted;

      internal void Delete() => IsDeleted = true;

      internal void Save(object document)
      {
         Document = document._assert().NotNull();
         IsDeleted = false;
      }

      internal void SetLoadedDocument(object document)
      {
         //refactor: Remove the duplicate assignment to DocumentItem.Document when loading a document.
         Document = Document = document._assert().NotNull();
         IsInBackingStore = true;
      }

      readonly ReentrancyGuard _reentrancyGuard = new();

      internal void CommitChangesToBackingStore() => _reentrancyGuard.ExecuteIfNotReEntering(() =>
      {
         if(IsScheduledForInsertion)
         {
            IsInBackingStore = true;
            _backingStore.Add(Key.Id, Document._assert().NotNull(), _persistentValues);
         } else if(IsScheduledForRemoval)
         {
            var docType = Document!.GetType();
            Document = null;
            IsInBackingStore = false;
            _backingStore.Remove(Key.Id, docType);
         } else if(IsScheduledForUpdate)
         {
            _backingStore.Update([new KeyValuePair<string, object>(Key.Id, Document!)], _persistentValues);
         }
      });
   }
}
