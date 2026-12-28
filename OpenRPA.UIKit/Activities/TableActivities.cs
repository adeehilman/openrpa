using System;
using System.Activities;
using System.ComponentModel;
using System.Data;
using System.Diagnostics;
using System.Linq;
using OpenRPA.Interfaces;
using OpenRPA.UIKit.Sap;

namespace OpenRPA.UIKit
{
    /// <summary>Like UiPath's Extract Table Data for desktop apps: indicate a table, grid or list, get a DataTable.</summary>
    [DisplayName("Extract Table Data")]
    [Description("Reads a table, grid or list indicated on screen into a DataTable. Use 'Preview data' in the activity to check the columns. For web pages use OpenRPA.NM Get Table; for SAP grids use SAP Get Table.")]
    [Designer(typeof(Designers.ExtractTableDesigner), typeof(System.ComponentModel.Design.IDesigner))]
    public class ExtractTableData : UIKitTargetActivity
    {
        public ExtractTableData()
        {
            DisplayName = "Extract Table Data";
            MaxRows = new InArgument<int>(0);
        }

        [Category("Options")]
        [DisplayName("Max rows")]
        [Description("0 = all rows.")]
        public InArgument<int> MaxRows { get; set; }

        [Category("Options")]
        [DisplayName("First row is header")]
        [Description("Use the first row as column names (for tables that show no header).")]
        public bool FirstRowIsHeader { get; set; }

        [Category("Output")]
        [DisplayName("Data table")]
        public OutArgument<DataTable> Result { get; set; }

        internal static DataTable Read(ResolveResult target, int maxRows, bool firstRowIsHeader, out string method)
        {
            if (target.Sap == null) return TableExtractor.Extract(target.Element, maxRows, firstRowIsHeader, out method);
            method = "SAP";
            return new SAPGetTable().Read(target.Sap.Session, target.Sap.RawElement, target.Sap.Id, maxRows, TimeSpan.FromSeconds(120));
        }

        protected override void Run(NativeActivityContext context, ResolveResult target, UIKitAppScope scope)
        {
            string method;
            var table = Read(target, MaxRows == null ? 0 : MaxRows.Get(context), FirstRowIsHeader, out method);
            if (table.Columns.Count == 0)
                throw new InvalidOperationException("Extract Table Data: no rows or columns found in " + target.Attributes + ". Indicate the table/grid itself, not a cell.");
            Result.Set(context, table);
            Log.Information(string.Format("Extract Table Data: {0} rows x {1} columns ({2})", table.Rows.Count, table.Columns.Count, method));
        }
    }

    /// <summary>
    /// Reads an SAP GUI grid (ALV GridView) or table control into a DataTable through SAP GUI Scripting,
    /// scrolling as needed so rows that are not on screen are read too.
    /// </summary>
    [DisplayName("SAP Get Table")]
    [Description("Reads an SAP ALV grid or table control into a DataTable. Put it inside SAP Logon or a Use Application/Browser on the SAP window.")]
    [Designer(typeof(Designers.AutoDesigner), typeof(System.ComponentModel.Design.IDesigner))]
    public class SAPGetTable : NativeActivity
    {
        public SAPGetTable()
        {
            DisplayName = "SAP Get Table";
            UseColumnTitles = true;
            MaxRows = new InArgument<int>(0);
            Timeout = new InArgument<TimeSpan>(TimeSpan.FromSeconds(120));
        }

        [RequiredArgument]
        [Category("Input")]
        [DisplayName("Table id")]
        [Description("Scripting id of the grid or table, e.g. \"wnd[0]/usr/cntlGRID1/shellcont/shell\" or \"wnd[0]/usr/tblSAPMV45ATCTRL_U_ERF_AUFTRAG\" (SAP GUI: Script Recording, or the SAP GUI Scripting Tracker).")]
        public InArgument<string> TableId { get; set; }

        [Category("Input")]
        [DisplayName("Session id")]
        [Description("Empty = the session of the enclosing SAP Logon / Use Application.")]
        public InArgument<string> SessionId { get; set; }

        [Category("Options")]
        [DisplayName("Use column titles")]
        [Description("Column names from the visible titles (e.g. 'Material'); off = technical names (e.g. 'MATNR').")]
        public bool UseColumnTitles { get; set; }

        [Category("Options")]
        [DisplayName("Max rows")]
        [Description("0 = all rows.")]
        public InArgument<int> MaxRows { get; set; }

        [Category("Common")]
        public InArgument<TimeSpan> Timeout { get; set; }

        [Category("Output")]
        [DisplayName("Data table")]
        public OutArgument<DataTable> Result { get; set; }

        protected override void Execute(NativeActivityContext context)
        {
            var id = (TableId.Get(context) ?? "").Trim();
            if (id.Length == 0) throw new ArgumentException("SAP Get Table: Table id is empty");
            int max = MaxRows == null ? 0 : MaxRows.Get(context);
            var timeout = Timeout == null ? TimeSpan.FromSeconds(120) : Timeout.Get(context);
            dynamic engine = SapGui.GetEngine(TimeSpan.FromSeconds(5));
            dynamic session = SapGui.SessionFor(engine, SessionId.Get(context), UIKitAppScope.From(context));
            dynamic obj = SapGui.TryFind(session, id);
            if (obj == null) throw new ArgumentException("SAP Get Table: '" + id + "' not found on the current screen");
            DataTable table = Read(session, obj, id, max, timeout);
            Result.Set(context, table);
            Log.Information(string.Format("SAP Get Table: {0} rows x {1} columns from {2}", table.Rows.Count, table.Columns.Count, id));
        }

        internal DataTable Read(dynamic session, dynamic obj, string id, int max, TimeSpan timeout)
        {
            string type = "", subType = "";
            try { type = (string)obj.Type; } catch (Exception) { }
            try { subType = (string)obj.SubType; } catch (Exception) { }

            if (subType == "GridView") return ReadGrid(obj, max, timeout);
            if (type == "GuiTableControl") return ReadTableControl(session, obj, id, max, timeout);
            throw new ArgumentException("SAP Get Table: '" + id + "' is a " + type + (subType == "" ? "" : "/" + subType) + ", not an ALV grid (GuiShell/GridView) or table control (GuiTableControl)");
        }

        private DataTable ReadGrid(dynamic grid, int max, TimeSpan timeout)
        {
            int columns = (int)grid.ColumnCount;
            var technical = new string[columns];
            dynamic order = grid.ColumnOrder;
            for (int c = 0; c < columns; c++) technical[c] = (string)order.ElementAt(c);
            var titles = technical.Select(n =>
            {
                if (!UseColumnTitles) return n;
                try { return (string)grid.GetDisplayedColumnTitle(n); } catch (Exception) { return n; }
            }).ToList();
            var table = TableExtractor.NewTable(TableExtractor.Normalize(titles));
            int rows = (int)grid.RowCount;
            if (max > 0) rows = Math.Min(rows, max);
            int visible = 1;
            try { visible = Math.Max(1, (int)grid.VisibleRowCount); } catch (Exception) { }
            var sw = Stopwatch.StartNew();
            for (int r = 0; r < rows; r++)
            {
                // ALV loads rows lazily: scroll so the row is loaded before reading it.
                if (r % visible == 0) { try { grid.FirstVisibleRow = r; } catch (Exception) { } }
                var values = new object[columns];
                for (int c = 0; c < columns; c++)
                {
                    try { values[c] = (string)grid.GetCellValue(r, technical[c]); } catch (Exception) { values[c] = ""; }
                }
                table.Rows.Add(values);
                if (sw.Elapsed > timeout) throw new TimeoutException("SAP Get Table: still reading after " + timeout + " (" + r + " rows). Raise Timeout or set Max rows.");
            }
            return table;
        }

        private DataTable ReadTableControl(dynamic session, dynamic tbl, string id, int max, TimeSpan timeout)
        {
            int columns = (int)tbl.Columns.Count;
            var names = new System.Collections.Generic.List<string>();
            for (int c = 0; c < columns; c++)
            {
                dynamic col = tbl.Columns.ElementAt(c);
                string name = "";
                try { name = UseColumnTitles ? (string)col.Title : (string)col.Name; } catch (Exception) { }
                if (string.IsNullOrEmpty(name)) { try { name = (string)col.Name; } catch (Exception) { } }
                names.Add(name);
            }
            var table = TableExtractor.NewTable(TableExtractor.Normalize(names));
            int rows = (int)tbl.RowCount;
            if (max > 0) rows = Math.Min(rows, max);
            int visible = Math.Max(1, (int)tbl.VisibleRowCount);
            var sw = Stopwatch.StartNew();
            for (int start = 0; start < rows; start += visible)
            {
                // Scrolling a table control rebuilds it: find it again after each scroll.
                try { tbl.VerticalScrollbar.Position = start; SapGui.WaitWhileBusy(session, timeout); tbl = session.FindById(id); } catch (Exception) { }
                int count = Math.Min(visible, rows - start);
                for (int r = 0; r < count; r++)
                {
                    var values = new object[columns];
                    bool any = false;
                    for (int c = 0; c < columns; c++)
                    {
                        string v = "";
                        try { v = (string)tbl.GetCell(r, c).Text; } catch (Exception) { }
                        values[c] = v;
                        if (!string.IsNullOrWhiteSpace(v)) any = true;
                    }
                    if (any) table.Rows.Add(values);
                }
                if (sw.Elapsed > timeout) throw new TimeoutException("SAP Get Table: still reading after " + timeout + ". Raise Timeout or set Max rows.");
            }
            return table;
        }
    }
}
