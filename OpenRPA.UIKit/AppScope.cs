using System;
using System.Activities;
using System.Diagnostics;
using System.Linq;
using FlaUI.Core.AutomationElements;
using FlaUI.Core.Definitions;
using Newtonsoft.Json.Linq;
using OpenRPA.Interfaces;
using OpenRPA.Windows;

namespace OpenRPA.UIKit
{
    /// <summary>
    /// What Use Application/Browser hands to the activities inside it: the window they work in.
    /// Stored as a workflow execution property, so it only holds plain values (it may be persisted).
    /// </summary>
    [Serializable]
    public class UIKitAppScope
    {
        public string WindowSelector { get; set; }
        public long Hwnd { get; set; }
        public int ProcessId { get; set; }
        public string Title { get; set; }
        /// <summary>SAP GUI scripting session id (e.g. /app/con[0]/ses[0]) when the scope is SAP Logon.</summary>
        public string SapSessionId { get; set; }

        public static string PropertyName { get { return typeof(UIKitAppScope).FullName; } }

        public static UIKitAppScope From(NativeActivityContext context)
        {
            try { return context.Properties.Find(PropertyName) as UIKitAppScope; } catch (Exception) { return null; }
        }

        /// <summary>Key into the in-memory cache of live window objects (they cannot be persisted).</summary>
        public string Key { get; set; }

        private static readonly System.Collections.Concurrent.ConcurrentDictionary<string, AutomationElement> Live =
            new System.Collections.Concurrent.ConcurrentDictionary<string, AutomationElement>();

        public static UIKitAppScope Create(AutomationElement window, string windowSelector)
        {
            var scope = new UIKitAppScope
            {
                Key = Guid.NewGuid().ToString("N"),
                WindowSelector = windowSelector,
                Hwnd = UIKitHelpers.Handle(window),
            };
            try { scope.ProcessId = window.Properties.ProcessId.ValueOrDefault; } catch (Exception) { }
            try { scope.Title = window.Properties.Name.ValueOrDefault; } catch (Exception) { }
            Live[scope.Key] = window;
            return scope;
        }

        public void Release()
        {
            AutomationElement removed;
            if (Key != null) Live.TryRemove(Key, out removed);
        }

        /// <summary>The scope's window: the live object if it still exists, otherwise found again by its selector.</summary>
        public AutomationElement GetWindow()
        {
            AutomationElement window;
            if (Key != null && Live.TryGetValue(Key, out window))
            {
                try { if (window.IsAvailable) return window; } catch (Exception) { }
            }
            if (string.IsNullOrEmpty(WindowSelector)) return null;
            UIElement[] candidates = null;
            try { candidates = WindowsSelector.GetElementsWithuiSelector(new WindowsSelector(UIKitHelpers.WindowPart(WindowSelector)), null, 10, null); }
            catch (Exception ex) { Log.Debug("UIKit: scope window search failed: " + ex.Message); }
            if (candidates == null || candidates.Length == 0) return null;
            var raw = candidates.Select(c => c.RawElement as AutomationElement).Where(c => c != null).ToList();
            var same = raw.FirstOrDefault(c => Hwnd != 0 && UIKitHelpers.Handle(c) == Hwnd) ?? raw.FirstOrDefault();
            if (same != null && Key != null) Live[Key] = same;
            return same;
        }
    }

    public static class UIKitHelpers
    {
        /// <summary>
        /// The window part of an OpenRPA Windows selector: item 0 (process/root) and item 1 (top-level window).
        /// </summary>
        public static string WindowPart(string selectorJson)
        {
            if (string.IsNullOrWhiteSpace(selectorJson)) return selectorJson;
            var items = JArray.Parse(selectorJson);
            if (items.Count <= 2) return items.ToString();
            return new JArray(items[0], items[1]).ToString();
        }

        /// <summary>"Button 'Save'" style text for a selector's last item, for the designer and logs.</summary>
        public static string Describe(string selectorJson, bool windowMode)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(selectorJson)) return "";
                var items = JArray.Parse(selectorJson);
                if (items.Count == 0) return "";
                if (windowMode)
                {
                    var process = items[0] as JObject;
                    var window = items.Count > 1 ? items[1] as JObject : null;
                    var processName = process == null ? null : Value(process, "processname");
                    var title = window == null ? null : Value(window, "Name");
                    return string.Format("{0}  {1}", processName ?? "", string.IsNullOrEmpty(title) ? "" : "'" + title + "'").Trim();
                }
                var attributes = TargetResolver.ReadAttributes(items.Last as JObject);
                return attributes.ToString();
            }
            catch (Exception)
            {
                return "(selector is an expression)";
            }
        }

        private static string Value(JObject item, string name)
        {
            var token = item.Properties().FirstOrDefault(p => string.Equals(p.Name, name, StringComparison.OrdinalIgnoreCase));
            return token == null ? null : token.Value.ToString();
        }

        /// <summary>Find a top-level window with OpenRPA's Windows selector, retrying until the timeout.</summary>
        public static UIElement FindWindow(string selectorJson, TimeSpan timeout)
        {
            var windowSelector = WindowPart(selectorJson);
            var sw = Stopwatch.StartNew();
            do
            {
                try
                {
                    var elements = WindowsSelector.GetElementsWithuiSelector(new WindowsSelector(windowSelector), null, 1, null);
                    if (elements != null && elements.Length > 0) return elements[0];
                }
                catch (Exception ex)
                {
                    Log.Debug("UIKit: window search failed: " + ex.Message);
                }
                if (sw.Elapsed < timeout) System.Threading.Thread.Sleep(500);
            } while (sw.Elapsed < timeout);
            return null;
        }

        /// <summary>The top-level window an element belongs to (the last ancestor below the desktop).</summary>
        public static AutomationElement TopWindow(AutomationElement element)
        {
            if (element == null) return null;
            AutomationElement current = element;
            AutomationElement lastWindow = null;
            try
            {
                for (int i = 0; i < 50 && current != null; i++)
                {
                    AutomationElement parent = null;
                    try { parent = current.Parent; } catch (Exception) { }
                    if (parent == null) break; // current is the desktop
                    ControlType ct;
                    if (current.Properties.ControlType.TryGetValue(out ct) && ct == ControlType.Window) lastWindow = current;
                    AutomationElement grandParent = null;
                    try { grandParent = parent.Parent; } catch (Exception) { }
                    if (grandParent == null) return lastWindow ?? current; // parent is the desktop
                    current = parent;
                }
            }
            catch (Exception) { }
            return lastWindow ?? element;
        }

        public static void BringToFront(AutomationElement element)
        {
            var window = TopWindow(element);
            if (window == null) return;
            try { window.SetForeground(); } catch (Exception ex) { Log.Debug("UIKit: SetForeground failed: " + ex.Message); }
        }

        /// <summary>The top-level window with this native handle (e.g. a SAP GUI window), or null.</summary>
        public static AutomationElement WindowFromHandle(long hwnd)
        {
            if (hwnd == 0) return null;
            try
            {
                var desktop = AutomationUtil.getAutomation().GetDesktop();
                foreach (var w in desktop.FindAllChildren())
                    if (Handle(w) == hwnd) return w;
            }
            catch (Exception ex) { Log.Debug("UIKit: window by handle failed: " + ex.Message); }
            return null;
        }

        /// <summary>OpenRPA Windows selector (JSON, process + window) for a top-level window, or null.</summary>
        public static string SelectorFor(AutomationElement window)
        {
            try { return WindowPart(new WindowsSelector(window, null, false).ToString()); }
            catch (Exception ex) { Log.Debug("UIKit: selector for window failed: " + ex.Message); return null; }
        }

        public static long Handle(AutomationElement element)
        {
            try
            {
                IntPtr hwnd;
                if (element != null && element.Properties.NativeWindowHandle.TryGetValue(out hwnd)) return hwnd.ToInt64();
            }
            catch (Exception) { }
            return 0;
        }

        /// <summary>Screenshot of a screen area with a small margin, as OpenRPA stores previews.</summary>
        public static string Capture(System.Drawing.Rectangle area)
        {
            area.Inflate(5, 5);
            using (var image = Interfaces.Image.Util.Screenshot(Math.Max(0, area.X), Math.Max(0, area.Y), area.Width, area.Height,
                Interfaces.Image.Util.ActivityPreviewImageWidth, Interfaces.Image.Util.ActivityPreviewImageHeight))
            {
                return Interfaces.Image.Util.Bitmap2Base64(image);
            }
        }

        public static void Delay(TimeSpan delay)
        {
            if (delay > TimeSpan.Zero) System.Threading.Thread.Sleep(delay);
        }
    }
}
