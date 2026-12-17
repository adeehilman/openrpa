using System;
using System.Collections.Generic;
using System.Data;
using System.Linq;
using FlaUI.Core.AutomationElements;
using FlaUI.Core.Definitions;
using OpenRPA.Interfaces;

namespace OpenRPA.UIKit
{
    /// <summary>
    /// Reads a table, grid or list on screen into a DataTable, like UiPath's Extract Table Data.
    /// Tries, in order: the UI Automation Grid/Table patterns (WPF DataGrid, ListView in details view,
    /// most modern grids), OpenRPA's own WinForms DataGridView reader, then rows/cells found as child
    /// elements (DataItem/ListItem rows). All cells are text.
    /// </summary>
    public static class TableExtractor
    {
        public static DataTable Extract(AutomationElement element, int maxRows, bool firstRowIsHeader, out string method)
        {
            method = "";
            var table = FromGridPattern(element, maxRows);
            if (table != null) { method = "Grid pattern"; return Finish(table, firstRowIsHeader); }
            try
            {
                var viaOpenRPA = new UIElement(element).AsDataTable();
                if (viaOpenRPA != null && viaOpenRPA.Columns.Count > 0 && viaOpenRPA.Rows.Count > 0)
                {
                    method = "DataGridView";
                    var copy = Normalize(viaOpenRPA.Columns.Cast<DataColumn>().Select(c => c.ColumnName).ToList());
                    var t = NewTable(copy);
                    foreach (DataRow r in viaOpenRPA.Rows)
                    {
                        if (maxRows > 0 && t.Rows.Count >= maxRows) break;
                        t.Rows.Add(r.ItemArray.Select(v => v == null ? "" : v.ToString()).Cast<object>().ToArray());
                    }
                    return Finish(t, firstRowIsHeader);
                }
            }
            catch (Exception ex) { Log.Debug("Extract Table: DataGridView reader failed: " + ex.Message); }
            table = FromChildren(element, maxRows);
            if (table != null) { method = "Rows and cells"; return Finish(table, firstRowIsHeader); }
            method = "none";
            return new DataTable();
        }

        private static DataTable Finish(DataTable t, bool firstRowIsHeader)
        {
            if (!firstRowIsHeader || t.Rows.Count == 0) return t;
            var names = Normalize(t.Rows[0].ItemArray.Select(v => v == null ? "" : v.ToString()).ToList());
            var result = NewTable(names);
            for (int i = 1; i < t.Rows.Count; i++) result.Rows.Add(t.Rows[i].ItemArray);
            return result;
        }

        public static List<string> Normalize(List<string> names)
        {
            var used = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var result = new List<string>();
            for (int i = 0; i < names.Count; i++)
            {
                var n = (names[i] ?? "").Trim();
                if (n.Length == 0) n = "Column" + (i + 1);
                var unique = n; int k = 2;
                while (used.Contains(unique)) unique = n + "_" + k++;
                used.Add(unique);
                result.Add(unique);
            }
            return result;
        }

        public static DataTable NewTable(List<string> columns)
        {
            var t = new DataTable("Table");
            foreach (var c in columns) t.Columns.Add(c, typeof(string));
            return t;
        }

        public static string Text(AutomationElement e)
        {
            if (e == null) return "";
            try
            {
                if (e.Patterns.Value.IsSupported)
                {
                    var v = e.Patterns.Value.Pattern.Value.ValueOrDefault;
                    if (!string.IsNullOrEmpty(v)) return v;
                }
            }
            catch (Exception) { }
            try
            {
                var name = e.Properties.Name.ValueOrDefault;
                if (!string.IsNullOrEmpty(name)) return name;
            }
            catch (Exception) { }
            try
            {
                // e.g. a cell that wraps a TextBlock
                var child = e.FindFirstChild();
                if (child != null) return Text(child);
            }
            catch (Exception) { }
            return "";
        }

        private static DataTable FromGridPattern(AutomationElement element, int maxRows)
        {
            try
            {
                if (!element.Patterns.Grid.IsSupported) return null;
                var grid = element.Patterns.Grid.Pattern;
                int rows = grid.RowCount.ValueOrDefault, cols = grid.ColumnCount.ValueOrDefault;
                if (cols <= 0) return null;
                var headers = new List<string>();
                try
                {
                    if (element.Patterns.Table.IsSupported)
                    {
                        var h = element.Patterns.Table.Pattern.ColumnHeaders.ValueOrDefault;
                        if (h != null) headers = h.Select(Text).ToList();
                    }
                }
                catch (Exception) { }
                while (headers.Count < cols) headers.Add("");
                var t = NewTable(Normalize(headers.Take(cols).ToList()));
                for (int r = 0; r < rows; r++)
                {
                    if (maxRows > 0 && t.Rows.Count >= maxRows) break;
                    var values = new object[cols];
                    for (int c = 0; c < cols; c++)
                    {
                        try { values[c] = Text(grid.GetItem(r, c)); } catch (Exception) { values[c] = ""; }
                    }
                    t.Rows.Add(values);
                }
                return t;
            }
            catch (Exception ex)
            {
                Log.Debug("Extract Table: grid pattern failed: " + ex.Message);
                return null;
            }
        }

        private static DataTable FromChildren(AutomationElement element, int maxRows)
        {
            try
            {
                var children = element.FindAllChildren();
                var headerRow = children.FirstOrDefault(c => Is(c, ControlType.Header));
                var rows = children.Where(c => Is(c, ControlType.DataItem) || Is(c, ControlType.ListItem) || Is(c, ControlType.TreeItem) || Is(c, ControlType.Custom)).ToList();
                if (rows.Count == 0) return null;
                var cellRows = rows.Take(maxRows > 0 ? maxRows : int.MaxValue)
                    .Select(r => { var cells = r.FindAllChildren(); return cells.Length == 0 ? new List<string> { Text(r) } : cells.Select(Text).ToList(); })
                    .ToList();
                int cols = cellRows.Max(r => r.Count);
                var headers = headerRow != null ? headerRow.FindAllChildren().Select(Text).ToList() : new List<string>();
                while (headers.Count < cols) headers.Add("");
                var t = NewTable(Normalize(headers.Take(cols).ToList()));
                foreach (var r in cellRows)
                {
                    var values = new object[cols];
                    for (int c = 0; c < cols; c++) values[c] = c < r.Count ? r[c] : "";
                    t.Rows.Add(values);
                }
                return t;
            }
            catch (Exception ex)
            {
                Log.Debug("Extract Table: child rows failed: " + ex.Message);
                return null;
            }
        }

        private static bool Is(AutomationElement e, ControlType type)
        {
            try { ControlType ct; return e.Properties.ControlType.TryGetValue(out ct) && ct == type; } catch (Exception) { return false; }
        }
    }
}
