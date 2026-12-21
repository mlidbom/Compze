using Compze.Abstractions;

// ReSharper disable MemberCanBeMadeStatic.Global we want composable fluent APIs. No statics please.

namespace Compze.DocumentDb;

public partial class DocumentDbApi
{
   public TueryApi Tueries => new();
   public Tommand Tommands => new();

   public partial class TueryApi
   {
      public TryGetDocumentTuery<TDocument> TryGet<TDocument>(Guid id) where TDocument : class, IEntity => new(id.ToString());

      public TryGetDocumentTuery<TDocument> TryGet<TDocument>(string id) where TDocument : class => new(id);

      public GetDocumentForUpdateTuery<TDocument> GetForUpdate<TDocument>(Guid id) where TDocument : class => new(id);

      public GetReadOnlyCopyOfDocumentTuery<TDocument> GetReadOnlyCopy<TDocument>(Guid id) where TDocument : class => new(id);
   }

   public partial class Tommand
   {
      public SaveDocumentTommand<TDocument> Save<TDocument>(string key, TDocument account) where TDocument : class => new(key, account);

      public SaveDocumentTommand<TDocument> Save<TDocument>(TDocument account) where TDocument : class, IEntity => new(account.Id.ToString(), account);

      public DeleteDocumentTommand<TDocument> Delete<TDocument>(string key) where TDocument : class => new(key);
   }
}