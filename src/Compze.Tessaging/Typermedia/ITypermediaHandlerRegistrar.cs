using Compze.Tessaging.Engine;

namespace Compze.Tessaging.Typermedia;

///<summary>The tommand and tuery handler registrars available inside
/// <see cref="ILocalTessagingEngineBuilder.RegisterTypermediaHandlers"/> and
/// <see cref="Endpoints.EndpointBuilder.RegisterTypermediaHandlers"/>.</summary>
public interface ITypermediaHandlerRegistrar
{
   //review-naming: ITypermediaHandlerRegistrar and its Tommands and Tueries properties group the two kinds of navigated handler.
   ITypermediaTommandHandlerRegistrar Tommands { get; }
   ITueryHandlerRegistrar Tueries { get; }
}
