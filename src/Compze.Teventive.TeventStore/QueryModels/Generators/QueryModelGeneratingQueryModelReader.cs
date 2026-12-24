using System.Diagnostics.CodeAnalysis;
using Compze.Abstractions;
using Compze.Internals.Contracts;
using Compze.Teventive.TeventStore.Abstractions.QueryModels.Generators;
using Compze.Teventive.TeventStore.Abstractions.QueryModels.Generators._internal;
using Compze.Teventive.TeventStore.QueryModels.Generators._private;

namespace Compze.Teventive.TeventStore.QueryModels.Generators;

// ReSharper disable once ClassWithVirtualMembersNeverInherited.Global
public class QueryModelGeneratingQueryModelReader : IVersioningQueryModelReader
{
   readonly IEnumerable<IQueryModelGenerator> _documentGenerators;
   readonly GeneratedQueryModels _generatedQueryModels = new();

   public QueryModelGeneratingQueryModelReader(IEnumerable<IQueryModelGenerator> documentGenerators)
   {
      _documentGenerators = documentGenerators;
   }

   public virtual TValue Get<TValue>(EntityId key) where TValue : class
   {
      if(TryGet(key, out TValue? value))
      {
         return value._assert().NotNull();
      }

      throw new NoSuchQueryModelException(key, typeof(TValue));
   }

   public virtual TValue GetVersion<TValue>(EntityId key, int version) where TValue : class
   {
      if(TryGetVersion(key, version, out TValue? value))
      {
         return value._assert().NotNull();
      }

      throw new NoSuchQueryModelException(key, typeof(TValue));
   }

   public virtual bool TryGet<TDocument>(EntityId key, [NotNullWhen(true)] out TDocument? document) where TDocument : class => TryGetCore(key, version: -1, out document);

   public virtual bool TryGetVersion<TDocument>(EntityId key, int version, [NotNullWhen(true)] out TDocument? document) where TDocument : class => TryGetCore(key, version, out document);

   bool TryGetCore<TDocument>(EntityId key, int version, [NotNullWhen(true)] out TDocument? document) where TDocument : class
   {
      var requiresVersioning = version > 0;

      document = null;

      if(!HandlesDocumentType<TDocument>(requireVersioningSupport: requiresVersioning))
      {
         return false;
      }

      var documentType = typeof(TDocument);

      if(documentType.IsInterface)
      {
         throw new ArgumentException("You cannot tuery by id for an interface type. There is no guarantee of uniqueness");
      }

      if(!requiresVersioning)
      {
         document = _generatedQueryModels.Find<TDocument>(key);
         if(document is not null) return true;
      }

      var result = TryGenerateModel<TDocument>(key, version);
      if(result is not null)
      {
         document = result;
         if(!requiresVersioning)
         {
            _generatedQueryModels.Add(key, document);
         }

         return true;
      }

      return false;
   }

   TDocument? TryGenerateModel<TDocument>(EntityId key, int version)
   {
      if(version < 0)
      {
         return GetGeneratorsForDocumentType<TDocument>()
               .Select(generator => generator.TryGenerate(key))
               .Single();
      }

      return GetVersionedGeneratorsForDocumentType<TDocument>()
            .Select(generator => generator.TryGenerate(key, version))
            .Single();
   }

   bool HandlesDocumentType<TDocument>(bool requireVersioningSupport) => requireVersioningSupport
                                                                            ? GetVersionedGeneratorsForDocumentType<TDocument>().Any()
                                                                            : GetGeneratorsForDocumentType<TDocument>().Any();

   IEnumerable<IVersioningQueryModelGenerator<TDocument>> GetVersionedGeneratorsForDocumentType<TDocument>() => _documentGenerators.OfType<IVersioningQueryModelGenerator<TDocument>>().ToList();

   IEnumerable<IQueryModelGenerator<TDocument>> GetGeneratorsForDocumentType<TDocument>() => _documentGenerators.OfType<IQueryModelGenerator<TDocument>>().ToList();
}
