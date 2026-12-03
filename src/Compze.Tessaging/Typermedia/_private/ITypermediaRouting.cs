using Compze.Tessaging._private.Transport;
using Compze.Tessaging._internal.Transport;

using Compze.Tessaging.TessageTypes;

namespace Compze.Tessaging.Typermedia._private;

interface ITypermediaRouting
{
   Task PostAsync(IAtMostOnceTypermediaTommand tommand, RemoteCallLifetime call);
   Task<TTommandResult> PostAsync<TTommandResult>(IAtMostOnceTypermediaTommand<TTommandResult> typermediaTommand, RemoteCallLifetime call) where TTommandResult : class;
   Task<TTueryResult> GetAsync<TTueryResult>(IRemotableTuery<TTueryResult> tuery, RemoteCallLifetime call) where TTueryResult : class;

   //The synchronous forms: each waits on the calling thread, needing no thread-pool thread for a type another endpoint serves.
   void Post(IAtMostOnceTypermediaTommand tommand, RemoteCallLifetime call);
   TTommandResult Post<TTommandResult>(IAtMostOnceTypermediaTommand<TTommandResult> typermediaTommand, RemoteCallLifetime call) where TTommandResult : class;
   TTueryResult Get<TTueryResult>(IRemotableTuery<TTueryResult> tuery, RemoteCallLifetime call) where TTueryResult : class;
}
