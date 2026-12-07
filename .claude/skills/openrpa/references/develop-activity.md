# Adding an activity to this repository

Build and test on Windows with Visual Studio (WPF + .NET Framework 4.6.2/4.8,
`OpenRPA.sln`). The projects cannot be built or run in a Linux container; say so and
leave the build to the user.

## Where it goes

- Extend an existing module when the activity belongs to its domain
  (Excel/Outlook → `OpenRPA.Office`, SAP → `OpenRPA.SAP`, browser → `OpenRPA.NM`,
  general helpers → `OpenRPA.Utilities`).
- For team-specific activities, create a new class library (copy the shape of
  `OpenRPA.Utilities/OpenRPA.Utilities.csproj`, `TargetFramework` `net462`) and add it
  to `OpenRPA.sln` and the installer (`OpenRPA.wxs` / `openrpa.nsi`) if it ships with
  the MSI.

## How OpenRPA finds it

- `OpenRPA.Interfaces/Plugins.cs` loads every DLL in the OpenRPA folder and in the
  `extensions` folder under the projects directory.
- `OpenRPA/Views/wfToolbox.xaml.cs` adds to the toolbox every public, non-abstract
  type with a parameterless constructor that derives from `Activity`, `CodeActivity`,
  `AsyncCodeActivity`, `NativeActivity` (or implements `IActivityTemplateFactory`). The
  toolbox category is the assembly name. No registration file is needed.

## Pattern (copy `OpenRPA.Utilities/Activities/KillProcess*`)

1. `Activities/MyActivity.cs`:

```csharp
[Designer(typeof(MyActivityDesigner), typeof(System.ComponentModel.Design.IDesigner))]
[System.Drawing.ToolboxBitmap(typeof(ResFinder), "Resources.toolbox.myactivity.png")]
public class MyActivity : CodeActivity
{
    [RequiredArgument, Category("Input"), Description("...")]
    public InArgument<string> Path { get; set; }
    [Category("Output")]
    public OutArgument<string> Result { get; set; }
    protected override void Execute(CodeActivityContext context)
    {
        var path = Path.Get(context);
        Result.Set(context, "...");
    }
}
```

   Use `AsyncCodeActivity` or OpenRPA's `AsyncTaskCodeActivity` for long I/O. For a
   scope that loops over results, derive from `BreakableLoop` with an
   `ActivityAction<T>` body and implement `IActivityTemplateFactory.Create` to name the
   default `item` argument (see `OpenRPA.Office/Activities/GetMails.cs`).
2. `Activities/MyActivityDesigner.xaml(.cs)`: an `sap:ActivityDesigner` with
   `ExpressionTextBox` bindings to `ModelItem.<Argument>` (copy `KillProcessDesigner.xaml`).
3. Icons: `Resources/toolbox/myactivity.png` as `EmbeddedResource` and
   `Resources/designer/myactivity.png` as `Resource` in the `.csproj` (mirror the
   `killprocess.png` entries, including the `<None Remove=...>` lines).
4. Localised names and help: add `activity_myactivity*` keys to `Resources/strings.resx`
   and use `LocalizedDisplayName` / `LocalizedDescription` where the module already does.
5. Interop with Office or SAP: reuse the module's helpers (`officewrap`, `SAPhook`)
   rather than creating new COM instances.

## Candidate activities for this team

- `InvokeVBA` in `OpenRPA.Office`: inputs workbook (or `Workbook`), VBA file path,
  entry name, arguments; output result. Logic as in recipes.md section 2.
- SAP `GetTable`: read a GuiTableControl/GridView into a `DataTable`.
- `GetMails` with explicit From/Subject/date inputs that build the `Restrict` filter.
- A selector library activity that reads named selectors from an OpenFlow entity
  (a small stand-in for Object Repository).

## Licence

Files from upstream are MPL-2.0: modified upstream files must stay MPL-2.0 and their
source must be available to anyone you distribute the binaries to. New files in new
projects can carry your own licence.
