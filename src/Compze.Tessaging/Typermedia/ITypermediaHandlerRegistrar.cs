using Compze.Tessaging.Engine;

namespace Compze.Tessaging.Typermedia;

///<summary>The tommand and tuery handler registrars available inside
/// <see cref="ILocalTessagingEngineBuilder.RegisterTypermediaHandlers"/> and
/// <see cref="Endpoints.EndpointBuilder.RegisterTypermediaHandlers"/>: one for each kind of handler.</summary>
public interface ITypermediaHandlerRegistrar
{
   //review-naming: ITypermediaHandlerRegistrar and its Tommands, NonTransactionalTommands and Tueries properties group the kinds of navigated handler.
   ///<summary>Registers the handlers of the tommands whose handler runs in a unit of work: <see cref="TessageTypes.IAtMostOnceTypermediaTommand"/>s<br/>
   /// and strictly-local tommands.</summary>
   ITypermediaTommandHandlerRegistrar Tommands { get; }

   ///<summary>Registers the handlers of <see cref="TessageTypes.INonTransactionalTypermediaTommand"/>s, which run outside any unit of work.</summary>
   INonTransactionalTypermediaTommandHandlerRegistrar NonTransactionalTommands { get; }

   ITueryHandlerRegistrar Tueries { get; }
}
