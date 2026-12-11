---
name: openrpa
description: Build, review and debug OpenRPA automations (Windows Workflow Foundation XAML) and extend this OpenRPA fork with new activities. Use whenever the task mentions OpenRPA, OpenFlow/OpenCore, WorkItems, a .xaml workflow for OpenRPA, SAP GUI / Excel / Outlook / browser automation in OpenRPA, migrating a UiPath process to OpenRPA, or adding an activity/plugin to this repository. Also use when the user describes a UiPath concept (Invoke VBA, UI Explorer, selectors, Orchestrator queue, Assistant) and the target platform is OpenRPA.
---

# OpenRPA

This repository is a fork of open-rpa/openrpa (version 1.4.x, MPL-2.0). OpenRPA is a
Windows-only RPA studio and robot built on WPF and Windows Workflow Foundation
(.NET Framework 4.6.2 / 4.8). Workflows are XAML files; activities are C# classes in
plugin projects (`OpenRPA.*`). OpenFlow (now released as OpenIAP OpenCore) is the
optional server that plays the role of UiPath Orchestrator.

This skill replaces UiPath-specific tooling such as `uip` and its skill packs. Never
emit UiPath XAML, UiPath activity names or `uip` commands for an OpenRPA task.

## How to work

1. Identify the task type and read only the matching reference:
   - Writing or reviewing a workflow → [references/activities.md](references/activities.md) and [references/workflow-xaml.md](references/workflow-xaml.md)
   - SAP, Excel/VBA, browser, Outlook, queue recipes → [references/recipes.md](references/recipes.md)
   - Migrating from UiPath → [references/uipath-mapping.md](references/uipath-mapping.md)
   - Running, scheduling, exporting, CI/CD, OpenFlow → [references/cli-and-openflow.md](references/cli-and-openflow.md)
   - Adding or changing an activity in this repo → [references/develop-activity.md](references/develop-activity.md)
2. When asked to create a workflow or sequence, follow "Creating a workflow" below.
3. Before claiming an activity or argument exists, confirm it in the source:
   `grep -n "InArgument\|OutArgument" <Module>/Activities/<Name>.cs`. The references
   were written from this repo's code, but the code is the authority.
4. State clearly what cannot be verified here: this container is Linux, so OpenRPA,
   SAP GUI, Excel, Outlook and browsers cannot be run. Anything you write must be
   tested on a Windows machine with OpenRPA installed.

## Creating a workflow

1. Start from the closest template in `templates/` and copy it to where the user wants
   the workflow (ask if unclear; a `workflows/` folder in the repo is a good default):

   | Template | Use for |
   | --- | --- |
   | `OutlookAttachmentsToExcel.xaml` | Mails from a folder with a filter → save attachments → move mail → Excel report |
   | `Performer_Workitems.xaml` | Loop over an OpenFlow workitem queue with success/retry reporting |
   | `SAP_Login_Transaction.xaml` | SAP login with credentials from Credential Manager, T-code, status bar check |
   | `InvokeVBA.xaml` | Library workflow: inject a VBA file into a workbook and run it |

2. Edit it, taking activity names, arguments, namespaces and assemblies from
   [references/activities.md](references/activities.md) and the rules in
   [references/workflow-xaml.md](references/workflow-xaml.md). Keep arguments lower case.
3. Validate every workflow you write or change, and fix all errors before handing it over:

   ```bash
   python3 -I .claude/skills/openrpa/scripts/validate_xaml.py path/to/Workflow.xaml
   ```

   The validator checks activity names, namespace/assembly, property names, content
   properties, generic type arguments and literal passwords. It cannot check VB
   expressions, selectors or runtime behaviour.
4. Tell the user what remains manual: import the file in OpenRPA (Import accepts `.xaml`),
   open and save it once in the designer, record selectors for browser/desktop/SAP
   elements, create credentials, and test on a Windows robot.

After upstream merges or new activities, regenerate the catalogs:

```bash
python3 -I .claude/skills/openrpa/scripts/gen_catalog.py . > .claude/skills/openrpa/references/catalog.json
python3 -I .claude/skills/openrpa/scripts/gen_activities.py .   # replace the tables in references/activities.md
```

## Non-negotiables

- Expressions inside workflows are **VB.NET** (the WF default), e.g. `[row("Name").ToString()]`.
- Never put passwords in a workflow. Use `GetCredentials` (Windows Credential Manager)
  or an OpenFlow entity with a restricted ACL.
- SAP automation needs SAP GUI Scripting enabled on server and client.
- Excel VBA injection needs "Trust access to the VBA project object model".
- Browser automation (NM activities) needs the OpenRPA browser extension in Chrome,
  Edge or Firefox. If extensions are restricted by Group Policy, recommend deploying it
  centrally via `ExtensionInstallForcelist` rather than per PC.
- Keep reusable pieces (Invoke VBA, SAP login, mail fetch) as separate workflows
  called with `InvokeOpenRPA`, the closest thing OpenRPA has to libraries.

## Known gaps versus UiPath (say so instead of inventing features)

- No Object Repository. Core OpenRPA has no fuzzy selector or anchors; this fork's
  `OpenRPA.UIKit` plugin adds UiPath-style Use Application/Browser, Click, Type Into,
  Get Text, Check App State and Keyboard Shortcuts with Strict/Fuzzy/Anchor targeting
  (Windows UI Automation only; see `OpenRPA.UIKit/README.md`). Without UIKit use `From`
  (search inside a parent element) and `*` wildcards in selector values.
- No native Invoke VBA: use the recipe in recipes.md.
- No Exchange/Graph mail activities: Outlook desktop (COM) only.
- No central credential vault equal to Orchestrator Credentials.
- `InvokeCode` (and PowerShell/Python activities) come from OpenRPA.Script, the optional
  installer feature "Generic Scripting support". If the toolbox has no OpenRPA.Script
  group, a workflow using it shows "Activity could not be loaded because of errors in
  the XAML". Ask the user, or prefer built-in activities: `StartProcess` to run
  `powershell.exe`/`python`, `InvokeMethod` for static .NET calls.
