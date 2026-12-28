using System;
using System.Activities.Presentation.Model;
using System.Diagnostics;
using FlaUI.Core.AutomationElements;
using OpenRPA.Interfaces;
using OpenRPA.UIKit.Sap;

namespace OpenRPA.UIKit.Designers
{
    /// <summary>
    /// The Use Application/Browser or SAP Logon around an activity in the designer, so that
    /// Indicate and Highlight work in the same window the activity will use when it runs.
    /// </summary>
    public class DesignScope
    {
        public bool IsSap { get; private set; }
        public string DisplayName { get; private set; }
        public string Selector { get; private set; }
        public string FilePath { get; private set; }
        public string Arguments { get; private set; }
        public string ConnectionName { get; private set; }

        /// <summary>The nearest enclosing scope, or null. Call on the UI thread; the result holds plain values only.</summary>
        public static DesignScope Find(ModelItem item)
        {
            for (var parent = item == null ? null : item.Parent; parent != null; parent = parent.Parent)
            {
                bool sap = typeof(SAPLogon).IsAssignableFrom(parent.ItemType);
                if (!sap && !typeof(UseApplicationBrowser).IsAssignableFrom(parent.ItemType)) continue;
                var scope = new DesignScope { IsSap = sap, DisplayName = Read(parent, "DisplayName") };
                if (sap)
                {
                    scope.ConnectionName = Read(parent, "ConnectionName");
                }
                else
                {
                    scope.Selector = Read(parent, "Selector");
                    scope.FilePath = Read(parent, "FilePath");
                    scope.Arguments = Read(parent, "Arguments");
                }
                return scope;
            }
            return null;
        }

        private static string Read(ModelItem item, string name)
        {
            try { return item.GetValue<string>(name); } catch (Exception) { return null; }
        }

        /// <summary>false when the application was not indicated yet.</summary>
        public bool IsIndicated { get { return IsSap || !string.IsNullOrWhiteSpace(Selector); } }

        /// <summary>The window as it is open now, or null. Not for the UI thread: it searches.</summary>
        public AutomationElement FindWindow(TimeSpan timeout)
        {
            try
            {
                if (IsSap) return FindSapWindow();
                var window = UIKitHelpers.FindWindow(Selector, timeout);
                return window == null ? null : window.RawElement as AutomationElement;
            }
            catch (Exception ex)
            {
                Log.Debug("UIKit: scope window not found: " + ex.Message);
                return null;
            }
        }

        private AutomationElement FindSapWindow()
        {
            dynamic engine = SapGui.TryGetEngine();
            if (engine == null) return null;
            int connections = SapGui.Count(engine.Connections);
            for (int c = 0; c < connections; c++)
            {
                dynamic connection = engine.Connections.ElementAt(c);
                string description = "";
                try { description = (string)connection.Description; } catch (Exception) { }
                if (!string.Equals(description, (ConnectionName ?? "").Trim(), StringComparison.OrdinalIgnoreCase)) continue;
                if (SapGui.Count(connection.Children) == 0) continue;
                long hwnd = SapGui.WindowHandle(connection.Children.ElementAt(0));
                return UIKitHelpers.WindowFromHandle(hwnd);
            }
            return null;
        }

        public bool CanStart { get { return !IsSap && !string.IsNullOrWhiteSpace(FilePath); } }

        public void Start()
        {
            var psi = new ProcessStartInfo(FilePath, Arguments ?? "") { UseShellExecute = true };
            try { psi.WorkingDirectory = System.IO.Path.GetDirectoryName(FilePath); } catch (Exception) { }
            Process.Start(psi);
        }
    }
}
