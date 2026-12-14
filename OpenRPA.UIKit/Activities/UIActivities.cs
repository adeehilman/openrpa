using System;
using System.Activities;
using System.ComponentModel;
using FlaUI.Core.Input;
using FlaUI.Core.WindowsAPI;
using OpenRPA.Interfaces;

namespace OpenRPA.UIKit
{
    /// <summary>Click on a target, like UiPath's modern Click.</summary>
    [DisplayName("Click")]
    [Description("Clicks a target indicated on screen. Put it inside Use Application/Browser.")]
    [Designer(typeof(Designers.TargetDesigner), typeof(System.ComponentModel.Design.IDesigner))]
    public class Click : UIKitTargetActivity
    {
        public Click()
        {
            DisplayName = "Click";
            ClickType = "Single";
            MouseButton = "Left";
            InputMode = "HardwareEvents";
            KeyModifiers = "None";
        }

        [Category("Input")]
        [DisplayName("Click type")]
        [Description("Single or Double.")]
        public string ClickType { get; set; }

        [Category("Input")]
        [DisplayName("Mouse button")]
        [Description("Left, Right or Middle.")]
        public string MouseButton { get; set; }

        [Category("Input")]
        [DisplayName("Input mode")]
        [Description("HardwareEvents: moves the mouse and clicks. Simulate: clicks through UI Automation (Invoke), works in the background, left single click only.")]
        public string InputMode { get; set; }

        [Category("Input")]
        [DisplayName("Key modifiers")]
        [Description("None, Ctrl, Shift, Alt, or a combination like Ctrl+Shift, held during the click.")]
        public string KeyModifiers { get; set; }

        [Category("Input")]
        [DisplayName("Offset X")]
        [Description("Pixels from the target's centre. Negative = left.")]
        public int OffsetX { get; set; }

        [Category("Input")]
        [DisplayName("Offset Y")]
        [Description("Pixels from the target's centre. Negative = up.")]
        public int OffsetY { get; set; }

        protected override void Run(NativeActivityContext context, ResolveResult target, UIKitAppScope scope)
        {
            var element = new UIElement(target.Element);
            OpenRPA.Input.MouseButton button;
            if (!Enum.TryParse(MouseButton ?? "Left", true, out button)) button = OpenRPA.Input.MouseButton.Left;
            bool doubleClick = string.Equals(ClickType, "Double", StringComparison.OrdinalIgnoreCase);
            bool simulate = string.Equals(InputMode, "Simulate", StringComparison.OrdinalIgnoreCase) && !doubleClick;
            if (!simulate) UIKitHelpers.BringToFront(target.Element);

            var modifiers = new System.Collections.Generic.List<VirtualKeyShort>();
            if (!string.IsNullOrWhiteSpace(KeyModifiers) && !string.Equals(KeyModifiers, "None", StringComparison.OrdinalIgnoreCase))
                foreach (var part in KeyModifiers.Split('+', ','))
                    if (part.Trim().Length > 0) modifiers.Add(KeyParser.ParseKey(part));
            try
            {
                foreach (var m in modifiers) Keyboard.Press(m);
                var rect = element.Rectangle;
                element.Click(simulate, button, rect.Width / 2 + OffsetX, rect.Height / 2 + OffsetY, doubleClick, false);
            }
            finally
            {
                for (int i = modifiers.Count - 1; i >= 0; i--) Keyboard.Release(modifiers[i]);
            }
            Log.Debug(string.Format("Click: {0} {1} click on {2}", ClickType, MouseButton, target.Attributes));
        }
    }

    /// <summary>Type text into a target, like UiPath's modern Type Into.</summary>
    [DisplayName("Type Into")]
    [Description("Types text into a field indicated on screen. Supports [k(enter)], [k(tab)] and other UiPath key codes.")]
    [Designer(typeof(Designers.TypeIntoDesigner), typeof(System.ComponentModel.Design.IDesigner))]
    public class TypeInto : UIKitTargetActivity
    {
        public TypeInto()
        {
            DisplayName = "Type Into";
            InputMode = "Auto";
            EmptyField = "SelectAllDelete";
            ClickBeforeTyping = true;
            DelayBetweenKeys = new InArgument<TimeSpan>(TimeSpan.Zero);
        }

        [RequiredArgument]
        [Category("Input")]
        [Description("Text to type. Key codes like [k(enter)], [k(tab)], [d(ctrl)]a[u(ctrl)] are pressed as keys.")]
        public InArgument<string> Text { get; set; }

        [Category("Input")]
        [DisplayName("Secure text")]
        [Description("Use instead of Text for passwords (from Get Credentials). Never logged.")]
        public InArgument<System.Security.SecureString> SecureText { get; set; }

        [Category("Input")]
        [DisplayName("Input mode")]
        [Description("Auto: Simulate, or HardwareEvents when the text has key codes or Simulate fails. Simulate: writes the value through UI Automation, works in the background. HardwareEvents: focuses the field and types real keys.")]
        public string InputMode { get; set; }

        [Category("Input")]
        [DisplayName("Empty field")]
        [Description("None, SelectAllDelete (Ctrl+A, Delete) or SetEmpty (clear through UI Automation first).")]
        public string EmptyField { get; set; }

        [Category("Input")]
        [DisplayName("Click before typing")]
        [Description("HardwareEvents: click the field before typing.")]
        public bool ClickBeforeTyping { get; set; }

        [Category("Input")]
        [DisplayName("Delay between keys")]
        public InArgument<TimeSpan> DelayBetweenKeys { get; set; }

        protected override void Run(NativeActivityContext context, ResolveResult target, UIKitAppScope scope)
        {
            string text;
            bool secret = false;
            var secure = SecureText == null ? null : SecureText.Get(context);
            if (secure != null && secure.Length > 0)
            {
                text = new System.Net.NetworkCredential(string.Empty, secure).Password;
                secret = true;
            }
            else
            {
                text = (Text == null ? null : Text.Get(context)) ?? "";
            }
            var element = new UIElement(target.Element);
            var mode = (InputMode ?? "Auto").Trim();
            bool hasKeys = KeyParser.HasKeyTokens(text);
            bool simulate = string.Equals(mode, "Simulate", StringComparison.OrdinalIgnoreCase)
                || (string.Equals(mode, "Auto", StringComparison.OrdinalIgnoreCase) && !hasKeys);
            if (simulate && hasKeys) throw new ArgumentException("Type Into: key codes like [k(enter)] need Input mode HardwareEvents or Auto");

            if (simulate)
            {
                try
                {
                    element.Value = text;
                    Log.Debug("Type Into: wrote " + (secret ? "secure text" : text.Length + " characters") + " with Simulate into " + target.Attributes);
                    return;
                }
                catch (Exception ex)
                {
                    if (!string.Equals(mode, "Auto", StringComparison.OrdinalIgnoreCase)) throw;
                    Log.Debug("Type Into: Simulate failed (" + ex.Message + "), typing with hardware events");
                }
            }

            UIKitHelpers.BringToFront(target.Element);
            if (ClickBeforeTyping)
            {
                var rect = element.Rectangle;
                element.Click(false, OpenRPA.Input.MouseButton.Left, rect.Width / 2, rect.Height / 2, false, false);
            }
            else
            {
                element.Focus();
            }
            var empty = (EmptyField ?? "").Trim();
            if (string.Equals(empty, "SetEmpty", StringComparison.OrdinalIgnoreCase))
            {
                try { element.Value = ""; } catch (Exception) { }
            }
            else if (string.Equals(empty, "SelectAllDelete", StringComparison.OrdinalIgnoreCase))
            {
                Keyboard.TypeSimultaneously(VirtualKeyShort.CONTROL, VirtualKeyShort.KEY_A);
                Keyboard.Type(VirtualKeyShort.DELETE);
            }
            var delay = DelayBetweenKeys == null ? TimeSpan.Zero : DelayBetweenKeys.Get(context);
            KeyParser.Send(secret ? new System.Collections.Generic.List<KeyParser.Step> { new KeyParser.Step { Kind = KeyParser.StepKind.Text, Text = text } } : KeyParser.Parse(text), delay);
            Log.Debug("Type Into: typed " + (secret ? "secure text" : text.Length + " characters") + " into " + target.Attributes);
        }
    }

    /// <summary>Read the text of a target, like UiPath's modern Get Text.</summary>
    [DisplayName("Get Text")]
    [Description("Reads the text of a target indicated on screen.")]
    [Designer(typeof(Designers.GetTextDesigner), typeof(System.ComponentModel.Design.IDesigner))]
    public class GetText : UIKitTargetActivity
    {
        public GetText()
        {
            DisplayName = "Get Text";
            Source = "Auto";
            TrimText = true;
        }

        [Category("Input")]
        [Description("Auto: the field's value or text, else its name/label. Value: only the value/text. Name: only the name (labels, buttons).")]
        public string Source { get; set; }

        [Category("Input")]
        [DisplayName("Trim")]
        public bool TrimText { get; set; }

        [Category("Output")]
        [DisplayName("Text")]
        public OutArgument<string> Result { get; set; }

        protected override void Run(NativeActivityContext context, ResolveResult target, UIKitAppScope scope)
        {
            var element = new UIElement(target.Element);
            var source = (Source ?? "Auto").Trim();
            string text = null;
            if (!string.Equals(source, "Name", StringComparison.OrdinalIgnoreCase))
            {
                try { text = element.Value; } catch (Exception ex) { Log.Debug("Get Text: value not readable: " + ex.Message); }
            }
            if (string.IsNullOrEmpty(text) && !string.Equals(source, "Value", StringComparison.OrdinalIgnoreCase))
            {
                try { text = target.Element.Properties.Name.ValueOrDefault; } catch (Exception) { }
            }
            text = text ?? "";
            if (TrimText) text = text.Trim();
            Result.Set(context, text);
            Log.Debug("Get Text: " + text.Length + " characters from " + target.Attributes);
        }
    }

    /// <summary>Send a keyboard shortcut, like UiPath's Keyboard Shortcuts.</summary>
    [DisplayName("Keyboard Shortcuts")]
    [Description("Sends a shortcut such as Ctrl+S to a target, or to the Use Application/Browser window when no target is indicated.")]
    [Designer(typeof(Designers.KeyboardShortcutDesigner), typeof(System.ComponentModel.Design.IDesigner))]
    public class KeyboardShortcut : UIKitTargetActivity
    {
        public KeyboardShortcut()
        {
            DisplayName = "Keyboard Shortcuts";
            ClickBeforeTyping = false;
            DelayBetweenKeys = new InArgument<TimeSpan>(TimeSpan.FromMilliseconds(20));
        }

        [RequiredArgument]
        [Category("Input")]
        [Description("e.g. \"Ctrl+S\", \"Alt+F4\", \"F5\" or UiPath notation \"[d(ctrl)][k(s)][u(ctrl)]\".")]
        public InArgument<string> Shortcut { get; set; }

        [Category("Input")]
        [DisplayName("Click before typing")]
        public bool ClickBeforeTyping { get; set; }

        [Category("Input")]
        [DisplayName("Delay between keys")]
        public InArgument<TimeSpan> DelayBetweenKeys { get; set; }

        protected override bool TargetRequired { get { return false; } }

        protected override void Run(NativeActivityContext context, ResolveResult target, UIKitAppScope scope)
        {
            var shortcut = Shortcut.Get(context);
            var steps = KeyParser.ParseShortcut(shortcut);
            if (target != null)
            {
                UIKitHelpers.BringToFront(target.Element);
                var element = new UIElement(target.Element);
                if (ClickBeforeTyping)
                {
                    var rect = element.Rectangle;
                    element.Click(false, OpenRPA.Input.MouseButton.Left, rect.Width / 2, rect.Height / 2, false, false);
                }
                else element.Focus();
            }
            else if (scope != null)
            {
                var window = scope.GetWindow();
                if (window != null) { try { window.SetForeground(); } catch (Exception) { } }
            }
            KeyParser.Send(steps, DelayBetweenKeys == null ? TimeSpan.Zero : DelayBetweenKeys.Get(context));
            Log.Debug("Keyboard Shortcuts: sent " + shortcut);
        }
    }
}
