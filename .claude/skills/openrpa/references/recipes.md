# Recipes for the team's five areas

Each recipe names the activities to use, the settings that matter and the traps.
All code is a starting point: it has not been run in this repository's Linux
environment and must be tested on a Windows robot.

## 1. SAP GUI (replaces UiPath SAP Logon + SAP activities)

Prerequisites: SAP GUI installed, scripting enabled on the server
(`sapgui/user_scripting = TRUE`, set by the Basis team) and in the client options.
OpenRPA talks to SAP through `OpenRPA.SAPBridge`, started automatically.

Flow:

1. `Login` (OpenRPA.SAP): `Host`, `Client`, `Language`, `Username`, `Password`,
   `SystemName`. With `SystemName` set, an existing session to that system is reused
   and login only happens when none is found. Read the password from `GetCredentials`,
   never type it into the workflow.
2. `ExecuteTransaction`: `SystemName`, `Path` (session id, e.g. `/app/con[0]/ses[0]`),
   `TransactionCode` (e.g. `MM03`).
3. Fields and buttons: record them with the SAP recorder, which creates `GetElement`
   with a selector. For direct calls use the scripting id as `Path`:
   - `SetProperty` → `ActionName` = property (e.g. `Text`), `Parameters` = JSON array
     string, e.g. `["1000"]`.
   - `GetProperty` → read `Text` of a field.
   - `InvokeMethod` → `ActionName` = method (e.g. `Press`, `SendVKey`),
     `Parameters` = JSON array, e.g. `[0]` for Enter.
4. Tables (GuiTableControl / GridView): there is no Get Table activity. Loop rows with
   `GetElement` on the table, or use `InvokeMethod`/`GetProperty` per cell
   (`GetCellValue` on a GridView with `[row, "COLUMN"]`). Build a `DataTable` with
   `CreateDataTable` + `AddDataRow`.
5. Always end by checking the status bar text (`wnd[0]/sbar`, property `Text`) and
   throw a business exception on errors.

## 2. Excel, including Invoke VBA

Basic read/write: `ReadRange` (`Filename`, `Worksheet`, `Cells` e.g. `A1:F200`,
`UseHeaderRow`) → `DataTable`; `WriteRange`, `ReadCell`, `WriteCell` (supports
`Formula`). Reuse one open workbook by passing `Workbook` between activities. For
files without Excel installed, `ReadExcel`/`WriteExcel` in OpenRPA.Utilities.

`RunExcelMacro` only runs a macro that already lives in the workbook
(`Name` = macro name, `Parameters` = list of objects).

**Invoke VBA equivalent** (UiPath injects a .vbs/.txt file into the workbook and runs
one sub). A ready workflow is `templates/InvokeVBA.xaml`; the code below is what it runs. Wrap this in its own workflow `InvokeVBA.xaml` with variables
`excelFile` (String), `vbaFile` (String), `entryName` (String), `vbaArgs`
(Object()), `vbaResult` (Object), then call it with `InvokeOpenRPA`.
Use `InvokeCode` with `Language` = `VB` (late binding works because VB compiles with
Option Strict Off):

```vb
Dim xl As Object = CreateObject("Excel.Application")
xl.DisplayAlerts = False
Dim wb As Object = xl.Workbooks.Open(excelFile)
Dim comp As Object = wb.VBProject.VBComponents.Add(1) ' 1 = standard module
Try
    comp.CodeModule.AddFromString(System.IO.File.ReadAllText(vbaFile))
    Dim target As String = "'" & wb.Name & "'!" & comp.Name & "." & entryName
    Dim callArgs As New System.Collections.Generic.List(Of Object)
    callArgs.Add(target)
    If vbaArgs IsNot Nothing Then callArgs.AddRange(vbaArgs)
    vbaResult = xl.GetType().InvokeMember("Run", System.Reflection.BindingFlags.InvokeMethod, Nothing, xl, callArgs.ToArray())
Finally
    wb.VBProject.VBComponents.Remove(comp)
    wb.Save()
    wb.Close(False)
    xl.Quit()
    System.Runtime.InteropServices.Marshal.ReleaseComObject(xl)
End Try
```

Requirements and traps:

- Excel option "Trust access to the VBA project object model" must be on for the robot
  user (registry `AccessVBOM = 1` under the Office security key). Same as UiPath.
- The VBA file must contain a `Sub`/`Function` named `entryName`; keep it
  `Function` when a result is needed.
- If a workflow already holds the workbook open through Excel activities, reuse that
  `Application` instead of `CreateObject`, otherwise the file opens read-only.
- Save as `.xlsx` after removing the module, or Excel asks to save as `.xlsm`.

## 3. Browser (replaces UI Explorer / Indicate)

Prerequisite: the OpenRPA extension in Chrome, Edge or Firefox (from the OpenRPA
installer, or deployed by IT through Group Policy `ExtensionInstallForcelist`).

- `OpenURL` (`Url`, `Browser` = `chrome`/`edge`/`ff`, `NewTab`, user data folder options).
- Record with the NM recorder; it creates `GetElement` with a JSON selector holding
  `xpath` and/or `cssselector`. Edit in the Selector window.
- Make selectors robust: prefer `cssselector` with stable ids or `data-*` attributes,
  use `*` wildcards for dynamic text, and use `From` to search inside a stable parent
  (the closest thing to an anchor).
- `GetTable` for HTML tables to `DataTable`; `ExecuteScript` to run JavaScript when the
  page is hard to drive by clicks; `WaitForDownload` for files.
- Missing versus UiPath: visual anchors, fuzzy matching, Object Repository. Keep shared
  selectors in one place (a config entity in OpenFlow or a small library workflow).

If browser extensions are not allowed at all, the option is a CDP-based approach
(headless Chrome/Edge via a library such as PuppeteerSharp inside `InvokeCode` or a new
activity). This is not built into OpenRPA; treat it as a project, not a setting.

## 4. Outlook (replaces Get Outlook Mail Messages)

`GetMails` (OpenRPA.Office) is a scope; the body runs once per mail as `item`.

- `Folder`: full path whose first part is the store name, e.g.
  `robot@company.com\Inbox\Invoices`.
- `Filter`: Outlook `Items.Restrict` syntax, e.g.
  `[SenderEmailAddress] = 'vendor@example.com' AND [Subject] = 'Invoice'` or
  `[ReceivedTime] >= '12/01/2026 00:00'` (date format follows the Windows locale).
  `UnreadOnly` appends ` and [Unread]=true`, so with `UnreadOnly` the filter must use
  this Jet syntax. Partial matches need DASL
  (`@SQL="urn:schemas:httpmail:subject" like '%Invoice%'`), which cannot be combined
  with the appended Jet clause: set `UnreadOnly` to False for DASL filters.
- `MaxResults` caps the count.
- Inside the body: `item.SaveAttachments("C:\\robot\\in", True)`, `item.Subject`,
  `item.Body`, `item.ReceivedTime`; move it afterwards with `MoveMailItem`
  (`Mail`, `Folder`) or `item.Move(path)`.

Outlook desktop must be running for the robot user; `GetMails` logs
"Outlook not running!" and returns nothing otherwise.

## 5. Queues and scheduling (replaces Orchestrator queues and triggers)

Dispatcher: `AddWorkitem` (`wiq` queue name, `Name`, `Priority`, `Files`, `NextRun`)
or `BulkAddWorkitems` from a `DataTable`.

Performer pattern:

```
BreakableWhile True
    PopWorkitem (wiq = "invoices") -> wi
    If wi Is Nothing -> Break
    Try
        ... process ...
        UpdateWorkitem (Workitem = wi, State = "successful")
    Catch Exception
        UpdateWorkitem (Workitem = wi, State = "retry", Exception = ex)
```

`UpdateWorkitem` accepts only the states `successful`, `retry` and `processing`
(anything else throws "Illegal state on Workitem"). Failures are reported as `retry`
with the `Exception`; OpenFlow then retries or fails the item according to the queue's
max retries (`IgnoreMaxretries` overrides that). An exception of type
`BusinessRuleException` (thrown with `ThrowBusinessRuleException`) is recorded with
error type `business`, anything else as `application`. How OpenFlow treats business
errors versus application errors is decided server-side; confirm it on your OpenFlow
version before relying on it. `Success_wiq` / `Failed_wiq` move the item to another
queue on success or failure.

Schedule in OpenFlow's Node-RED (cron or queue trigger) that starts the performer
workflow on a robot.
