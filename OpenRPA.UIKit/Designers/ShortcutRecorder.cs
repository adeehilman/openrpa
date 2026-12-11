using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace OpenRPA.UIKit.Designers
{
    /// <summary>Small window that records a key combination, like the recorder in UiPath's Keyboard Shortcuts.</summary>
    public class ShortcutRecorder : Window
    {
        private readonly TextBlock display;
        public string Shortcut { get; private set; }

        public ShortcutRecorder()
        {
            Title = "Record shortcut";
            Width = 340;
            Height = 150;
            ResizeMode = ResizeMode.NoResize;
            WindowStartupLocation = WindowStartupLocation.CenterOwner;
            var panel = new StackPanel { Margin = new Thickness(12) };
            panel.Children.Add(new TextBlock { Text = "Press the shortcut (e.g. Ctrl+S). Enter accepts, Esc cancels.", TextWrapping = TextWrapping.Wrap });
            display = new TextBlock { FontSize = 18, FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 10, 0, 0), Text = "..." };
            panel.Children.Add(display);
            Content = panel;
            PreviewKeyDown += OnKeyDown;
        }

        private void OnKeyDown(object sender, KeyEventArgs e)
        {
            e.Handled = true;
            var key = e.Key == Key.System ? e.SystemKey : e.Key;
            if (key == Key.Escape && Keyboard.Modifiers == ModifierKeys.None) { DialogResult = false; return; }
            if (key == Key.Enter && Keyboard.Modifiers == ModifierKeys.None && !string.IsNullOrEmpty(Shortcut)) { DialogResult = true; return; }
            if (key == Key.LeftCtrl || key == Key.RightCtrl || key == Key.LeftShift || key == Key.RightShift
                || key == Key.LeftAlt || key == Key.RightAlt || key == Key.LWin || key == Key.RWin) return;
            var modifiers = new List<string>();
            if ((Keyboard.Modifiers & ModifierKeys.Control) != 0) modifiers.Add("Ctrl");
            if ((Keyboard.Modifiers & ModifierKeys.Shift) != 0) modifiers.Add("Shift");
            if ((Keyboard.Modifiers & ModifierKeys.Alt) != 0) modifiers.Add("Alt");
            if ((Keyboard.Modifiers & ModifierKeys.Windows) != 0) modifiers.Add("Win");
            Shortcut = KeyParser.Format(modifiers, KeyName(key));
            display.Text = Shortcut + "   (Enter = OK)";
        }

        private static string KeyName(Key key)
        {
            if (key >= Key.A && key <= Key.Z) return key.ToString();
            if (key >= Key.D0 && key <= Key.D9) return ((int)(key - Key.D0)).ToString();
            if (key >= Key.NumPad0 && key <= Key.NumPad9) return "Num" + (int)(key - Key.NumPad0);
            if (key >= Key.F1 && key <= Key.F24) return key.ToString();
            switch (key)
            {
                case Key.Return: return "Enter";
                case Key.Escape: return "Esc";
                case Key.Back: return "Backspace";
                case Key.Delete: return "Del";
                case Key.Insert: return "Ins";
                case Key.PageUp: return "PgUp";
                case Key.PageDown: return "PgDn";
                case Key.Tab: return "Tab";
                case Key.Space: return "Space";
                case Key.Home: return "Home";
                case Key.End: return "End";
                case Key.Up: return "Up";
                case Key.Down: return "Down";
                case Key.Left: return "Left";
                case Key.Right: return "Right";
                default: return key.ToString();
            }
        }
    }
}
