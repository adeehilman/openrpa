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
            object sapSession = null;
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
                // Connect to SAP now: it may ask "a script is attaching", and once indicating clicks are held back.
                if (Win32Window.IsSapSession(window))
                    sapSession = await Task.Run(() => Sap.SapTarget.SessionOf(window));
            }
            catch (Exception ex)
            {
                Log.Error("UIKit indicate: " + ex.ToString());
                System.Windows.MessageBox.Show("Indicate failed: " + ex.Message, "UIKit");
                return;
            }
            finally { busy = false; }
            Indicate(false, done, window, sapSession);
        }

        /// <param name="windowMode">true: the picked element's top-level window is the result (Use Application/Browser).</param>
        /// <param name="done">Called on the UI thread with the result, or null when cancelled.</param>
        /// <param name="appWindow">Handle of the only application window to pick in, 0 = anywhere.</param>
        /// <param name="sapSession">Scripting session of appWindow when it is an SAP window and already known.</param>
        public static void Indicate(bool windowMode, Action<IndicateResult> done, long appWindow = 0, object sapSession = null)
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
            // SAP windows seen while indicating → their scripting session (null: not an SAP session window).
            var sapSessions = new System.Collections.Concurrent.ConcurrentDictionary<long, object>();
            if (sapSession != null) sapSessions[appWindow] = sapSession;
            string sapProblem = null;
            Func<long, int, int, Sap.SapElement> sapAt = (window, x, y) =>
            {
                if (windowMode || window == 0) return null;
                var session = sapSessions.GetOrAdd(window, w =>
                {
                    if (Win32Window.ProcessName(w).IndexOf("sap", StringComparison.OrdinalIgnoreCase) < 0) return null;
                    object found = null;
                    try { found = Sap.SapTarget.SessionOf(w); }
                    catch (Exception ex) { Log.Warning("UIKit indicate: " + ex.Message); }
                    if (found == null && Win32Window.IsSapSession(w))
                        sapProblem = "The fields of this SAP window cannot be read. " + Sap.SapGui.ScriptingHelp;
                    return found;
                });
                return session == null ? null : Sap.SapTarget.At(session, x, y);
            };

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
                    var top = Win32Window.TopLevelAt(e.X, e.Y);
                    if (appWindow != 0 && !Win32Window.BelongsTo(top, appWindow))
                    {
                        // Outside the application: no outline, it cannot be picked.
                        GenericTools.RunUI(o, () => { try { o.Visible = false; } catch (Exception) { } });
                        return;
                    }
                    if (windowMode) rect = Win32Window.Bounds(top) ?? rect;
                    var field = sapAt(top, e.X, e.Y);
                    if (field != null) rect = field.Rectangle;
                    GenericTools.RunUI(o, () => { try { o.Visible = true; o.Bounds = rect; } catch (Exception) { } });
                }
                catch (Exception) { }
            };

            onAction = (sender, e) =>
            {
                e.ClickHandled = true;
                var top = Win32Window.TopLevelAt(e.X, e.Y);
                if (appWindow != 0 && !Win32Window.BelongsTo(top, appWindow))
                {
                    System.Media.SystemSounds.Beep.Play(); // outside the application: keep indicating
                    return;
                }
                var selector = e.Selector == null ? null : e.Selector.ToString();
                string image = null;
                try
                {
                    var field = sapAt(top, e.X, e.Y);
                    if (field != null && !string.IsNullOrEmpty(selector)) selector = Sap.SapTarget.Selector(selector, field);
                    // Screenshot now, without our outline and before OpenRPA comes back over the application.
                    var area = field != null ? field.Rectangle : windowMode ? Win32Window.Bounds(top) ?? e.Element.Rectangle : e.Element.Rectangle;
                    plugin.OnMouseMove -= onMove;
                    var shown = overlay;
                    if (shown != null) GenericTools.RunUI(shown, () => { try { shown.Visible = false; } catch (Exception) { } });
                    System.Threading.Thread.Sleep(100);
                    image = UIKitHelpers.Capture(area);
                }
                catch (Exception ex) { Log.Warning("UIKit indicate: " + ex.Message); }
                if (!cleanup()) return;
                if (sapProblem != null && Win32Window.IsSapSession(top))
                {
                    GenericTools.RunUI(() => { System.Windows.MessageBox.Show(sapProblem, "UIKit"); done(null); });
                    return;
                }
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
                            }
                            else
                            {
                                result.Selector = selector;
                            }
                            result.Image = image;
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
            var sapId = windowMode ? null : Sap.SapTarget.IdOf(selectorJson);
            if (sapId != null)
            {
                // OpenRPA's selector window only knows Windows elements; an SAP target is just its id.
                var id = Microsoft.VisualBasic.Interaction.InputBox("SAP GUI Scripting id of the target:", "SAP target", sapId);
                if (string.IsNullOrWhiteSpace(id) || id == sapId) return null;
                var edited = new IndicateResult { Selector = Sap.SapTarget.WithId(selectorJson, id) };
                edited.Description = UIKitHelpers.Describe(edited.Selector, false);
                return edited;
            }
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
