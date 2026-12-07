# UiPath to OpenRPA mapping

Use this when migrating a UiPath process. Workflows cannot be converted automatically:
UiPath XAML uses UiPath activity types that OpenRPA does not have. Rebuild each
process, reusing its logic, variable names and test data.

| UiPath | OpenRPA | Notes |
| --- | --- | --- |
| Studio | OpenRPA designer | Same WF XAML base, VB.NET expressions |
| Assistant (attended) | OpenRPA app on the user's PC | No light tray launcher; the full app runs |
| Unattended robot | OpenRPA + `OpenRPA.RDService` | RDService keeps a logged-in session for the robot |
| Orchestrator | OpenFlow / OpenCore (self-host) | See cli-and-openflow.md |
| Process / Package | Workflow (and project) stored in OpenFlow | No .nupkg packaging |
| Queue, Add Queue Item | Workitem queue, `AddWorkitem`, `BulkAddWorkitems` | |
| Get Transaction Item | `PopWorkitem` | |
| Set Transaction Status | `UpdateWorkitem` (`successful` / `retry`) | |
| Throw BusinessRuleException | `ThrowBusinessRuleException` | |
| Trigger (time/queue) | Node-RED flow in OpenFlow | Built per process |
| Assets / Get Credential | `GetCredentials` (Windows Credential Manager) or OpenFlow entity | No central vault equal to Orchestrator |
| Invoke Workflow File | `InvokeOpenRPA` | Reusable "library" workflows |
| Invoke Code | `InvokeCode` (VB, C#, PowerShell, Python, AutoHotkey) | |
| Invoke VBA | No activity; recipe in recipes.md | Needs VBA object model trust |
| Execute Macro | `RunExcelMacro` | Macro must be in the workbook |
| Excel Application Scope + Read/Write Range | `ReadRange`, `WriteRange`, `ReadCell`, `WriteCell` | Pass `Workbook` between activities |
| Workbook Read Range (no Excel) | `ReadExcel` / `WriteExcel` (Utilities) | |
| SAP Logon / Login | `Login` (OpenRPA.SAP) | SAP GUI Scripting required |
| Call Transaction | `ExecuteTransaction` | |
| Type Into / Click on SAP fields | `SetProperty`, `InvokeMethod`, `GetElement` + `ClickElement`/`TypeText` | |
| Get Outlook Mail Messages | `GetMails` (scope) | Filter uses Outlook `Restrict` syntax |
| Save Attachments | `item.SaveAttachments(path, overwrite)` / `SaveMailItem` | |
| Move Outlook Mail Message | `MoveMailItem` | |
| Send Outlook Mail Message | `NewMailItem` | |
| UI Explorer / Indicate on screen | Recorder + Selector window | |
| Use Application/Browser, Open Browser | `OpenURL` | |
| Find Element / Element Exists | `GetElement` (with `MinResults` = 0 for exists) | |
| Click, Type Into | `ClickElement`, `TypeText` | TypeText syntax: docs/pages/typetext-syntax.md (moved online) |
| Extract Data Table (web) | `GetTable` | XPath based |
| Inject JS Script | `ExecuteScript` | |
| Anchor Base, fuzzy selector, Object Repository | Not available | Use `From`, `*` wildcards, shared selector storage |
| Read PDF Text | `ReadPDF` | |
| Read/Write CSV | `ReadCSV` / `WriteCSV` | |
| Start/Kill Process | `StartProcess` / `KillProcess` | |
| uipcli / `uip` (pack, deploy, run) | `OpenRPA.exe` arguments, OpenRPA.PS cmdlets | See cli-and-openflow.md |
