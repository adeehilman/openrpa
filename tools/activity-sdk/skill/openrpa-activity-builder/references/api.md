# API you may use (OpenRPA Activity SDK)

Only these assemblies are referenced: .NET Framework 4.6.2 and the SDK `lib/` folder.

## Workflow Foundation basics (System.Activities)

```csharp
public class X : CodeActivity            { protected override void Execute(CodeActivityContext context) { ... } }
public class Y : CodeActivity<string>    { protected override string Execute(CodeActivityContext context) { ... } } // Result output
public class Z : NativeActivity          { protected override void Execute(NativeActivityContext context) { ... } }
InArgument<T>.Get(context); OutArgument<T>.Set(context, value);
[RequiredArgument]  // System.Activities: must be set in the designer
```

A scope with a body:

```csharp
public class MyScope : NativeActivity
{
    public MyScope() { Body = new System.Activities.Statements.Sequence { DisplayName = "Do" }; }
    [Browsable(false)] public Activity Body { get; set; }
    protected override void Execute(NativeActivityContext context)
    {
        // prepare...
        if (Body != null) context.ScheduleActivity(Body, OnDone);
    }
    private void OnDone(NativeActivityContext context, ActivityInstance completed) { /* clean up */ }
}
```

## OpenRPA.Interfaces

- `OpenRPA.Interfaces.Log.Debug(string)`, `.Information(string)`, `.Warning(string)`, `.Error(string)`, `.Output(string)` (Output shows in the designer's output panel).
- `OpenRPA.Interfaces.IElement`: an element other OpenRPA activities can use (output it as `OutArgument<IElement>`).
- `OpenRPA.UIElement` (namespace `OpenRPA`, add `using OpenRPA;`): wraps a FlaUI element. `new UIElement(flaElement)`, `.Value` (get/set text), `.Focus()`, `.Click(bool virtualClick, OpenRPA.Input.MouseButton button, int offsetX, int offsetY, bool doubleClick, bool animate)`, `.Rectangle`, `.Close()`.
- `OpenRPA.Interfaces.ElementNotFoundException(string message)`.

## OpenRPA.UIKit (designers, screen targets, application scope, SAP)

Designers:
- `OpenRPA.UIKit.Designers.AutoDesigner`: card built from the activity's Input/Output/Required properties and `Activity` properties.
- `OpenRPA.UIKit.Designers.TargetDesigner`: card with screenshot + "Indicate target on screen" / Selector / Highlight, for `UIKitTargetActivity` subclasses.

Screen-element activities: derive from `OpenRPA.UIKit.UIKitTargetActivity` (a NativeActivity). It already has
Selector, Timeout, Strict/Fuzzy/Anchor targeting, ContinueOnError, DelayBefore/After and `Element` output, finds
the target (inside an enclosing Use Application/Browser window when there is one) and calls:

```csharp
protected override void Run(NativeActivityContext context, ResolveResult target, UIKitAppScope scope)
// target.Element : FlaUI.Core.AutomationElements.AutomationElement (Properties.Name/AutomationId/ClassName/
//                  ControlType/IsEnabled .ValueOrDefault, BoundingRectangle, Patterns..., FindAllDescendants())
// target.Method  : "Strict" | "Fuzzy" | "Anchor"
// scope          : the enclosing Use Application/Browser or SAP Logon, or null
protected override bool TargetRequired => true; // override to false if the target is optional
```

Application scope: `OpenRPA.UIKit.UIKitAppScope.From(NativeActivityContext)` returns the enclosing
Use Application/Browser or SAP Logon scope (or null): `.Title`, `.ProcessId`, `.Hwnd`, `.SapSessionId`,
`.GetWindow()` (FlaUI AutomationElement). Only available from a `NativeActivity`.

SAP GUI Scripting (namespace `OpenRPA.UIKit.Sap`, static class `SapGui`, all COM objects are `dynamic`):
- `SapGui.GetEngine(TimeSpan timeout)` → GuiApplication; `SapGui.TryGetEngine()` (null if SAP Logon is not running).
- `SapGui.SessionFor(engine, string sessionId, UIKitAppScope scope, bool preferLoginScreen = false)` → the session to use (explicit id, else the enclosing SAP Logon / Use Application, else the active one).
- `SapGui.WaitWhileBusy(session, TimeSpan)`, `SapGui.Status(session, out string text)` → "S","W","E","A","I" or "", `SapGui.ThrowOnError(session, "what")`, `SapGui.TryFind(session, "wnd[0]/usr/...")` (null if missing), `SapGui.Program(session)`, `SapGui.Transaction(session)`, `SapGui.Focus(session)`, `SapGui.Plain(SecureString)`.
- Then use the SAP scripting API on the session: `session.FindById("wnd[0]/usr/ctxtVBAK-AUART").Text = "OR"`, `session.FindById("wnd[0]").SendVKey(0)`, tables `GuiTableControl` / `GuiGridView` (`.RowCount`, `.GetCellValue(row, "COLUMN")`).
- SAP activities must be `NativeActivity` (to read the scope).

## Newtonsoft.Json

`Newtonsoft.Json.JsonConvert.SerializeObject/DeserializeObject`, `Newtonsoft.Json.Linq.JObject.Parse(...)`.
