using System;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Text;

namespace OpenRPA.UIKit
{
    /// <summary>Which application window is where, and which windows (dialogs, menus, dropdowns) belong to it.</summary>
    internal static class Win32Window
    {
        [StructLayout(LayoutKind.Sequential)]
        private struct POINT { public int X; public int Y; }

        [StructLayout(LayoutKind.Sequential)]
        private struct RECT { public int Left; public int Top; public int Right; public int Bottom; }

        private const uint GA_ROOT = 2;
        private const uint GA_ROOTOWNER = 3;
        private const int SW_RESTORE = 9;

        [DllImport("user32.dll")] private static extern IntPtr WindowFromPhysicalPoint(POINT point);
        [DllImport("user32.dll")] private static extern IntPtr GetAncestor(IntPtr hwnd, uint flags);
        [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(IntPtr hwnd, out int processId);
        [DllImport("user32.dll")] private static extern bool GetWindowRect(IntPtr hwnd, out RECT rect);
        [DllImport("user32.dll")] private static extern bool IsIconic(IntPtr hwnd);
        [DllImport("user32.dll")] private static extern bool ShowWindow(IntPtr hwnd, int command);
        [DllImport("user32.dll")] private static extern bool SetForegroundWindow(IntPtr hwnd);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern int GetClassName(IntPtr hwnd, StringBuilder name, int max);

        /// <summary>The top-level window at a screen point (click-through overlays are skipped), or 0.</summary>
        public static long TopLevelAt(int x, int y)
        {
            var hwnd = WindowFromPhysicalPoint(new POINT { X = x, Y = y });
            return hwnd == IntPtr.Zero ? 0 : GetAncestor(hwnd, GA_ROOT).ToInt64();
        }

        /// <summary>
        /// Is this window the application window, or one that belongs to it: a dialog it owns, or a
        /// menu / dropdown list of the same process (those often have no owner)?
        /// </summary>
        public static bool BelongsTo(long window, long appWindow)
        {
            if (window == 0 || appWindow == 0) return false;
            if (window == appWindow) return true;
            var hwnd = new IntPtr(window);
            var app = new IntPtr(appWindow);
            var root = GetAncestor(hwnd, GA_ROOT);
            if (root == app || GetAncestor(hwnd, GA_ROOTOWNER) == app) return true;
            var name = new StringBuilder(64);
            GetClassName(root == IntPtr.Zero ? hwnd : root, name, name.Capacity);
            var className = name.ToString();
            if (className != "#32768" && className != "ComboLBox") return false;
            int a, b;
            GetWindowThreadProcessId(hwnd, out a);
            GetWindowThreadProcessId(app, out b);
            return a != 0 && a == b;
        }

        public static Rectangle? Bounds(long window)
        {
            RECT r;
            if (window == 0 || !GetWindowRect(new IntPtr(window), out r)) return null;
            return Rectangle.FromLTRB(r.Left, r.Top, r.Right, r.Bottom);
        }

        /// <summary>Is this an SAP GUI session window (its fields are only visible to SAP GUI Scripting)?</summary>
        public static bool IsSapSession(long window)
        {
            var name = new StringBuilder(64);
            GetClassName(new IntPtr(window), name, name.Capacity);
            return name.ToString().StartsWith("SAP_FRONTEND_SESSION", StringComparison.OrdinalIgnoreCase);
        }

        public static string ProcessName(long window)
        {
            try
            {
                int id;
                GetWindowThreadProcessId(new IntPtr(window), out id);
                using (var process = System.Diagnostics.Process.GetProcessById(id)) return process.ProcessName;
            }
            catch (Exception) { return ""; }
        }

        /// <summary>Bring to the front; restores only when minimized, so a maximized window stays maximized.</summary>
        public static void Activate(long window)
        {
            if (window == 0) return;
            var hwnd = new IntPtr(window);
            if (IsIconic(hwnd)) ShowWindow(hwnd, SW_RESTORE);
            SetForegroundWindow(hwnd);
        }
    }
}
