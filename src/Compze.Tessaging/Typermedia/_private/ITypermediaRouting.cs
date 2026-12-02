using Compze.Tessaging._private.Transport;
using Compze.Tessaging._internal.Transport;

using Compze.Tessaging.TessageTypes;

namespace Compze.Tessaging.Typermedia._private;

interface ITypermediaRouting
{
   Task PostAsync(IAtMostOnceTypermediaTommand tommand, RemoteCallLifetime call);
   Task<TTommandResult> PostAsync<TTommandResult>(IAtMostOnceTypermediaTommand<TTommandResult> typermediaTommand, RemoteCallLifetime call) where TTommandResult : class;
   Task<TTueryResult> GetAsync<TTueryResult>(IRemotableTuery<TTueryResult> tuery, RemoteCallLifetime call) where TTueryResult : class;
}
