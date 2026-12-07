# OpenRPA activity catalog

Generated from `<Module>/Activities/**/*.cs` in this repository (OpenRPA 1.4.57). Arguments
are listed as `Name (Type)`; `out`/`inout` mark output arguments. After upstream
merges, regenerate the tables and replace everything below the notes with the output (and
regenerate `catalog.json` for the validator, see SKILL.md):

```bash
python3 -I .claude/skills/openrpa/scripts/gen_activities.py .
```

Notes that the table cannot show:

- Every Excel activity in `OpenRPA.Office` (ReadRange, WriteCell, RunExcelMacro, ...)
  inherits from `ExcelActivity`: `Filename`, `Worksheet`, `Visible`, `ReadPassword`,
  `WritePassword`, `SheetPassword`, and `Workbook`/`Application` (inout). Pass the
  `Workbook` from the first activity to the next to reuse one open workbook.
- `GetElement` activities are scopes: their body runs once per element found, with
  the element available as `item`. `From` limits the search to a parent element.
- `GetMails` is a scope too: the body runs per `email`. Unlike `GetElement` it has no
  XAML content property, so its body must be written inside `<ooa:GetMails.Body>`. Useful `email` members:
  `Subject`, `Body`, `SenderEmailAddress`, `ReceivedTime`, `Attachments`,
  `SaveAttachments(path, overwrite)`, `Move(targetFolder)`, `EntryID`.
- `InvokeCode` (OpenRPA.Script) has `Language` = `VB`, `C#`, `PowerShell`, `Python` or
  `AutoHotkey`. For VB and C#, every workflow variable in scope is readable and
  writable by name inside the code and is written back after the code runs.
- WorkItems activities exist twice: in the main `OpenRPA` assembly (namespace
  `OpenRPA.WorkItems`, always loaded) and in the `OpenRPA.WorkItems.Activities`
  project. Use `clr-namespace:OpenRPA.WorkItems;assembly=OpenRPA` in workflows.

## OpenRPA.Activities (assembly OpenRPA)

`xmlns:p="clr-namespace:OpenRPA.Activities;assembly=OpenRPA"`

| Activity | Arguments |
| --- | --- |
| Break | - |
| BreakableDoWhile | - |
| BreakableWhile | - |
| ClickElement | AnimateMouse (bool), Focus (bool), Button (int), OffsetX (int), OffsetY (int), Element (IElement), DoubleClick (bool), VirtualClick (bool), PostWait (TimeSpan), KeyModifiers (string) |
| CloseApplication | Selector (string), Timeout (TimeSpan), Force (bool) |
| CommentOut | - |
| Continue | - |
| CopyClipboard | SendCtrlC (bool), StringResult (out string), ImageResult (out BitmapSource) |
| Detector | Event (out IDetectorEvent) |
| FocusElement | Element (IElement), PostWait (TimeSpan) |
| ForEachDataRow | DataTable (DataTable), DataView (DataView) |
| ForEachOf | Values (IEnumerable<T>) |
| GetWorkflowInstance | Browser (string), Result (out WorkflowInstance), Results (out WorkflowInstance[]) |
| HighlightElement | Element (IElement), Blocking (bool), Duration (TimeSpan) |
| InsertClipboard | IgnoreErrors (bool), Text (string), Image (Bitmap) |
| InvokeOpenFlow | workflow (string), WaitForCompleted (bool), Expiration (int) |
| InvokeOpenRPA | workflow (string), WaitForCompleted (bool), KillIfRunning (bool) |
| InvokeRemoteOpenRPA | workflow (string), target (string), WaitForCompleted (bool), Expiration (int), KillIfRunning (bool) |
| MoveElement | Element (IElement), Screen (int), X (int), Y (int), Width (int), Height (int), AnimateMove (bool), WindowState (string) |
| MoveMouse | AnimateMouse (bool), OffsetX (int), OffsetY (int), Element (IElement), PostWait (TimeSpan), Button (int) |
| OpenApplication | Selector (string), Timeout (TimeSpan), CheckRunning (bool), Screen (int), X (int), Y (int), Width (int), Height (int), AnimateMove (bool), Result (out IElement) |
| ShowBalloonTip | Message (string), Title (string), Duration (TimeSpan), NotificationType (string) |
| StopOpenRPA | workflow (string), KillAll (bool), KillSelf (bool), Result (out int) |
| TypeText | Text (string), ClickDelay (TimeSpan) |

## OpenRPA.AviRecorder.Activities (assembly OpenRPA.AviRecorder)

`xmlns:p="clr-namespace:OpenRPA.AviRecorder.Activities;assembly=OpenRPA.AviRecorder"`

| Activity | Arguments |
| --- | --- |
| PlayRecording | Filename (string) |
| StartRecording | Codec (string), Folder (string), Quality (int) |
| StopRecording | XPath (string), Filename (out string) |

## OpenRPA.Database (assembly OpenRPA.Database)

`xmlns:p="clr-namespace:OpenRPA.Database;assembly=OpenRPA.Database"`

| Activity | Arguments |
| --- | --- |
| DatabaseScope | Timeout (TimeSpan), DataProvider (string), DataSource (string), ConnectionString (string) |
| ExecuteNonQuery | Query (string), Result (out int), CommandType (string), CommandTimeout (int) |
| ExecuteQuery | Query (string), DataTable (out DataTable), CommandType (string), CommandTimeout (int) |
| ExecuteScalar | Query (string), CommandType (string), CommandTimeout (int) |
| UpdateFromDataTable | TableName (string), DataTable (DataTable), Result (out int) |

## OpenRPA.Elis.Rossum (assembly OpenRPA.Elis.Rossum)

`xmlns:p="clr-namespace:OpenRPA.Elis.Rossum;assembly=OpenRPA.Elis.Rossum"`

| Activity | Arguments |
| --- | --- |
| Auth | Username (string), Password (string), Result (out string) |
| ExportFileData | Key (string), Queue (string), Fileurl (string), Result (out ExportResult) |
| GetFileStatus | Key (string), Fileurl (string), Result (out string) |
| GetQueues | Key (string), Results (out Queues[]) |
| UploadFile | Key (string), Queue (string), Filename (string), Result (out string) |
| WaitForFileStatus | Timeout (TimeSpan), Key (string), Fileurl (string), Status (string), Result (out string) |

## OpenRPA.Forms.Activities (assembly OpenRPA.Forms)

`xmlns:p="clr-namespace:OpenRPA.Forms.Activities;assembly=OpenRPA.Forms"`

| Activity | Arguments |
| --- | --- |
| InvokeForm | Form (string), EnableSkin (bool) |
| ShowNotification | Message (string), NotificationType (string) |

## OpenRPA.IE (assembly OpenRPA.IE)

`xmlns:p="clr-namespace:OpenRPA.IE;assembly=OpenRPA.IE"`

| Activity | Arguments |
| --- | --- |
| GetElement | XPath (string), Timeout (TimeSpan), MaxResults (int), MinResults (int), Selector (string), From (IEElement), Elements (out IEElement[]), WaitForReady (bool) |
| OpenURL | Url (string), FocusBrowser (bool) |

## OpenRPA.Image (assembly OpenRPA.Image)

`xmlns:p="clr-namespace:OpenRPA.Image;assembly=OpenRPA.Image"`

| Activity | Arguments |
| --- | --- |
| GetColor | OffsetX (int), OffsetY (int), Element (IElement), Result (out Color) |
| GetElement | Timeout (TimeSpan), Processname (string), CompareGray (bool), Threshold (double), MaxResults (int), MinResults (int), From (ImageElement), Elements (out ImageElement[]), Limit (Rectangle) |
| GetImage | FailOnNotFound (bool), Element (IElement), Result (out ImageElement), OffsetX (int), OffsetY (int), Width (int), Height (int) |
| GetText | WordLimit (string), Element (IElement), CaseSensitive (bool), Result (out ImageElement[]) |
| LoadFromFile | Filename (string), Result (out ImageElement) |
| PrintWindow | WindowName (string), Result (out ImageElement) |
| TakeScreenshot | Element (IElement), Result (out ImageElement), X (int), Y (int), Width (int), Height (int) |

## OpenRPA.Java (assembly OpenRPA.Java)

`xmlns:p="clr-namespace:OpenRPA.Java;assembly=OpenRPA.Java"`

| Activity | Arguments |
| --- | --- |
| GetElement | MaxResults (int), MinResults (int), Selector (string), From (JavaElement), Timeout (TimeSpan), Elements (out JavaElement[]) |

## OpenRPA.MSSpeech (assembly OpenRPA.MSSpeech)

`xmlns:p="clr-namespace:OpenRPA.MSSpeech;assembly=OpenRPA.MSSpeech"`

| Activity | Arguments |
| --- | --- |
| Speak | Text (string), Voice (string), Rate (int), Volume (int), Async (bool) |

## OpenRPA.NM (assembly OpenRPA.NM)

`xmlns:p="clr-namespace:OpenRPA.NM;assembly=OpenRPA.NM"`

| Activity | Arguments |
| --- | --- |
| CloseTab | Browser (string), CloseAll (bool) |
| ExecuteScript | Script (string), FrameId (int), Browser (string), Result (out object), Results (out object[]) |
| GetElement | MaxResults (int), MinResults (int), Timeout (TimeSpan), Selector (string), From (NMElement), Elements (out NMElement[]), WaitForReady (bool) |
| GetTab | Browser (string), Result (out NativeMessagingMessageTab), Results (out NativeMessagingMessageTab[]) |
| GetTable | xPath (string), Rowsxpath (string), Cellsxpath (string), Cellxpath (string), Headerrowsxpath (string), Headerrowxpath (string), HeaderRowIndex (int), Browser (string), Culture (string), SkipTypeCheck (bool), Result (out DataTable) |
| OpenURL | Url (string), Browser (string), NewTab (bool), UserDataFolderMode (string), UserDataFolderPath (string) |
| WaitForDownload | Event (out DetectorEvent), Timeout (TimeSpan) |

## OpenRPA.Office.Activities (assembly OpenRPA.Office)

`xmlns:p="clr-namespace:OpenRPA.Office.Activities;assembly=OpenRPA.Office"`

| Activity | Arguments |
| --- | --- |
| AddParagraph | Filename (string), Index (int), Text (string) |
| ClearRange | Cells (string) |
| CloseDocument | Filename (string), SaveChanges (bool) |
| CloseWorkbook | RemoveReadPassword (bool), ReadPassword (string), RemoveWritePassword (bool), WritePassword (string), Workbook (inout Workbook), Filename (string), SaveChanges (bool) |
| ExcelActivity | ReadPassword (string), WritePassword (string), SheetPassword (string), Filename (string), Worksheet (string), Visible (bool), Application (out Application), Workbook (inout Workbook), Application (inout Application) |
| ExportDocument | ReadPassword (string), WritePassword (string), RemoveReadPassword (bool), RemoveWritePassword (bool), Document (inout Document), Filename (string), SaveChanges (bool), Type (string) |
| ExportWorkbook | RemoveReadPassword (bool), ReadPassword (string), RemoveWritePassword (bool), WritePassword (string), Workbook (inout Workbook), Filename (string), SaveChanges (bool), Type (string) |
| GetMails | UnreadOnly (bool), Folder (string), MaxResults (int), Filter (string), Emails (out IEnumerable<email>) |
| GetParagraph | Filename (string), Index (int), Text (out string), Count (out int), MaxResults (int) |
| GetSelectedRange | RowAbsolute (bool), ColumnAbsolute (bool), External (bool), Range (out string) |
| InsertRange | Cell (string), Count (int), ShiftRight (bool) |
| MoveMailItem | Mail (email), Folder (string) |
| NewMailItem | UIAction (string), To (string), Account (string), CC (string), BCC (string), Subject (string), Body (string), HTMLBody (string), Attachments (string[]), EMail (out email) |
| ProtectWorksheet | DrawingObjects (bool), Contents (bool), Scenarios (bool), UserInterfaceOnly (bool), AllowFormattingCells (bool), AllowFormattingColumns (bool), AllowFormattingRows (bool), AllowInsertingColumns (bool), AllowInsertingRows (bool), AllowInsertingHyperlinks (bool), AllowDeletingColumns (bool), AllowDeletingRows (bool), AllowSorting (bool), AllowFiltering (bool), AllowUsingPivotTables (bool) |
| ReadCell | Cell (string), Formula (out string), Range (out Range) |
| ReadRange | UseHeaderRow (bool), ClearFormats (bool), GuessColumnType (bool), IgnoreEmptyRows (bool), Cells (string), DataTable (out DataTable), lastUsedRow (out int), lastUsedColumn (out string) |
| ReplyMailItem | Email (email), UIAction (string), ReplyAction (string), To (string), CC (string), BCC (string), Subject (string), Body (string), HTMLBody (string), Attachments (string[]), EMail (out email) |
| RunExcelMacro | Name (string), Parameters (IEnumerable<object>) |
| RunSlideShow | Filename (string), StartingSlide (int), EndingSlide (int), AdvanceTime (TimeSpan), KioskMode (bool), CloseAtEnd (bool) |
| SaveMailItem | EMail (email), Type (string), Filename (inout string), Folder (string) |
| SetParagraph | Filename (string), Index (int), Text (string) |
| UnprotectWorksheet | - |
| WriteCell | Cell (string), Value (TResult), Formula (string) |
| WriteRange | UseHeaderRow (bool), Cells (string), DataTable (DataTable) |

## OpenRPA.OpenFlowDB (assembly OpenRPA.OpenFlowDB)

`xmlns:p="clr-namespace:OpenRPA.OpenFlowDB;assembly=OpenRPA.OpenFlowDB"`

| Activity | Arguments |
| --- | --- |
| AssignOpenFlow | InitialRun (bool), WaitForCompleted (bool) |
| Count | QueryString (string), Collection (string) |
| DeleteFile | IgnoreErrors (bool), Filename (string), _id (string) |
| DeleteOne | IgnoreErrors (bool), Collection (string), Item (object), _id (string) |
| GetCredentials | Name (string), Username (out string), Password (out SecureString), UnsecurePassword (out string) |
| GetFile | Filename (string), _id (string), LocalPath (string), IgnorePath (bool) |
| GrantPermission | Item (Object), Result (out JObject), Read (bool), Update (bool), Delete (bool), EntityId (string), Name (string) |
| InsertOne | IgnoreErrors (bool), Type (string), Collection (string), Item (Object), EncryptFields (string) |
| InsertOrUpdateMany | IgnoreErrors (bool), Uniqueness (string), Type (string), Collection (string), Items (object[]), SkipResult (bool), EncryptFields (string) |
| InsertOrUpdateOne | IgnoreErrors (bool), Uniqeness (string), Uniqueness (string), Type (string), Collection (string), Item (Object), EncryptFields (string) |
| Query | IgnoreErrors (bool), QueryString (string), Collection (string), Projection (string), Orderby (string), Top (int), Skip (int), DataTable (out DataTable) |
| RemovePermission | Item (Object), Result (out JObject), EntityId (string), Name (string) |
| SaveFile | Filename (string), Path (string), Result (out string) |
| SetCredentials | Name (string), Username (string), Password (string) |
| UpdateFromDataTable | Uniqueness (string), Type (string), Collection (string), DataTable (DataTable), EncryptFields (string) |

## OpenRPA.SAP (assembly OpenRPA.SAP)

`xmlns:p="clr-namespace:OpenRPA.SAP;assembly=OpenRPA.SAP"`

| Activity | Arguments |
| --- | --- |
| ExecuteTransaction | SystemName (string), Path (string), TransactionCode (string) |
| GetElement | MaxResults (int), MinResults (int), Timeout (TimeSpan), Selector (string), From (SAPElement), FlatternGuiTree (bool), Elements (out SAPElement[]) |
| GetProperty | SystemName (string), Path (string), ActionName (string), Result (out string) |
| InvokeMethod | SystemName (string), Path (string), ActionName (string), Parameters (string), Result (out string) |
| Login | Host (string), Username (string), Password (string), Client (string), Language (string), SystemName (string) |
| SetProperty | SystemName (string), Path (string), ActionName (string), Parameters (string) |

## OpenRPA.Script (assembly OpenRPA.Script)

`xmlns:p="clr-namespace:OpenRPA.Script;assembly=OpenRPA.Script"`

| Activity | Arguments |
| --- | --- |
| PipInstall | Modules (string[]), Force (bool) |

## OpenRPA.Script.Activities (assembly OpenRPA.Script)

`xmlns:p="clr-namespace:OpenRPA.Script.Activities;assembly=OpenRPA.Script"`

| Activity | Arguments |
| --- | --- |
| InvokeCode | Code (string), Language (string), PipelineOutput (out PSObject>) |

## OpenRPA.TerminalEmulator (assembly OpenRPA.TerminalEmulator)

`xmlns:p="clr-namespace:OpenRPA.TerminalEmulator;assembly=OpenRPA.TerminalEmulator"`

| Activity | Arguments |
| --- | --- |
| GetText | Timeout (TimeSpan), WaitForKeyboard (bool), Field (int), String (int), Result (out string) |
| GetTextAt | Timeout (TimeSpan), WaitForKeyboard (bool), Row (int), Column (int), Length (int), Result (out string) |
| SendKey | Key (string), Timeout (TimeSpan), WaitForKeyboard (bool) |
| SendText | Text (string), Timeout (TimeSpan), WaitForKeyboard (bool) |
| SetText | Timeout (TimeSpan), WaitForKeyboard (bool), Field (int), Text (string) |
| TerminalSession | Timeout (TimeSpan), Hostname (string), TermType (string), Port (int), HideUI (bool), UseSSL (bool) |
| WaitForText | Timeout (TimeSpan), Found (bool), Throw (bool), Text (string) |

## OpenRPA.Utilities (assembly OpenRPA.Utilities)

`xmlns:p="clr-namespace:OpenRPA.Utilities;assembly=OpenRPA.Utilities"`

| Activity | Arguments |
| --- | --- |
| AddDataColumn | DataTable (DataTable), ColumnName (string) |
| AddDataRow | DataTable (DataTable), RowData (object[]) |
| CompressArchive | Path (string), Filename (string), CompressionLevel (int), IncludeBaseDirectory (bool), Overwrite (bool), Encoding (string) |
| CreateDataTable | DataTable (out DataTable), ColumnNames (string[]) |
| DeleteAllRows | DataTable (DataTable) |
| DeleteRow | Row (DataRow) |
| DownloadFile | URL (string), LocalPath (string), Overwrite (bool), IgnoreSecurity (bool), Username (string), Password (string) |
| ExpandArchive | Path (string), Filename (string), Overwrite (bool), Encoding (string) |
| GetCredentials | Name (string), Username (out string), Password (out SecureString), UnsecurePassword (out string) |
| JArrayToDataTable | JArray (JArray), DataTable (out DataTable) |
| KillProcess | ProcessName (string), AllSessions (bool) |
| Match | Input (string), Pattern (string), Result (out bool) |
| Matches | Input (string), Pattern (string), Results (out Match[]) |
| ReadCSV | Filename (string), Delimeter (string), UseHeaderRow (bool), DataTable (out DataTable) |
| ReadExcel | Filename (string), UseHeaderRow (bool), DataSet (out DataSet) |
| ReadJSON | Filename (string), DataTable (out DataTable) |
| ReadPDF | Filename (string), Password (string), Result (out PdfReader), AllText (out string) |
| Replace | Input (string), Pattern (string), Replacement (string), Result (out string) |
| SelectFile | IsSaveAs (bool), InitialDirectory (string), Title (string), DefaultExt (string), Filter (string), FilterIndex (int), CheckFileExists (bool), CheckPathExists (bool), Multiselect (bool), FileName (out string), FileNames (out string[]) |
| SelectFolder | ShowNewFolderButton (bool), RootFolder (string), Folder (out string) |
| SetAllRowsState | DataTable (DataTable), RowState (string) |
| SetAutoLogin | Username (string), Password (SecureString), UnsecurePassword (string), AutoLogonCount (int) |
| SetCredentials | Name (string), Username (string), Password (SecureString), UnsecurePassword (string) |
| StartProcess | Filename (string), Arguments (string), WorkingDirectory (string), WaitForExit (bool), WaitForExitTimeout (TimeSpan) |
| WriteCSV | Filename (string), DataTable (DataTable), IncludeHeader (bool), Delimeter (string) |
| WriteExcel | Filename (string), DataSet (DataSet), DataTable (DataTable), includeHeader (bool), Theme (string) |

## OpenRPA.Windows (assembly OpenRPA.Windows)

`xmlns:p="clr-namespace:OpenRPA.Windows;assembly=OpenRPA.Windows"`

| Activity | Arguments |
| --- | --- |
| CloseWindow | Element (UIElement), IgnoreErrors (bool) |
| GetElement | Timeout (TimeSpan), MaxResults (int), MinResults (int), Selector (string), From (IElement), ClearCache (bool), Interactive (bool), Elements (out UIElement[]) |
| GetWindows | IncludeHidden (bool), IncludeEmptyTitle (bool), Elements (out UIElement[]) |

## OpenRPA.WorkItems (assembly OpenRPA)

`xmlns:p="clr-namespace:OpenRPA.WorkItems;assembly=OpenRPA"`

| Activity | Arguments |
| --- | --- |
| AddWorkitem | wiqid (string), wiq (string), Name (string), Files (string[]), Workitem (out IWorkitem), Priority (int), NextRun (DateTime?), Success_wiq (string), Failed_wiq (string) |
| BulkAddWorkitems | wiqid (string), wiq (string), DataTable (DataTable), Priority (int), NextRun (DateTime?), Filefields (string[]), BulkSize (int), Success_wiq (string), Failed_wiq (string) |
| DeleteWorkitem | Workitem (IWorkitem) |
| PopWorkitem | wiqid (string), wiq (string), Workitem (out IWorkitem), Folder (string) |
| ThrowBusinessRuleException | Message (string) |
| UpdateWorkitem | Workitem (IWorkitem), State (string), Exception (Exception), Files (string[]), IgnoreMaxretries (bool), Success_wiq (string), Failed_wiq (string) |

## OpenRPA.WorkItems.Activities (assembly OpenRPA.WorkItems.Activities)

`xmlns:p="clr-namespace:OpenRPA.WorkItems.Activities;assembly=OpenRPA.WorkItems.Activities"`

| Activity | Arguments |
| --- | --- |
| AddWorkitem | wiqid (string), wiq (string), Name (string), Files (string[]), Workitem (out IWorkitem), Priority (int), NextRun (DateTime?), Success_wiq (string), Failed_wiq (string) |
| BulkAddWorkitems | wiqid (string), wiq (string), DataTable (DataTable), Priority (int), NextRun (DateTime?), Filefields (string[]), BulkSize (int), Success_wiq (string), Failed_wiq (string) |
| DeleteWorkitem | Workitem (IWorkitem) |
| PopWorkitem | wiqid (string), wiq (string), Workitem (out IWorkitem), Folder (string) |
| ThrowBusinessRuleException | Message (string) |
| UpdateWorkitem | Workitem (IWorkitem), State (string), Exception (Exception), Files (string[]), IgnoreMaxretries (bool), Success_wiq (string), Failed_wiq (string) |
