# OpenRPA workflow XAML

OpenRPA workflows are Windows Workflow Foundation (WF 4.5) XAML. The designer stores
them in the local LiteDB/filesystem store or in OpenFlow; `Export-OpenRPAWorkflow`
writes them to disk. A complete example is `OpenRPA.Snippets/ExcelLoop.xaml`.

Prefer building workflows in the OpenRPA designer. Hand-write or edit XAML only for
small, reviewable changes, and tell the user to open and save the file in the designer
afterwards: the designer regenerates view state, namespaces and debug symbols, and
`InvokeCode` refuses to run until its namespaces are saved by the designer.

## Skeleton

```xml
<Activity mc:Ignorable="sap sap2010 sads" x:Class="MyProcess"
 xmlns="http://schemas.microsoft.com/netfx/2009/xaml/activities"
 xmlns:mc="http://schemas.openxmlformats.org/markup-compatibility/2006"
 xmlns:sap="http://schemas.microsoft.com/netfx/2009/xaml/activities/presentation"
 xmlns:sap2010="http://schemas.microsoft.com/netfx/2010/xaml/activities/presentation"
 xmlns:sads="http://schemas.microsoft.com/netfx/2010/xaml/activities/debugger"
 xmlns:scg="clr-namespace:System.Collections.Generic;assembly=mscorlib"
 xmlns:sco="clr-namespace:System.Collections.ObjectModel;assembly=mscorlib"
 xmlns:sd="clr-namespace:System.Data;assembly=System.Data"
 xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml"
 xmlns:oa="clr-namespace:OpenRPA.Activities;assembly=OpenRPA"
 xmlns:ooa="clr-namespace:OpenRPA.Office.Activities;assembly=OpenRPA.Office">
  <TextExpression.NamespacesForImplementation>
    <sco:Collection x:TypeArguments="x:String">
      <x:String>System</x:String>
      <x:String>System.Data</x:String>
      <x:String>System.Linq</x:String>
      <x:String>OpenRPA</x:String>
      <x:String>OpenRPA.Office</x:String>
    </sco:Collection>
  </TextExpression.NamespacesForImplementation>
  <TextExpression.ReferencesForImplementation>
    <sco:Collection x:TypeArguments="AssemblyReference">
      <AssemblyReference>mscorlib</AssemblyReference>
      <AssemblyReference>System.Data</AssemblyReference>
      <AssemblyReference>OpenRPA</AssemblyReference>
      <AssemblyReference>OpenRPA.Interfaces</AssemblyReference>
      <AssemblyReference>OpenRPA.Office</AssemblyReference>
    </sco:Collection>
  </TextExpression.ReferencesForImplementation>
  <Sequence DisplayName="Main">
    <Sequence.Variables>
      <Variable x:TypeArguments="sd:DataTable" Name="dt" />
    </Sequence.Variables>
    <!-- activities -->
  </Sequence>
</Activity>
```

## XML namespace per module

| Module (assembly) | CLR namespace of its activities |
| --- | --- |
| OpenRPA | `OpenRPA.Activities` |
| OpenRPA.Windows | `OpenRPA.Windows` |
| OpenRPA.NM | `OpenRPA.NM` |
| OpenRPA.SAP | `OpenRPA.SAP` |
| OpenRPA.Office | `OpenRPA.Office.Activities` |
| OpenRPA.Utilities | `OpenRPA.Utilities` |
| OpenRPA.Script | `OpenRPA.Script.Activities` |
| OpenRPA.WorkItems | `OpenRPA.WorkItems.Activities` |
| OpenRPA.Image | `OpenRPA.Image` |

Declare as `xmlns:p="clr-namespace:<CLR namespace>;assembly=<assembly>"` and add the
assembly to `ReferencesForImplementation`. Re-check the namespace with
`grep -m1 '^namespace' <Module>/Activities/<Name>.cs` for anything not listed.

## Expressions and scopes

- Expressions are VB.NET in square brackets: `Cell="[&quot;B&quot; + index.ToString()]"`.
  Escape quotes as `&quot;` in attributes. Literal strings need no brackets.
- Scope activities (`GetElement`, `GetMails`, `ForEachDataRow`) hold an
  `ActivityAction` whose `DelegateInArgument` is the current item. In current code the
  default names are `item` for GetElement and GetMails and `row` for ForEachDataRow
  (older workflows may use `item` there too: use whatever name the file declares).
- Generic activities need `x:TypeArguments`, e.g.
  `<ooa:WriteCell x:TypeArguments="x:String" ...>`.
- Unused arguments are written as `="{x:Null}"` by the designer; omitting them is fine.

## Review checklist

- No hard-coded passwords, user names or machine paths that differ per robot.
- Every `GetElement` has a sensible `Timeout` and `MinResults` (0 when absence is OK).
- Business errors use `ThrowBusinessRuleException`; technical errors bubble up so the
  workitem goes to `retry`.
- Excel workbooks and SAP sessions are closed in a `Finally`/`TryCatch`.
- Reusable steps live in their own workflow, called with `InvokeOpenRPA`.
