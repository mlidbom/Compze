using Compze.Abstractions;
using Compze.Tessaging.Typermedia;
using Compze.Tessaging.TessageTypes;

namespace Compze.DocumentDb;

public partial class DocumentDbApi
{
   public partial class TueryApi
   {
      public class GetDocumentForUpdateTuery<TDocument> : StrictlyLocal.Tueries.StrictlyLocalTuery<GetDocumentForUpdateTuery<TDocument>, TDocument> where TDocument : class
      {
         internal GetDocumentForUpdateTuery(Guid id) => Id = id;
         Guid Id { get; set; }

         internal static void RegisterHandler(ITueryHandlerRegistrar registrar) => registrar.ForTuery(
            (GetDocumentForUpdateTuery<TDocument> tuery, IDocumentDbUpdater updater) => updater.GetForUpdate<TDocument>(tuery.Id));
      }

      ///<summary>Returns <see cref="Option{T}.Some"/> with the requested document, or <see cref="Option{T}.None"/> when its key is absent.</summary>
      public class TryGetDocumentTuery<TDocument> : StrictlyLocal.Tueries.StrictlyLocalTuery<TryGetDocumentTuery<TDocument>, Option<TDocument>> where TDocument : class
      {
         internal TryGetDocumentTuery(string id) => Id = id;
         string Id { get; set; }

         internal static void RegisterHandler(ITueryHandlerRegistrar registrar) => registrar.ForTuery(
            Option<TDocument> (TryGetDocumentTuery<TDocument> tuery, IDocumentDbReader reader) => reader.TryGet<TDocument>(tuery.Id, out var document) ? document : Option.None);
      }

      public class GetReadOnlyCopyOfDocumentTuery<TDocument> : StrictlyLocal.Tueries.StrictlyLocalTuery<GetReadOnlyCopyOfDocumentTuery<TDocument>, TDocument> where TDocument : class
      {
         internal GetReadOnlyCopyOfDocumentTuery(Guid id) => Id = id;
         Guid Id { get; set; }

         internal static void RegisterHandler(ITueryHandlerRegistrar registrar) => registrar.ForTuery(
            (GetReadOnlyCopyOfDocumentTuery<TDocument> tuery, IDocumentDbReader reader) => reader.Get<TDocument>(tuery.Id));
      }
   }

   public partial class Tommand
   {
      public class DeleteDocumentTommand<TDocument> : StrictlyLocal.Tommands.StrictlyLocalTommand where TDocument : class
      {
         internal DeleteDocumentTommand(string key) => Key = key;
         string Key { get; }

         internal static void RegisterHandler(ITypermediaTommandHandlerRegistrar registrar) => registrar.ForTommand(
            (DeleteDocumentTommand<TDocument> command, IDocumentDbUpdater updater) => updater.Delete<TDocument>(command.Key));
      }

      public class SaveDocumentTommand<TDocument> : StrictlyLocal.Tommands.StrictlyLocalTommand where TDocument : class
      {
         internal SaveDocumentTommand(string key, TDocument entity)
         {
            Key = key;
            Entity = entity;
         }

         string Key { get; }
         TDocument Entity { get; }

         internal static void RegisterHandler(ITypermediaTommandHandlerRegistrar registrar) => registrar.ForTommand(
            (SaveDocumentTommand<TDocument> command, IDocumentDbUpdater updater) => updater.Save(command.Key, command.Entity));
      }
   }

   public static void HandleDocumentType<TDocument>(ITypermediaHandlerRegistrar registrar) where TDocument : class
   {
      TueryApi.TryGetDocumentTuery<TDocument>.RegisterHandler(registrar.Tueries);
      TueryApi.GetReadOnlyCopyOfDocumentTuery<TDocument>.RegisterHandler(registrar.Tueries);
      TueryApi.GetDocumentForUpdateTuery<TDocument>.RegisterHandler(registrar.Tueries);
      Tommand.SaveDocumentTommand<TDocument>.RegisterHandler(registrar.Tommands);
      Tommand.DeleteDocumentTommand<TDocument>.RegisterHandler(registrar.Tommands);
   }

}