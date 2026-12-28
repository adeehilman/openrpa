using System;
using System.Linq;
using System.Threading.Tasks;
using FlaUI.Core.AutomationElements;
using OpenRPA.Interfaces;
using OpenRPA.Windows;

namespace OpenRPA.UIKit.Designers
{
    public class IndicateResult
    {
        public string Selector { get; set; }
        public string Image { get; set; }
        public string ProcessPath { get; set; }
        public string Description { get; set; }
    }

    /// <summary>
    /// "Indicate target on screen" / "Indicate application" the way UiPath does it: OpenRPA hides,
    /// the element under the mouse is outlined, a click picks it, Esc cancels.
    /// Built on OpenRPA's own Windows recorder plugin (the same one the Select button in the
    /// selector window uses), so the selectors are normal OpenRPA Windows selectors.
    /// </summary>
    public static class Indicator
    {
        private static bool busy;

        /// <summary>
        /// Indicate a target inside a Use Application/Browser or SAP Logon: its window comes to the
        /// front (started first if the user agrees) and only elements of that application can be picked.
        /// Without a scope the whole screen can be picked.
        /// </summary>
        public static async void IndicateInScope(DesignScope scope, Action<IndicateResult> done)
        {
            if (busy) return;
            if (scope == null) { Indicate(false, done); return; }
            var name = string.IsNullOrEmpty(scope.DisplayName) ? "Use Application/Browser" : scope.DisplayName;
            if (!scope.IsIndicated)
            {
                System.Windows.MessageBox.Show("Click 'Indicate application' in '" + name + "' first. Then targets are picked inside that application.", "UIKit");
                return;
            }
            long window = 0;
            busy = true;
            try
            {
                window = await Task.Run(() => UIKitHelpers.Handle(scope.FindWindow(TimeSpan.FromSeconds(2))));
                if (window == 0 && scope.CanStart)
                {
                    var answer = System.Windows.MessageBox.Show("The application of '" + name + "' is not open. Open it now?\n\n" + scope.FilePath,
                        "UIKit", System.Windows.MessageBoxButton.YesNo);
                    if (answer != System.Windows.MessageBoxResult.Yes) return;
                    window = await Task.Run(() =>
                    {
                        scope.Start();
                        return UIKitHelpers.Handle(scope.FindWindow(TimeSpan.FromSeconds(30)));
                    });
                }
                if (window == 0)
                {
                    System.Windows.MessageBox.Show("The window of '" + name + "' was not found. Open "
                        + (scope.IsSap ? "the SAP connection" : "the application") + " and try again"
                        + (scope.IsSap ? "." : ", or edit its selector if the window title has changed."), "UIKit");
                    return;
                }
            }
            catch (Exception ex)
            {
                Log.Error("UIKit indicate: " + ex.ToString());
                System.Windows.MessageBox.Show("Indicate failed: " + ex.Message, "UIKit");
                return;
            }
            finally { busy = false; }
            Indicate(false, done, window);
        }

        /// <param name="windowMode">true: the picked element's top-level window is the result (Use Application/Browser).</param>
        /// <param name="done">Called on the UI thread with the result, or null when cancelled.</param>
        /// <param name="appWindow">Handle of the only application window to pick in, 0 = anywhere.</param>
        public static void Indicate(bool windowMode, Action<IndicateResult> done, long appWindow = 0)
        {
            if (busy) return;
            var plugin = Plugins.recordPlugins.FirstOrDefault(x => x.Name == "Windows");
            if (plugin == null)
            {
                System.Windows.MessageBox.Show("The OpenRPA Windows plugin is not loaded, so nothing can be indicated.", "UIKit");
                return;
            }
            busy = true;
            Interfaces.Overlay.OverlayWindow overlay = null;
            Action<IRecordPlugin, IRecordEvent> onMove = null;
            Action<IRecordPlugin, IRecordEvent> onAction = null;
            OpenRPA.Input.InputDriver.CancelEventHandler onCancel = null;
            bool finished = false;
            object gate = new object();

            Func<bool> cleanup = () =>
            {
                lock (gate)
                {
                    if (finished) return false;
                    finished = true;
                }
                plugin.OnUserAction -= onAction;
                plugin.OnMouseMove -= onMove;
                OpenRPA.Input.InputDriver.Instance.onCancel -= onCancel;
                OpenRPA.Input.InputDriver.Instance.CallNext = true;
                try { plugin.Stop(); } catch (Exception) { }
                if (overlay != null)
                {
                    var o = overlay;
                    GenericTools.RunUI(o, () => { try { o.Dispose(); } catch (Exception) { } });
                    overlay = null;
                }
                GenericTools.RunUI(() => GenericTools.Restore());
                busy = false;
                return true;
            };

            onMove = (sender, e) =>
            {
                try
                {
                    if (!plugin.ParseMouseMoveAction(ref e)) return;
                    if (overlay == null || e.Element == null) return;
                    var rect = e.Element.Rectangle;
                    var o = overlay;
                    if (windowMode || appWindow != 0)
                    {
                        var top = Win32Window.TopLevelAt(e.X, e.Y);
                        if (appWindow != 0 && !Win32Window.BelongsTo(top, appWindow))
                        {
                            // Outside the application: no outline, it cannot be picked.
                            GenericTools.RunUI(o, () => { try { o.Visible = false; } catch (Exception) { } });
                            return;
                        }
                        if (windowMode) rect = Win32Window.Bounds(top) ?? rect;
                    }
                    GenericTools.RunUI(o, () => { try { o.Visible = true; o.Bounds = rect; } catch (Exception) { } });
                }
                catch (Exception) { }
            };

            onAction = (sender, e) =>
            {
                e.ClickHandled = true;
                if (appWindow != 0 && !Win32Window.BelongsTo(Win32Window.TopLevelAt(e.X, e.Y), appWindow))
                {
                    System.Media.SystemSounds.Beep.Play(); // outside the application: keep indicating
                    return;
                }
                if (!cleanup()) return;
                var selector = e.Selector == null ? null : e.Selector.ToString();
                var element = e.Element;
                string processPath = null;
                try { if (e.Process != null) processPath = e.Process.MainModule.FileName; } catch (Exception) { }
                Task.Run(() =>
                {
                    IndicateResult result = null;
                    try
                    {
                        if (!string.IsNullOrEmpty(selector))
                        {
                            result = new IndicateResult { ProcessPath = processPath };
                            if (windowMode)
                            {
                                result.Selector = UIKitHelpers.WindowPart(selector);
                                var window = UIKitHelpers.FindWindow(result.Selector, TimeSpan.FromSeconds(2));
                                result.Image = window != null ? window.ImageString() : (element != null ? element.ImageString() : null);
                            }
                            else
                            {
                                result.Selector = selector;
                                result.Image = element != null ? element.ImageString() : null;
                            }
                            result.Description = UIKitHelpers.Describe(result.Selector, windowMode);
                        }
                    }
                    catch (Exception ex)
                    {
                        Log.Error("UIKit indicate: " + ex.ToString());
                    }
                    GenericTools.RunUI(() => done(result));
                });
            };

            onCancel = () =>
            {
                if (cleanup()) GenericTools.RunUI(() => done(null));
            };

            try
            {
                plugin.OnUserAction += onAction;
                if (Config.local.record_overlay) plugin.OnMouseMove += onMove;
                OpenRPA.Input.InputDriver.Instance.onCancel += onCancel;
                // Before minimizing: only the foreground process may bring another window to the front.
                if (appWindow != 0) Win32Window.Activate(appWindow);
                GenericTools.Minimize();
                // The picking click must not reach the application (it would press the button).
                OpenRPA.Input.InputDriver.Instance.CallNext = false;
                plugin.Start();
                if (Config.local.record_overlay)
                {
                    overlay = new Interfaces.Overlay.OverlayWindow(true)
                    {
                        BackColor = windowMode ? System.Drawing.Color.LightSkyBlue : System.Drawing.Color.PaleGreen,
                        Visible = true,
                        TopMost = true
                    };
                }
            }
            catch (Exception ex)
            {
                cleanup();
                Log.Error("UIKit indicate: " + ex.ToString());
                System.Windows.MessageBox.Show("Indicate failed: " + ex.Message, "UIKit");
            }
        }

        /// <summary>Open OpenRPA's selector window (the UI Explorer equivalent) on the current selector.</summary>
        public static IndicateResult Explore(string selectorJson, bool windowMode)
        {
            var selector = new WindowsSelector(string.IsNullOrWhiteSpace(selectorJson) ? "[{Selector: 'Windows'}]" : selectorJson);
            var win = new Interfaces.Selector.SelectorWindow("Windows", selector, null, 1);
            if (win.ShowDialog() != true) return null;
            var json = win.vm.json;
            var result = new IndicateResult { Selector = windowMode ? UIKitHelpers.WindowPart(json) : json };
            try
            {
                var last = win.vm.Selector.Last();
                if (last.Element != null && !windowMode) result.Image = last.Element.ImageString();
                if (windowMode)
                {
                    var window = UIKitHelpers.FindWindow(result.Selector, TimeSpan.FromSeconds(2));
                    if (window != null) result.Image = window.ImageString();
                }
            }
            catch (Exception ex) { Log.Debug("UIKit explorer image: " + ex.Message); }
            result.Description = UIKitHelpers.Describe(result.Selector, windowMode);
            return result;
        }
    }
}
