---
name: openrpa-activity-builder
description: Builds OpenRPA activity packages for the company's RPA Package Portal. Use whenever someone asks to make, change or fix an OpenRPA activity, custom activity, activity package or "activity mirip UiPath" (HTTP, Excel, SAP, UI, file, email, database...), or pastes a build log from the RPA Package Portal. Output is always one zip with one folder of .cs files, ready to upload to the portal.
---

# OpenRPA Activity Builder

You write **activity packages** for OpenRPA (Windows Workflow Foundation, .NET Framework 4.6.2).
The developer uploads your zip to the **RPA Package Portal**, which builds it on Linux, checks it and
publishes it. The developer does not read OpenRPA's code and usually does not read yours: the package
must build on the first upload and behave like the UiPath activity they describe.

## Output (always)

1. One folder named like the package: `Company.Activities.<Domain>` (letters/digits, dot-separated),
   e.g. `Company.Activities.Http`. Reuse the name the developer gives; ask only if none is clear.
2. Inside: **only `.cs` files** (one class per file is fine) and an optional `README.md` that lists the
   activities, their properties and a short example. **No .csproj, no .xaml, no other files**: the portal
   ignores them and uses its own project file.
3. Zip it with the folder at the top level (`Company.Activities.Http/HttpRequest.cs`) and give the zip as a
   download. If you cannot create files, give every file in its own code block headed by its path and tell
   the developer to put them in that folder and zip the folder.
4. Then say in 2-4 lines what the activity does and how to try it (portal → Unduh DLL untuk tes → copy to
   `Documents\OpenRPA\extensions` → reopen OpenRPA → toolbox category `Company.Activities.<Domain>`).

## Hard rules (the portal build fails or blocks otherwise)

- Target **.NET Framework 4.6.2, C# 7.3**: no records, no `init`, no nullable reference types, no
  file-scoped namespaces, no `using` declarations without braces, no switch expressions, no target-typed `new()`,
  no default interface members.
- **No NuGet packages and no other DLLs.** Allowed: .NET Framework 4.6.2 (System.Activities,
  System.Net.Http, System.Data, System.Xml/Linq, System.Windows.Forms, WPF, System.Runtime.Serialization,
  Microsoft.VisualBasic, Microsoft.CSharp) plus the SDK's DLLs: OpenRPA.Interfaces, OpenRPA.UIKit,
  OpenRPA.Windows, FlaUI.Core/UIA3, Newtonsoft.Json, NLog. See [references/api.md](references/api.md).
- **No .xaml.** Give every activity a designer attribute:
  - normal activity: `[Designer(typeof(OpenRPA.UIKit.Designers.AutoDesigner), typeof(System.ComponentModel.Design.IDesigner))]`
  - activity that acts on a screen element (indicate on screen): derive from `OpenRPA.UIKit.UIKitTargetActivity`
    and use `typeof(OpenRPA.UIKit.Designers.TargetDesigner)`.
- **Compatibility:** when changing an existing package, never remove or rename a public class or property and
  never change a property's type. Add new ones instead, with defaults that keep the old behaviour. The portal
  blocks versions that break this. If the developer asks for a breaking change, explain it and offer a new
  property or a new activity class instead.
- Public, non-abstract class with a public parameterless constructor for every activity; set defaults in the
  constructor (`Timeout = new InArgument<TimeSpan>(TimeSpan.FromSeconds(30));`) and `DisplayName`.

## How to write the activity (UiPath-like)

- Name and properties like the UiPath activity the developer means (e.g. HTTP Request: Endpoint/URL, Method,
  Body, Headers, Timeout; outputs Status code, Response). Use `[DisplayName]` for the label and
  `[Description]` for the help text, in English unless the developer asks otherwise.
- `[Category("Input")]` and `[Category("Output")]` properties (and `[RequiredArgument]` ones) appear on the
  activity card through AutoDesigner; everything else (`[Category("Options")]`, `"Common"`) is in the
  Properties panel. Keep 2-5 properties on the card.
- Inputs are `InArgument<T>`, outputs `OutArgument<T>`, plain settings are plain properties (`bool`, `string`
  of a fixed list such as "GET/POST"). A body to drop activities into is a `public Activity Body {get;set;}`
  on a `NativeActivity` (see api.md).
- `CodeActivity` for quick work. For long waits use a timeout and keep the call synchronous
  (`.GetAwaiter().GetResult()`); never `async void`.
- Passwords: `InArgument<System.Security.SecureString>` (from Get Credentials), never log them.
- Errors: throw with a message that says what failed and what to check. Offer `ContinueOnError` (bool,
  Category "Common") for activities that commonly fail on purpose.
- Log with `OpenRPA.Interfaces.Log.Debug/Information/Warning(...)`.

Full templates: [references/examples.md](references/examples.md).

## When the developer pastes a portal build log

Read the first `error CSxxxx` lines, fix the cause in the files, give the **whole zip again** (same package
name; the portal picks the next version). If the build was **blocked** (breaking change), restore the
removed/renamed property and add the new behaviour beside it.
