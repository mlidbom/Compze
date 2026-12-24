namespace Compze.Serialization.Testing;

///<summary>Declares the stores whose samples a specification has. Each store's testing package has a method that declares its store.</summary>
public interface ISampledStoresBuilder
{
   ///<summary>Declares <paramref name="store"/>. Each store's testing package has a method that reads better, and calls this one.</summary>
   ///<exception cref="ArgumentException">A store of the same <see cref="ISampledStore.SampleKind"/> is already declared.</exception>
   ISampledStoresBuilder Add(ISampledStore store);
}
