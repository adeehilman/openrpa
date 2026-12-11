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

        /// <param name="windowMode">true: the picked element's top-level window is the result (Use Application/Browser).</param>
        /// <param name="done">Called on the UI thread with the result, or null when cancelled.</param>
        public static void Indicate(bool windowMode, Action<IndicateResult> done)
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
                    if (windowMode)
                    {
                        var raw = e.Element.RawElement as AutomationElement;
                        var top = UIKitHelpers.TopWindow(raw);
                        if (top != null) rect = top.BoundingRectangle;
                    }
                    var o = overlay;
                    GenericTools.RunUI(o, () => { try { o.Visible = true; o.Bounds = rect; } catch (Exception) { } });
                }
                catch (Exception) { }
            };

            onAction = (sender, e) =>
            {
                e.ClickHandled = true;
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
                GenericTools.Minimize();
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
