---
name: project-named-pipe-instances-are-unlimited
description: "Never fill a Windows named pipe's instances to make its listener fail: MaxAllowedServerInstances means \"until system resources run out\"; deny CreateNewInstance through the pipe's access control instead"
metadata:
  node_type: memory
  type: project
  originSessionId: 611e2b69-0c81-42c9-aeb1-6291e16b7b3c
  modified: 2026-12-05T17:11:17.853Z
---

Tessaging's named-pipe listener opens its pipe with `NamedPipeServerStream.MaxAllowedServerInstances` (Windows'
`PIPE_UNLIMITED_INSTANCES`), which means "limited only by system resources", not 255. On 2026-12-05 a specification that
opened instances until creation failed ran for two minutes, got `ERROR_NO_SYSTEM_RESOURCES` (0x800705AA), and crashed
the test process with a stack overflow and an out-of-memory.

**Why:** costly to rediscover, and it loads the whole machine while it runs.

**How to apply:** to make a pipe listener fail to open a new instance, set the pipe's access control through an extra
instance opened with `PipeAccessRights.ChangePermissions` (`NamedPipeServerStreamAcl.Create`), allowing the user only
`ReadWrite | Synchronize`. The access control is the pipe's, shared by all its instances, so the next instance the endpoint
opens fails with `UnauthorizedAccessException`, while a client asking only `ReadData | WriteData` still connects.
`When_an_endpoint_may_open_no_more_listening_instances_of_its_pipe` in Compze.Tessaging.IntegrationSpecifications does this.
