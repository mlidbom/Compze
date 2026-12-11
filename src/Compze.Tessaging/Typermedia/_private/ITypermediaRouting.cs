using Compze.Tessaging._private.Transport;
using Compze.Tessaging.TessageTypes;

namespace Compze.Tessaging.Typermedia._private;

interface ITypermediaRouting
{
   Task PostAsync(IRemotableTypermediaTommand tommand, RemoteCallLifetime call);
   Task<TTommandResult> PostAsync<TTommandResult>(IRemotableTypermediaTommand<TTommandResult> typermediaTommand, RemoteCallLifetime call) where TTommandResult : class;
   Task<TTueryResult> GetAsync<TTueryResult>(IRemotableTuery<TTueryResult> tuery, RemoteCallLifetime call) where TTueryResult : class;

   //The synchronous forms: each waits on the calling thread, needing no thread-pool thread for a type another endpoint serves.
   void Post(IRemotableTypermediaTommand tommand, RemoteCallLifetime call);
   TTommandResult Post<TTommandResult>(IRemotableTypermediaTommand<TTommandResult> typermediaTommand, RemoteCallLifetime call) where TTommandResult : class;
   TTueryResult Get<TTueryResult>(IRemotableTuery<TTueryResult> tuery, RemoteCallLifetime call) where TTueryResult : class;
}
