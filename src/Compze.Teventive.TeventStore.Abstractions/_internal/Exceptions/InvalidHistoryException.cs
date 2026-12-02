using Compze.Abstractions;

namespace Compze.Teventive.TeventStore.Abstractions._internal.Exceptions;

class InvalidHistoryException(EntityId taggregateId) : Exception($"TaggregateId: {taggregateId}");
