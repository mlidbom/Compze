using Compze.Abstractions;
using Compze.Tessaging;

namespace Compze.Teventive.TeventStore.Abstractions._internal.SqlLayer.Abstractions;

record struct TaggregateTeventData(TessageId TessageId, int TaggregateVersion, EntityId TaggregateId, DateTime UtcTimeStamp);
