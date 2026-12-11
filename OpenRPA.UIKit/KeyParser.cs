using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using FlaUI.Core.Input;
using FlaUI.Core.WindowsAPI;

namespace OpenRPA.UIKit
{
    /// <summary>
    /// Keyboard input in the notation UiPath developers already know:
    ///   Type Into text:      "admin[k(tab)]secret[k(enter)]"
    ///   Keyboard Shortcuts:  "[d(ctrl)][k(s)][u(ctrl)]"  or the short form "Ctrl+S", "Ctrl+Shift+Esc", "F5"
    /// [k(x)] presses and releases x, [d(x)] holds x down, [u(x)] releases it.
    /// </summary>
    public static class KeyParser
    {
        public enum StepKind { Text, Press, Down, Up }

        public class Step
        {
            public StepKind Kind { get; set; }
            public string Text { get; set; }
            public VirtualKeyShort Key { get; set; }
            public override string ToString() { return Kind == StepKind.Text ? "'" + Text + "'" : Kind + "(" + Key + ")"; }
        }

        private static readonly Regex Token = new Regex(@"\[(k|d|u)\(([^)\]]+)\)\]", RegexOptions.IgnoreCase);

        private static readonly Dictionary<string, VirtualKeyShort> Names = new Dictionary<string, VirtualKeyShort>(StringComparer.OrdinalIgnoreCase)
        {
            { "ctrl", VirtualKeyShort.CONTROL }, { "control", VirtualKeyShort.CONTROL }, { "lctrl", VirtualKeyShort.LCONTROL }, { "rctrl", VirtualKeyShort.RCONTROL },
            { "shift", VirtualKeyShort.SHIFT }, { "lshift", VirtualKeyShort.LSHIFT }, { "rshift", VirtualKeyShort.RSHIFT },
            { "alt", VirtualKeyShort.ALT }, { "menu", VirtualKeyShort.ALT },
            { "win", VirtualKeyShort.LWIN }, { "lwin", VirtualKeyShort.LWIN }, { "rwin", VirtualKeyShort.RWIN },
            { "enter", VirtualKeyShort.ENTER }, { "return", VirtualKeyShort.ENTER },
            { "tab", VirtualKeyShort.TAB }, { "esc", VirtualKeyShort.ESCAPE }, { "escape", VirtualKeyShort.ESCAPE },
            { "space", VirtualKeyShort.SPACE }, { "back", VirtualKeyShort.BACK }, { "backspace", VirtualKeyShort.BACK },
            { "del", VirtualKeyShort.DELETE }, { "delete", VirtualKeyShort.DELETE }, { "ins", VirtualKeyShort.INSERT }, { "insert", VirtualKeyShort.INSERT },
            { "home", VirtualKeyShort.HOME }, { "end", VirtualKeyShort.END },
            { "pgup", VirtualKeyShort.PRIOR }, { "pageup", VirtualKeyShort.PRIOR }, { "pgdn", VirtualKeyShort.NEXT }, { "pagedown", VirtualKeyShort.NEXT },
            { "up", VirtualKeyShort.UP }, { "down", VirtualKeyShort.DOWN }, { "left", VirtualKeyShort.LEFT }, { "right", VirtualKeyShort.RIGHT },
            { "caps", VirtualKeyShort.CAPITAL }, { "capslock", VirtualKeyShort.CAPITAL }, { "numlock", VirtualKeyShort.NUMLOCK },
            { "prtsc", VirtualKeyShort.SNAPSHOT }, { "printscreen", VirtualKeyShort.SNAPSHOT }, { "pause", VirtualKeyShort.PAUSE },
            { "apps", VirtualKeyShort.APPS },
            { "num0", VirtualKeyShort.NUMPAD0 }, { "num1", VirtualKeyShort.NUMPAD1 }, { "num2", VirtualKeyShort.NUMPAD2 }, { "num3", VirtualKeyShort.NUMPAD3 },
            { "num4", VirtualKeyShort.NUMPAD4 }, { "num5", VirtualKeyShort.NUMPAD5 }, { "num6", VirtualKeyShort.NUMPAD6 }, { "num7", VirtualKeyShort.NUMPAD7 },
            { "num8", VirtualKeyShort.NUMPAD8 }, { "num9", VirtualKeyShort.NUMPAD9 },
            { "num+", VirtualKeyShort.ADD }, { "num-", VirtualKeyShort.SUBTRACT }, { "num*", VirtualKeyShort.MULTIPLY }, { "num/", VirtualKeyShort.DIVIDE },
        };

        private static readonly HashSet<VirtualKeyShort> Modifiers = new HashSet<VirtualKeyShort>
        {
            VirtualKeyShort.CONTROL, VirtualKeyShort.LCONTROL, VirtualKeyShort.RCONTROL,
            VirtualKeyShort.SHIFT, VirtualKeyShort.LSHIFT, VirtualKeyShort.RSHIFT,
            VirtualKeyShort.ALT, VirtualKeyShort.LWIN, VirtualKeyShort.RWIN
        };

        public static bool HasKeyTokens(string text)
        {
            return !string.IsNullOrEmpty(text) && Token.IsMatch(text);
        }

        public static VirtualKeyShort ParseKey(string name)
        {
            name = (name ?? "").Trim();
            if (name.Length == 0) throw new ArgumentException("Empty key name");
            VirtualKeyShort key;
            if (Names.TryGetValue(name, out key)) return key;
            if (name.Length == 1)
            {
                var c = char.ToUpperInvariant(name[0]);
                if (c >= 'A' && c <= 'Z') return (VirtualKeyShort)Enum.Parse(typeof(VirtualKeyShort), "KEY_" + c);
                if (c >= '0' && c <= '9') return (VirtualKeyShort)Enum.Parse(typeof(VirtualKeyShort), "KEY_" + c);
            }
            var fkey = Regex.Match(name, @"^[Ff]([0-9]{1,2})$");
            if (fkey.Success) return (VirtualKeyShort)Enum.Parse(typeof(VirtualKeyShort), "F" + fkey.Groups[1].Value);
            if (Enum.TryParse(name, true, out key)) return key;
            throw new ArgumentException("Unknown key '" + name + "'. Use e.g. enter, tab, esc, ctrl, shift, alt, win, a-z, 0-9, f1-f24, up, down, del, home, end.");
        }

        /// <summary>Split text into literal parts and [k()]/[d()]/[u()] key steps.</summary>
        public static List<Step> Parse(string text)
        {
            var steps = new List<Step>();
            if (string.IsNullOrEmpty(text)) return steps;
            int index = 0;
            foreach (Match m in Token.Matches(text))
            {
                if (m.Index > index) steps.Add(new Step { Kind = StepKind.Text, Text = text.Substring(index, m.Index - index) });
                var kind = char.ToLowerInvariant(m.Groups[1].Value[0]) == 'k' ? StepKind.Press : char.ToLowerInvariant(m.Groups[1].Value[0]) == 'd' ? StepKind.Down : StepKind.Up;
                steps.Add(new Step { Kind = kind, Key = ParseKey(m.Groups[2].Value) });
                index = m.Index + m.Length;
            }
            if (index < text.Length) steps.Add(new Step { Kind = StepKind.Text, Text = text.Substring(index) });
            return steps;
        }

        /// <summary>"Ctrl+Shift+S" → [d(ctrl)][d(shift)][k(s)][u(shift)][u(ctrl)]. UiPath notation is passed through.</summary>
        public static List<Step> ParseShortcut(string shortcut)
        {
            if (string.IsNullOrWhiteSpace(shortcut)) throw new ArgumentException("Shortcut is empty");
            if (HasKeyTokens(shortcut)) return Parse(shortcut);
            var parts = shortcut.Split('+').Select(p => p.Trim()).Where(p => p.Length > 0).ToList();
            // "Ctrl++" means Ctrl and the plus key
            if (shortcut.Trim().EndsWith("++")) parts.Add("OEM_PLUS");
            var keys = parts.Select(ParseKey).ToList();
            var steps = new List<Step>();
            var held = keys.Take(keys.Count - 1).ToList();
            foreach (var k in held) steps.Add(new Step { Kind = StepKind.Down, Key = k });
            steps.Add(new Step { Kind = StepKind.Press, Key = keys.Last() });
            for (int i = held.Count - 1; i >= 0; i--) steps.Add(new Step { Kind = StepKind.Up, Key = held[i] });
            return steps;
        }

        /// <summary>Send the steps to the active window. Keys still held at the end are released.</summary>
        public static void Send(IEnumerable<Step> steps, TimeSpan delayBetweenKeys)
        {
            var down = new List<VirtualKeyShort>();
            try
            {
                foreach (var step in steps)
                {
                    switch (step.Kind)
                    {
                        case StepKind.Text:
                            if (delayBetweenKeys > TimeSpan.Zero)
                            {
                                foreach (var c in step.Text) { Keyboard.Type(c.ToString()); System.Threading.Thread.Sleep(delayBetweenKeys); }
                            }
                            else
                            {
                                Keyboard.Type(step.Text);
                            }
                            break;
                        case StepKind.Press:
                            Keyboard.Press(step.Key);
                            Keyboard.Release(step.Key);
                            break;
                        case StepKind.Down:
                            Keyboard.Press(step.Key);
                            if (!down.Contains(step.Key)) down.Add(step.Key);
                            break;
                        case StepKind.Up:
                            Keyboard.Release(step.Key);
                            down.Remove(step.Key);
                            break;
                    }
                    if (delayBetweenKeys > TimeSpan.Zero && step.Kind != StepKind.Text) System.Threading.Thread.Sleep(delayBetweenKeys);
                }
            }
            finally
            {
                for (int i = down.Count - 1; i >= 0; i--) { try { Keyboard.Release(down[i]); } catch (Exception) { } }
            }
        }

        public static bool IsModifier(VirtualKeyShort key) { return Modifiers.Contains(key); }

        /// <summary>Plain text form of a shortcut, e.g. for the recorder: "Ctrl+Shift+S".</summary>
        public static string Format(IEnumerable<string> modifiers, string key)
        {
            var sb = new StringBuilder();
            foreach (var m in modifiers) sb.Append(m).Append('+');
            sb.Append(key);
            return sb.ToString();
        }
    }
}
