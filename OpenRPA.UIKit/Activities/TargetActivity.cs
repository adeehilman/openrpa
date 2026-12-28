using System;
using System.Activities;
using System.ComponentModel;
using OpenRPA.Interfaces;

namespace OpenRPA.UIKit
{
    /// <summary>The targeting settings every modern UIKit activity carries, as plain values.</summary>
    public class TargetSettings
    {
        public string Selector { get; set; }
        public TimeSpan Timeout { get; set; }
        public bool UseStrict { get; set; }
        public bool UseFuzzy { get; set; }
        public double FuzzyThreshold { get; set; }
        public bool UseAnchor { get; set; }
        public string AnchorText { get; set; }
        public string AnchorDirection { get; set; }

        /// <summary>Find the target, inside the scope's window when there is a Use Application/Browser around it.</summary>
        public ResolveResult Find(UIKitAppScope scope)
        {
            var selector = Selector;
            var sapId = Sap.SapTarget.IdOf(selector);
            if (sapId != null) return Sap.SapTarget.Resolve(sapId, Timeout, scope); // the scope knows the SAP session
            FlaUI.Core.AutomationElements.AutomationElement window = null;
            if (scope != null)
            {
                window = scope.GetWindow();
                if (window == null) Log.Warning("UIKit: the Use Application/Browser window '" + scope.Title + "' is no longer there, searching everywhere");
            }
            return TargetResolver.Resolve(selector, UseStrict, UseFuzzy, FuzzyThreshold, UseAnchor, AnchorText, AnchorDirection, Timeout, window);
        }
    }

    /// <summary>
    /// Base of the modern UI activities (Click, Type Into, Get Text, Keyboard Shortcuts): a target
    /// indicated on screen, found with Strict, Fuzzy and Anchor targeting, inside the window of the
    /// enclosing Use Application/Browser when there is one.
    /// </summary>
    public abstract class UIKitTargetActivity : NativeActivity
    {
        protected UIKitTargetActivity()
        {
            UseStrict = true;
            UseFuzzy = true;
            UseAnchor = false;
            FuzzyThreshold = 0.7;
            AnchorDirection = "Right";
            Timeout = new InArgument<TimeSpan>(TimeSpan.FromSeconds(10));
            DelayBefore = new InArgument<TimeSpan>(TimeSpan.FromMilliseconds(200));
            DelayAfter = new InArgument<TimeSpan>(TimeSpan.FromMilliseconds(300));
        }

        [Category("Target")]
        [Description("Windows selector (JSON) of the target. Set it with 'Indicate target on screen' in the activity.")]
        public InArgument<string> Selector { get; set; }

        [Browsable(false)]
        public string Image { get; set; }

        [Category("Target")]
        [DisplayName("Timeout")]
        [Description("How long to keep looking for the target before failing.")]
        public InArgument<TimeSpan> Timeout { get; set; }

        [Category("Targeting methods")]
        [DisplayName("Strict selector")]
        public bool UseStrict { get; set; }

        [Category("Targeting methods")]
        [DisplayName("Fuzzy selector")]
        public bool UseFuzzy { get; set; }

        [Category("Targeting methods")]
        [DisplayName("Fuzzy threshold")]
        [Description("0..1. Lower finds more, but risks the wrong element. Default 0.7.")]
        public double FuzzyThreshold { get; set; }

        [Category("Targeting methods")]
        [DisplayName("Anchor")]
        public bool UseAnchor { get; set; }

        [Category("Targeting methods")]
        [DisplayName("Anchor text")]
        [Description("Text of the label next to the target.")]
        public InArgument<string> AnchorText { get; set; }

        [Category("Targeting methods")]
        [DisplayName("Target is ... of the anchor")]
        [Description("Right, Left, Below, Above or Any.")]
        public string AnchorDirection { get; set; }

        [Category("Common")]
        [DisplayName("Continue on error")]
        [Description("Log the error and go on instead of failing the workflow.")]
        public bool ContinueOnError { get; set; }

        [Category("Common")]
        [DisplayName("Delay before")]
        public InArgument<TimeSpan> DelayBefore { get; set; }

        [Category("Common")]
        [DisplayName("Delay after")]
        public InArgument<TimeSpan> DelayAfter { get; set; }

        [Category("Output")]
        [Description("The element that was found, for use with OpenRPA's other activities.")]
        public OutArgument<IElement> Element { get; set; }

        /// <summary>False for activities that can work without a target (Keyboard Shortcuts).</summary>
        protected virtual bool TargetRequired { get { return true; } }

        protected abstract void Run(NativeActivityContext context, ResolveResult target, UIKitAppScope scope);

        protected TargetSettings Settings(ActivityContext context)
        {
            var selector = Selector == null ? null : Selector.Get(context);
            if (!string.IsNullOrWhiteSpace(selector))
                selector = OpenRPA.Interfaces.Selector.Selector.ReplaceVariables(selector, context.DataContext);
            return new TargetSettings
            {
                Selector = selector,
                Timeout = Timeout == null ? TimeSpan.FromSeconds(10) : Timeout.Get(context),
                UseStrict = UseStrict,
                UseFuzzy = UseFuzzy,
                FuzzyThreshold = FuzzyThreshold,
                UseAnchor = UseAnchor,
                AnchorText = AnchorText == null ? null : AnchorText.Get(context),
                AnchorDirection = AnchorDirection,
            };
        }

        protected override void Execute(NativeActivityContext context)
        {
            try
            {
                UIKitHelpers.Delay(DelayBefore == null ? TimeSpan.Zero : DelayBefore.Get(context));
                var scope = UIKitAppScope.From(context);
                var settings = Settings(context);
                ResolveResult target = null;
                if (!string.IsNullOrWhiteSpace(settings.Selector))
                {
                    target = settings.Find(scope);
                    if (target == null)
                        throw new ElementNotFoundException(DisplayName + ": target " + UIKitHelpers.Describe(settings.Selector, false) + " not found within " + settings.Timeout);
                    Log.Debug(string.Format("{0}: target found with {1} (score {2:0.00}): {3}", DisplayName, target.Method, target.Score, target.Attributes));
                }
                else if (TargetRequired)
                {
                    throw new ArgumentException(DisplayName + ": no target. Click 'Indicate target on screen' in the activity.");
                }
                Run(context, target, scope);
                if (target != null) Element.Set(context, target.Ui);
                UIKitHelpers.Delay(DelayAfter == null ? TimeSpan.Zero : DelayAfter.Get(context));
            }
            catch (Exception ex)
            {
                if (!ContinueOnError) throw;
                Log.Warning(DisplayName + " failed, continuing: " + ex.Message);
            }
        }
    }
}
