using Compze.Abstractions;

namespace Compze.DocumentDb;

public interface IDocumentDbBulkReader : IDocumentDbReader
{
   IEnumerable<T> GetAll<T>() where T : IEntity;
   IEnumerable<Guid> GetAllIds<T>() where T : IEntity;
}