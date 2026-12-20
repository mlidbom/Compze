using System.Text.Json;
using Compze.Tessaging.Endpoints;
using Compze.Tessaging.Specifications.FramedConnections;

namespace Compze.Tessaging.Specifications.ExactlyOnce;

sealed class ExactlyOnceTommandFrames(string tommandTypeId)
{
   const byte ExactlyOnceTessages = 1;
   readonly EndpointId _sender = new(Guid.NewGuid());
   readonly string _tommandTypeId = tommandTypeId;

   internal byte[] Batch(ulong exchangeId, long first, long predecessor, params NumberedExactlyOnceTommand[] tommands) =>
      FramedConnectionWire.EncodeFrame(FramedConnectionWire.RequestFrame, ExactlyOnceTessages, exchangeId, writer =>
      {
         writer.Write((ushort)0);
         FramedConnectionWire.WriteString(writer, _sender.Value.ToString());
         writer.Write(tommands.Length);
         for(var index = 0; index < tommands.Length; index++)
         {
            var tommand = tommands[index];
            FramedConnectionWire.WriteString(writer, tommand.Id.Value.ToString());
            FramedConnectionWire.WriteString(writer, _tommandTypeId);
            FramedConnectionWire.WriteString(writer, nameof(NumberedExactlyOnceTommand));
            FramedConnectionWire.WriteString(writer, JsonSerializer.Serialize(tommand));
            writer.Write(first + index);
            writer.Write(index == 0 ? predecessor : first + index - 1);
         }
      });
}
