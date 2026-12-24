namespace Compze.Tessaging.IntegrationSpecifications.Serialization;

union Destination(StreetAddress, CollectAtDepot);
sealed class StreetAddress(string street) { public string Street { get; private set; } = street; }
sealed class CollectAtDepot;
