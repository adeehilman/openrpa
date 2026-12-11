using System;
using System.Activities;
using System.Activities.Statements;
using System.ComponentModel;
using System.Diagnostics;
using FlaUI.Core.AutomationElements;
using FlaUI.Core.Definitions;
using OpenRPA.Interfaces;

namespace OpenRPA.UIKit
{
    /// <summary>
    /// Like UiPath's Use Application/Browser: indicate the application window once, then every
    /// UIKit activity inside works in that window. Opens the application when it is not running.
    /// </summary>
    [DisplayName("Use Application/Browser")]
    [Description("Indicate an application window; the activities inside work in that window. Opens the application if needed.")]
    [Designer(typeof(Designers.UseApplicationDesigner), typeof(System.ComponentModel.Design.IDesigner))]
    public class UseApplicationBrowser : NativeActivity
    {
        public UseApplicationBrowser()
        {
            DisplayName = "Use Application/Browser";
            OpenMode = "IfNotOpen";
            CloseMode = "IfOpenedByApp";
            WindowState = "Unchanged";
            Timeout = new InArgument<TimeSpan>(TimeSpan.FromSeconds(30));
            Body = new Sequence { DisplayName = "Do" };
        }

        [Category("Target")]
        [Description("Windows selector (JSON) of the application window. Set it with 'Indicate application' in the activity.")]
        public InArgument<string> Selector { get; set; }

        [Browsable(false)]
        public string Image { get; set; }

        [Category("Application")]
        [DisplayName("File path")]
        [Description("Program to start when the window is not open, e.g. C:\\Program Files\\SAP\\FrontEnd\\SAPgui\\saplogon.exe. Filled in automatically when you indicate.")]
        public InArgument<string> FilePath { get; set; }

        [Category("Application")]
        public InArgument<string> Arguments { get; set; }

        [Category("Application")]
        [DisplayName("Open")]
        [Description("IfNotOpen: start the program only when the window is not found. Always: always start it. Never: only attach to an open window.")]
        public string OpenMode { get; set; }

        [Category("Application")]
        [DisplayName("Close")]
        [Description("IfOpenedByApp: close the window at the end only if this activity started the program. Always. Never.")]
        public string CloseMode { get; set; }

        [Category("Application")]
        [DisplayName("Window")]
        [Description("Unchanged, Maximize or Restore when attaching.")]
        public string WindowState { get; set; }

        [Category("Target")]
        [Description("How long to wait for the window to appear.")]
        public InArgument<TimeSpan> Timeout { get; set; }

        [Category("Output")]
        [DisplayName("Application window")]
        public OutArgument<IElement> ApplicationWindow { get; set; }

        [Browsable(false)]
        public Activity Body { get; set; }

        private readonly Variable<bool> _close = new Variable<bool>("_close");
        private readonly Variable<UIKitAppScope> _scope = new Variable<UIKitAppScope>("_scope");

        protected override void CacheMetadata(NativeActivityMetadata metadata)
        {
            base.CacheMetadata(metadata);
            metadata.AddImplementationVariable(_close);
            metadata.AddImplementationVariable(_scope);
        }

        protected override void Execute(NativeActivityContext context)
        {
            var selector = Selector == null ? null : Selector.Get(context);
            if (string.IsNullOrWhiteSpace(selector))
                throw new ArgumentException("Use Application/Browser: no window. Click 'Indicate application' in the activity.");
            selector = OpenRPA.Interfaces.Selector.Selector.ReplaceVariables(selector, context.DataContext);
            selector = UIKitHelpers.WindowPart(selector);
            var timeout = Timeout == null ? TimeSpan.FromSeconds(30) : Timeout.Get(context);
            var filePath = FilePath == null ? null : FilePath.Get(context);
            var arguments = Arguments == null ? null : Arguments.Get(context);
            var open = (OpenMode ?? "IfNotOpen").Trim();

            UIElement window = null;
            bool started = false;
            if (!string.Equals(open, "Always", StringComparison.OrdinalIgnoreCase))
                window = UIKitHelpers.FindWindow(selector, TimeSpan.Zero);
            if (window == null && !string.IsNullOrWhiteSpace(filePath) && !string.Equals(open, "Never", StringComparison.OrdinalIgnoreCase))
            {
                Log.Information("Use Application/Browser: starting " + filePath);
                var psi = new ProcessStartInfo(filePath, arguments ?? "") { UseShellExecute = true };
                try { psi.WorkingDirectory = System.IO.Path.GetDirectoryName(filePath); } catch (Exception) { }
                Process.Start(psi);
                started = true;
            }
            if (window == null) window = UIKitHelpers.FindWindow(selector, timeout);
            if (window == null)
                throw new ElementNotFoundException("Use Application/Browser: window " + UIKitHelpers.Describe(selector, true) + " not found within " + timeout);

            var raw = window.RawElement as AutomationElement;
            try
            {
                var state = (WindowState ?? "").Trim();
                if (raw != null && !string.Equals(state, "Unchanged", StringComparison.OrdinalIgnoreCase) && state.Length > 0)
                {
                    var visual = string.Equals(state, "Maximize", StringComparison.OrdinalIgnoreCase) ? WindowVisualState.Maximized : WindowVisualState.Normal;
                    if (raw.Patterns.Window.TryGetPattern(out var pattern)) pattern.SetWindowVisualState(visual);
                }
            }
            catch (Exception ex) { Log.Debug("Use Application/Browser: window state not changed: " + ex.Message); }
            window.Focus();

            var scope = UIKitAppScope.Create(raw, selector);
            context.Properties.Add(UIKitAppScope.PropertyName, scope);
            _scope.Set(context, scope);
            var close = (CloseMode ?? "IfOpenedByApp").Trim();
            _close.Set(context, string.Equals(close, "Always", StringComparison.OrdinalIgnoreCase)
                || (started && string.Equals(close, "IfOpenedByApp", StringComparison.OrdinalIgnoreCase)));
            ApplicationWindow.Set(context, window);
            Log.Information("Use Application/Browser: using window '" + scope.Title + "'");

            if (Body != null) context.ScheduleActivity(Body, OnBodyComplete);
            else Finish(context);
        }

        private void OnBodyComplete(NativeActivityContext context, ActivityInstance completedInstance)
        {
            Finish(context);
        }

        private void Finish(NativeActivityContext context)
        {
            var scope = _scope.Get(context);
            try
            {
                if (_close.Get(context) && scope != null)
                {
                    var window = scope.GetWindow();
                    if (window != null)
                    {
                        Log.Information("Use Application/Browser: closing '" + scope.Title + "'");
                        new UIElement(window).Close();
                    }
                }
            }
            catch (Exception ex)
            {
                Log.Warning("Use Application/Browser: could not close the window: " + ex.Message);
            }
            finally
            {
                if (scope != null) scope.Release();
            }
        }
    }

    /// <summary>
    /// Like UiPath's Check App State: wait for a target, then run one branch when it appears and
    /// the other when it does not.
    /// </summary>
    [DisplayName("Check App State")]
    [Description("Waits for a target to appear, then runs 'Target appears' or 'Target does not appear'.")]
    [Designer(typeof(Designers.CheckAppStateDesigner), typeof(System.ComponentModel.Design.IDesigner))]
    public class CheckAppState : NativeActivity
    {
        public CheckAppState()
        {
            DisplayName = "Check App State";
            UseStrict = true;
            UseFuzzy = true;
            FuzzyThreshold = 0.7;
            AnchorDirection = "Right";
            Timeout = new InArgument<TimeSpan>(TimeSpan.FromSeconds(5));
            TargetAppears = new Sequence { DisplayName = "Target appears" };
            TargetDoesNotAppear = new Sequence { DisplayName = "Target does not appear" };
        }

        [Category("Target")]
        [Description("Windows selector (JSON) of the target. Set it with 'Indicate target on screen' in the activity.")]
        public InArgument<string> Selector { get; set; }

        [Browsable(false)]
        public string Image { get; set; }

        [Category("Target")]
        [Description("How long to wait for the target.")]
        public InArgument<TimeSpan> Timeout { get; set; }

        [Category("Targeting methods")]
        [DisplayName("Strict selector")]
        public bool UseStrict { get; set; }

        [Category("Targeting methods")]
        [DisplayName("Fuzzy selector")]
        public bool UseFuzzy { get; set; }

        [Category("Targeting methods")]
        [DisplayName("Fuzzy threshold")]
        public double FuzzyThreshold { get; set; }

        [Category("Targeting methods")]
        [DisplayName("Anchor")]
        public bool UseAnchor { get; set; }

        [Category("Targeting methods")]
        [DisplayName("Anchor text")]
        public InArgument<string> AnchorText { get; set; }

        [Category("Targeting methods")]
        [DisplayName("Target is ... of the anchor")]
        public string AnchorDirection { get; set; }

        [Category("Output")]
        [DisplayName("Target appeared")]
        public OutArgument<bool> Result { get; set; }

        [Category("Output")]
        public OutArgument<IElement> Element { get; set; }

        [Browsable(false)]
        public Activity TargetAppears { get; set; }

        [Browsable(false)]
        public Activity TargetDoesNotAppear { get; set; }

        protected override void Execute(NativeActivityContext context)
        {
            var selector = Selector == null ? null : Selector.Get(context);
            if (string.IsNullOrWhiteSpace(selector))
                throw new ArgumentException("Check App State: no target. Click 'Indicate target on screen' in the activity.");
            var settings = new TargetSettings
            {
                Selector = OpenRPA.Interfaces.Selector.Selector.ReplaceVariables(selector, context.DataContext),
                Timeout = Timeout == null ? TimeSpan.FromSeconds(5) : Timeout.Get(context),
                UseStrict = UseStrict,
                UseFuzzy = UseFuzzy,
                FuzzyThreshold = FuzzyThreshold,
                UseAnchor = UseAnchor,
                AnchorText = AnchorText == null ? null : AnchorText.Get(context),
                AnchorDirection = AnchorDirection,
            };
            var found = settings.Find(UIKitAppScope.From(context));
            Result.Set(context, found != null);
            Log.Information("Check App State: target " + UIKitHelpers.Describe(settings.Selector, false) + (found != null ? " appeared (" + found.Method + ")" : " did not appear"));
            if (found != null)
            {
                Element.Set(context, new UIElement(found.Element));
                if (TargetAppears != null) context.ScheduleActivity(TargetAppears);
            }
            else if (TargetDoesNotAppear != null)
            {
                context.ScheduleActivity(TargetDoesNotAppear);
            }
        }
    }
}
