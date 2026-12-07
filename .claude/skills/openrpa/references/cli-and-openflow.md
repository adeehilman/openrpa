# Running OpenRPA from the command line, PowerShell and OpenFlow

This is the OpenRPA counterpart of the `uip` CLI. There is no single packaged CLI;
use the three entry points below, or wrap them in a script for CI/CD.

## 1. OpenRPA.exe arguments

Parsed by `OpenRPA/CommandLineParser.cs` and handled in
`RobotInstance.ParseCommandLineArgs`:

```bat
OpenRPA.exe <workflow id or relative filename>
OpenRPA.exe -workflowid <id or relative filename> -invoicefile "C:\in\a.xlsx" -mode test
```

- A single argument is taken as `workflowid`.
- Otherwise arguments are key/value pairs (`-key value`, `--key value` or
  `/key value`); keys are lower-cased and passed to the workflow as arguments, so name
  workflow arguments in lower case.
- If OpenRPA is already running, the arguments are forwarded to that instance over IPC
  (agent mode stays hidden) instead of starting a second robot.

## 2. PowerShell module OpenRPA.PS

Cmdlets defined in `OpenRPA.PS` (`grep -rh 'Cmdlet(' OpenRPA.PS` lists them):

| Cmdlet | Use |
| --- | --- |
| `Invoke-OpenRPA -WorkflowId <id>` or `-Filename <path>` | Run a workflow on the local robot; pipeline input becomes arguments; `-ChildSession` runs it in a child session |
| `Invoke-RemoteOpenRPA` | Run a workflow on another robot through OpenFlow |
| `Stop-OpenRPA` | Stop a running workflow |
| `Invoke-Openflow` | Start an OpenFlow (Node-RED) workflow |
| `Export-OpenRPAWorkflow -Folder <dir> [-Force]` | Write workflows (piped from `Get-Entity`) to disk as XAML: use for backups and git |
| `Get-Entity` / `Add-Entity` / `Set-Entity` / `Remove-Entity` | Read and write OpenFlow collections (config, assets, selector libraries) |
| `Get-File` / `Add-File` | Files stored in OpenFlow |
| `Get-CurrentUser` / `Set-CurrentUser` | OpenFlow session user |
| `Set-AutoLogin` / `Remove-AutoLogin` | Windows auto-login for unattended robots |

Check parameters before use:
`grep -rn "Parameter(" -A1 OpenRPA.PS/<Folder>/<CmdletClass>.cs` (for example
`OpenRPA.PS/Queues/InvokeRemoteOpenRPA.cs`, `OpenRPA.PS/Entities/GetEntity.cs`).
`Invoke-RemoteOpenRPA` builds some parameters dynamically after you are signed in to
OpenFlow, so use tab completion in a connected session to see them.

A `uip`-like flow for CI/CD (validate → pack → deploy → run) maps to: keep XAML in git →
validate with `scripts/validate_xaml.py` (runs on any OS with Python 3) →
upload/update the workflow entity in OpenFlow (`Set-Entity` on collection `openrpa`)
→ start it with `Invoke-RemoteOpenRPA` or a Node-RED trigger. Verify the entity
shape with `Get-Entity` on an existing workflow before writing one.

## 3. OpenFlow (self-hosted orchestrator)

- Runs as Docker containers: OpenFlow API/web, MongoDB, RabbitMQ, Traefik, and
  Node-RED instances for scheduling and triggers.
- Robots connect out to OpenFlow over WebSocket; collections used by the robot are
  `openrpa` (workflows, projects, detectors), `openrpa_instances` (run history),
  `mq` (workitem queues) and `workitems` (see `OpenRPA/LocallyCached.cs`).
- Scheduling = a Node-RED flow (inject/cron node, or a queue trigger) that starts a
  workflow on a robot or robot group.
- Credentials: `GetCredentials`/`SetCredentials` use Windows Credential Manager on
  the robot. For shared values store an entity in OpenFlow with an ACL limited to the
  robot user.
- The core is MPL-2.0. Some modules need a paid OpenIAP license when self-hosted;
  the exact list and the hardware sizing must be checked at docs.openiap.io and with
  OpenIAP, not assumed.
- Robots can also run fully offline (no OpenFlow) with local storage; then there are
  no queues, remote start or central logs.
