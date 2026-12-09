using System;
using System.Activities;
using System.ComponentModel;
using OpenRPA.Interfaces;
using WinForms = System.Windows.Forms;

namespace OpenRPA.UIKit
{
    /// <summary>
    /// Shows a message box on top of all windows and returns which button was clicked,
    /// like UiPath's Message Box activity.
    /// </summary>
    [DisplayName("Message Box")]
    [Description("Shows a message box on top of all windows and returns the clicked button, like UiPath's Message Box.")]
    public class UIKitMessageBox : CodeActivity
    {
        public UIKitMessageBox()
        {
            Title = new InArgument<string>("OpenRPA");
            Buttons = "OK";
        }

        [RequiredArgument]
        [Category("Input")]
        public InArgument<string> Text { get; set; }

        [Category("Input")]
        public InArgument<string> Title { get; set; }

        [Category("Input")]
        [Description("OK, OKCancel, YesNo or YesNoCancel.")]
        public string Buttons { get; set; }

        [Category("Output")]
        [DisplayName("Chosen button")]
        [Description("OK, Cancel, Yes or No.")]
        public OutArgument<string> ChosenButton { get; set; }

        protected override void Execute(CodeActivityContext context)
        {
            var text = Text.Get(context) ?? "";
            var title = (Title == null ? null : Title.Get(context)) ?? "OpenRPA";
            WinForms.MessageBoxButtons buttons;
            if (!Enum.TryParse(Buttons ?? "OK", true, out buttons)) buttons = WinForms.MessageBoxButtons.OK;
            var result = Show(text, title, buttons);
            Log.Output("Message Box: " + result);
            ChosenButton.Set(context, result.ToString());
        }

        /// <summary>DefaultDesktopOnly keeps the box in front of OpenRPA and the target application.</summary>
        public static WinForms.DialogResult Show(string text, string title, WinForms.MessageBoxButtons buttons)
        {
            return WinForms.MessageBox.Show(text, title, buttons, WinForms.MessageBoxIcon.Information,
                WinForms.MessageBoxDefaultButton.Button1, WinForms.MessageBoxOptions.DefaultDesktopOnly);
        }
    }
}
