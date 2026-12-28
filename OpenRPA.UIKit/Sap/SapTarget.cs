using System;
using System.Diagnostics;
using System.Drawing;
using System.Linq;
using System.Threading.Tasks;
using Newtonsoft.Json.Linq;
using OpenRPA.Interfaces;

namespace OpenRPA.UIKit.Sap
{
    /// <summary>
    /// A field, button or grid on an SAP GUI screen, found through SAP GUI Scripting. Windows UI
    /// Automation sees the whole SAP screen as one empty pane; the scripting API knows every field by id.
    /// </summary>
    public class SapElement : IElement
    {
        private readonly dynamic component;

        public SapElement(object session, object component)
        {
            Session = session;
            this.component = component;
            Id = SapTarget.RelativeId((string)this.component.Id);
            try { Type = (string)this.component.Type; } catch (Exception) { Type = ""; }
        }

        public dynamic Session { get; private set; }
        /// <summary>Id inside the session, e.g. wnd[0]/usr/ctxtP_FILE.</summary>
        public string Id { get; private set; }
        /// <summary>e.g. GuiCTextField, GuiButton, GuiShell.</summary>
        public string Type { get; private set; }

        public object RawElement { get { return component; } set { throw new NotSupportedException(); } }

        /// <summary>On screen, in pixels. Read every time: the window may have moved.</summary>
        public Rectangle Rectangle
        {
            get { return new Rectangle((int)component.ScreenLeft, (int)component.ScreenTop, (int)component.Width, (int)component.Height); }
            set { throw new NotSupportedException(); }
        }

        /// <summary>The label next to a field, else its tooltip, else the text (buttons, labels).</summary>
        public string Name
        {
            get
            {
                string name = null;
                try { name = (string)component.LeftLabel.Text; } catch (Exception) { }
                if (string.IsNullOrWhiteSpace(name)) { try { name = (string)component.DefaultTooltip; } catch (Exception) { } }
                // Not for input fields: their text is data, and changes.
                if (string.IsNullOrWhiteSpace(name) && !Type.EndsWith("TextField") && Type != "GuiPasswordField" && Type != "GuiComboBox")
                {
                    try { name = (string)component.Text; } catch (Exception) { }
                }
                return (name ?? "").Trim();
            }
            set { throw new NotSupportedException(); }
        }

        public string Value
        {
            get
            {
                if (Type == "GuiCheckBox" || Type == "GuiRadioButton") return ((bool)component.Selected).ToString();
                if (Type == "GuiComboBox") return ((string)component.Value ?? "").Trim();
                return (string)component.Text;
            }
            set
            {
                bool changeable = true;
                try { changeable = (bool)component.Changeable; } catch (Exception) { }
                if (!changeable) throw new InvalidOperationException("SAP field " + Id + " is read-only on this screen");
                var text = value ?? "";
                switch (Type)
                {
                    case "GuiTextField":
                    case "GuiCTextField":
                    case "GuiPasswordField":
                    case "GuiOkCodeField":
                        component.Text = text;
                        break;
                    case "GuiComboBox":
                        SelectEntry(text);
                        break;
                    case "GuiCheckBox":
                        component.Selected = bool.Parse(text);
                        break;
                    case "GuiRadioButton":
                        if (bool.Parse(text)) component.Select();
                        break;
                    default:
                        throw new InvalidOperationException("SAP element " + Id + " is a " + Type + ", not a field that takes text. Indicate the input field itself.");
                }
            }
        }

        /// <summary>Choose a dropdown entry by its key or by the text shown.</summary>
        private void SelectEntry(string text)
        {
            dynamic entries = component.Entries;
            int count = SapGui.Count(entries);
            for (int i = 0; i < count; i++)
            {
                dynamic entry = entries.ElementAt(i);
                string key = ((string)entry.Key ?? "").Trim(), shown = ((string)entry.Value ?? "").Trim();
                if (!string.Equals(key, text.Trim(), StringComparison.OrdinalIgnoreCase) && !string.Equals(shown, text.Trim(), StringComparison.OrdinalIgnoreCase)) continue;
                component.Key = (string)entry.Key;
                return;
            }
            throw new ArgumentException("SAP dropdown " + Id + " has no entry '" + text + "'");
        }

        public void Focus() { component.SetFocus(); }
        public void Refresh() { }

        public void Click(bool virtualClick, OpenRPA.Input.MouseButton button, int offsetX, int offsetY, bool doubleClick, bool animateMouse)
        {
            if (virtualClick && button == OpenRPA.Input.MouseButton.Left && !doubleClick)
            {
                switch (Type)
                {
                    case "GuiButton": component.Press(); break;
                    case "GuiCheckBox": component.Selected = !(bool)component.Selected; break;
                    case "GuiRadioButton":
                    case "GuiTab":
                    case "GuiMenu": component.Select(); break;
                    default: component.SetFocus(); break;
                }
                SapGui.WaitWhileBusy(Session, TimeSpan.FromSeconds(60));
                return;
            }
            var rect = Rectangle;
            OpenRPA.Input.InputDriver.Instance.MouseMove(rect.X + offsetX, rect.Y + offsetY);
            OpenRPA.Input.InputDriver.Click(button);
            if (doubleClick) OpenRPA.Input.InputDriver.Click(button);
        }

        public Task Highlight(bool blocking, Color color, TimeSpan duration)
        {
            var rect = Rectangle;
            var task = Task.Run(() =>
            {
                using (var overlay = new Interfaces.Overlay.OverlayWindow(true))
                {
                    overlay.BackColor = color;
                    overlay.Visible = true;
                    overlay.Bounds = rect;
                    overlay.TopMost = true;
                    System.Threading.Thread.Sleep(duration);
                }
            });
            if (blocking) task.Wait();
            return task;
        }

        public string ImageString() { return UIKitHelpers.Capture(Rectangle); }

        public IElement[] Items { get { return new IElement[] { }; } }

        public ElementAttributes Attributes
        {
            get { return new ElementAttributes { Name = Name, ControlType = Type, AutomationId = Id, ClassName = "" }; }
        }

        public override string ToString() { return Type + " " + Id; }
    }

    /// <summary>
    /// SAP targets in a UIKit selector. The JSON keeps OpenRPA's process and window items; the last item is
    /// { "SapId": "wnd[0]/usr/ctxtP_FILE", "ControlType": "GuiCTextField", "Name": "File Upload:" }.
    /// </summary>
    public static class SapTarget
    {
        /// <summary>The SAP id in a selector, or null for a normal Windows selector.</summary>
        public static string IdOf(string selectorJson)
        {
            if (string.IsNullOrEmpty(selectorJson) || selectorJson.IndexOf("SapId", StringComparison.Ordinal) < 0) return null;
            try
            {
                var last = JArray.Parse(selectorJson).Last as JObject;
                var id = last == null ? null : last["SapId"];
                return id == null ? null : id.ToString();
            }
            catch (Newtonsoft.Json.JsonException) { return null; }
        }

        public static string Selector(string windowSelector, SapElement element)
        {
            var items = JArray.Parse(UIKitHelpers.WindowPart(windowSelector));
            items.Add(new JObject { { "SapId", element.Id }, { "ControlType", element.Type }, { "Name", element.Name } });
            return items.ToString();
        }

        public static string WithId(string selectorJson, string id)
        {
            var items = JArray.Parse(selectorJson);
            items.Last["SapId"] = RelativeId(id);
            return items.ToString();
        }

        /// <summary>"/app/con[0]/ses[1]/wnd[0]/usr/..." → "wnd[0]/usr/...": the connection number differs per run.</summary>
        public static string RelativeId(string id)
        {
            id = (id ?? "").Trim();
            int at = id.IndexOf("wnd[", StringComparison.Ordinal);
            return at > 0 ? id.Substring(at) : id;
        }

        /// <summary>The session that owns this top-level window (main window or SAP dialog), or null.</summary>
        public static object SessionOf(long window)
        {
            dynamic engine = SapGui.TryGetEngine();
            if (engine == null) return null;
            int connections = SapGui.Count(engine.Connections);
            for (int c = 0; c < connections; c++)
            {
                dynamic connection = engine.Connections.ElementAt(c);
                int sessions = SapGui.Count(connection.Children);
                for (int s = 0; s < sessions; s++)
                {
                    dynamic session = connection.Children.ElementAt(s);
                    int windows = SapGui.Count(session.Children);
                    for (int w = 0; w < windows; w++)
                    {
                        try { if (Convert.ToInt64(session.Children.ElementAt(w).Handle) == window) return session; }
                        catch (Exception) { }
                    }
                }
            }
            return null;
        }

        /// <summary>The element at a screen point, or null.</summary>
        public static SapElement At(object sapSession, int x, int y)
        {
            dynamic session = sapSession;
            try
            {
                dynamic hit = session.FindByPosition(x, y);
                if (hit == null || SapGui.Count(hit) == 0) return null;
                // First entry: the component's id. A second one is a position inside a grid or toolbar.
                string id = hit.ElementAt(0) as string;
                if (string.IsNullOrEmpty(id)) return null;
                object component = session.FindById(id);
                return component == null ? null : new SapElement(sapSession, component);
            }
            catch (Exception ex)
            {
                Log.Debug("UIKit SAP: nothing at " + x + "," + y + ": " + ex.Message);
                return null;
            }
        }

        /// <summary>Find a SAP target in the scope's session, retrying until the timeout.</summary>
        public static ResolveResult Resolve(string id, TimeSpan timeout, UIKitAppScope scope)
        {
            var sw = Stopwatch.StartNew();
            dynamic engine = SapGui.TryGetEngine();
            if (engine == null) throw new InvalidOperationException("SAP Logon is not running, so SAP target " + id + " cannot be found");
            Exception last = null;
            do
            {
                try
                {
                    dynamic session = SapGui.SessionFor(engine, null, scope);
                    var left = timeout - sw.Elapsed;
                    if (left > TimeSpan.Zero) SapGui.WaitWhileBusy(session, left);
                    object component = SapGui.TryFind(session, id);
                    if (component != null)
                    {
                        var element = new SapElement((object)session, component);
                        return new ResolveResult { Sap = element, Method = "SAP", Score = 1, Attributes = element.Attributes };
                    }
                }
                catch (Exception ex) { last = ex; }
                if (sw.Elapsed < timeout) System.Threading.Thread.Sleep(300);
            } while (sw.Elapsed < timeout);
            if (last != null) Log.Warning("UIKit SAP: " + id + " not found: " + last.Message);
            return null;
        }
    }
}
