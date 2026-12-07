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
2. Before claiming an activity or argument exists, confirm it in the source:
   `grep -n "InArgument\|OutArgument" <Module>/Activities/<Name>.cs`. The references
   were written from this repo's code, but the code is the authority.
3. State clearly what cannot be verified here: this container is Linux, so OpenRPA,
   SAP GUI, Excel, Outlook and browsers cannot be run. Anything you write must be
   tested on a Windows machine with OpenRPA installed.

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

- No visual anchor ("Anchor Base"), no fuzzy selector, no Object Repository.
  Available instead: `From` (search inside a parent element) and `*` wildcards in
  selector values.
- No native Invoke VBA: use the recipe in recipes.md.
- No Exchange/Graph mail activities: Outlook desktop (COM) only.
- No central credential vault equal to Orchestrator Credentials.
