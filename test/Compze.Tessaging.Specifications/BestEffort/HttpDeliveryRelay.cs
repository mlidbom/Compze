using System.Net;
using Compze.Tessaging.Endpoints.Discovery;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.Extensions.DependencyInjection;

namespace Compze.Tessaging.Specifications.BestEffort;

sealed class HttpDeliveryRelay : DeliveryRelay
{
   readonly WebApplication _listener;
   readonly HttpClient _client = new();
   internal override EndpointAddress Address => new(new Uri(_listener.Services.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>()!.Addresses.Single()));

   HttpDeliveryRelay(EndpointAddress destination) : base(destination)
   {
      var builder = WebApplication.CreateSlimBuilder();
      builder.WebHost.ConfigureKestrel(it => it.Listen(IPAddress.Loopback, 0));
      _listener = builder.Build();
      _listener.Run(ForwardAsync);
   }

   internal static async Task<HttpDeliveryRelay> StartListeningAsync(EndpointAddress destination, bool serveLegacyAdvertisement)
   {
      var relay = new HttpDeliveryRelay(destination) { ServeLegacyAdvertisement = serveLegacyAdvertisement };
      await relay._listener.StartAsync();
      return relay;
   }

   async Task ForwardAsync(HttpContext context)
   {
      var request = context.Request;
      var kind = request.Path.Value!.Split('/')[^1] switch
      {
         "best-effort-tevent" => Exchange.BestEffortTevent,
         "tevent" => Exchange.ExactlyOnceTevent,
         "tommand" => Exchange.ExactlyOnceTommand,
         "query" => DiscoveryQuery(request.Headers["PayLoadTypeId"].ToString()),
         _ => Exchange.Other
      };
      using var body = new MemoryStream();
      await request.Body.CopyToAsync(body, context.RequestAborted);
      if(await DropAsync(kind, At.Request, context.RequestAborted)) { context.Abort(); return; }
      using var outgoing = new HttpRequestMessage(HttpMethod.Post, new Uri(Destination.Uri, request.Path.Value))
      {
         Content = new ByteArrayContent(body.ToArray())
      };
      foreach(var header in request.Headers)
      {
         if(header.Key.Equals("Host", StringComparison.OrdinalIgnoreCase)) continue;
         if(!outgoing.Headers.TryAddWithoutValidation(header.Key, header.Value.ToArray()))
            outgoing.Content.Headers.TryAddWithoutValidation(header.Key, header.Value.ToArray());
      }
      using var reply = await _client.SendAsync(outgoing, context.RequestAborted);
      if(await DropAsync(kind, At.Reply, context.RequestAborted)) { context.Abort(); return; }
      context.Response.StatusCode = (int)reply.StatusCode;
      foreach(var header in reply.Headers.Where(it => it.Key.StartsWith("Compze-", StringComparison.OrdinalIgnoreCase)))
         context.Response.Headers[header.Key] = header.Value.ToArray();
      if(ServeLegacyAdvertisement && kind == Exchange.Advertisement && reply.IsSuccessStatusCode)
         await context.Response.WriteAsync(LegacyAdvertisement(await reply.Content.ReadAsStringAsync(context.RequestAborted)), context.RequestAborted);
      else await reply.Content.CopyToAsync(context.Response.Body, context.RequestAborted);
   }

   protected override async Task StopListeningAsync()
   {
      await _listener.StopAsync();
      await _listener.DisposeAsync();
      _client.Dispose();
   }
}
