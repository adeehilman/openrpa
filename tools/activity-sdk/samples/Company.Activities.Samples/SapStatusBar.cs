using System;
using System.Activities;
using System.ComponentModel;
using OpenRPA.Interfaces;
using OpenRPA.UIKit;
using OpenRPA.UIKit.Sap;

namespace Company.Activities.Samples
{
    /// <summary>
    /// Example of an SAP activity built on UIKit's SAP helpers: put it inside SAP Logon (or a
    /// Use Application/Browser on an SAP window) and it uses that session automatically.
    /// </summary>
    [DisplayName("SAP Get Status Bar")]
    [Description("Reads the SAP status bar: message type (S, W, E, A, I) and text.")]
    [Designer(typeof(OpenRPA.UIKit.Designers.AutoDesigner), typeof(System.ComponentModel.Design.IDesigner))]
    public class SapStatusBar : NativeActivity
    {
        [Category("Input")]
        [DisplayName("Session id")]
        [Description("Empty = the session of the enclosing SAP Logon / Use Application.")]
        public InArgument<string> SessionId { get; set; }

        [Category("Output")]
        [DisplayName("Message type")]
        public OutArgument<string> MessageType { get; set; }

        [Category("Output")]
        [DisplayName("Text")]
        public OutArgument<string> Text { get; set; }

        protected override void Execute(NativeActivityContext context)
        {
            dynamic engine = SapGui.GetEngine(TimeSpan.FromSeconds(5));
            dynamic session = SapGui.SessionFor(engine, SessionId.Get(context), UIKitAppScope.From(context));
            string text;
            string type = SapGui.Status(session, out text);
            MessageType.Set(context, type);
            Text.Set(context, text);
            Log.Debug("SAP Get Status Bar: " + type + " " + text);
        }
    }
}
