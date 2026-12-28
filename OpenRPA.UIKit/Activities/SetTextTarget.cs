using System;
using System.Activities;
using System.ComponentModel;
using FlaUI.Core.Input;
using FlaUI.Core.WindowsAPI;
using OpenRPA.Interfaces;

namespace OpenRPA.UIKit
{
    /// <summary>
    /// Set Text with UiPath-style targeting: one activity that finds its own target with
    /// Strict, then Fuzzy, then Anchor, and writes the text into it.
    /// Indicate the field in the activity; inside Use Application/Browser it is searched in that window.
    /// </summary>
    [DisplayName("Set Text (Target)")]
    [Description("Writes text into a field found with Strict, Fuzzy or Anchor targeting, like UiPath's Set Text.")]
    [Designer(typeof(Designers.SetTextDesigner), typeof(System.ComponentModel.Design.IDesigner))]
    public class SetTextTarget : NativeActivity // not CodeActivity: only this context can read the enclosing scope
    {
        public SetTextTarget()
        {
            DisplayName = "Set Text";
            UseStrict = true;
            UseFuzzy = true;
            UseAnchor = false;
            FuzzyThreshold = 0.7;
            AnchorDirection = "Right";
            InputMode = "SetValue";
            EmptyField = true;
            Timeout = new InArgument<TimeSpan>(TimeSpan.FromSeconds(10));
        }

        [RequiredArgument]
        [Category("Input")]
        [Description("The text to write.")]
        public InArgument<string> Text { get; set; }

        [RequiredArgument]
        [Category("Target")]
        [Description("Windows selector (JSON) of the field. Set it with 'Indicate target on screen' in the activity.")]
        public InArgument<string> Selector { get; set; }

        [Browsable(false)]
        public string Image { get; set; }

        [Category("Target")]
        [Description("How long to keep trying all targeting methods.")]
        public InArgument<TimeSpan> Timeout { get; set; }

        [Category("Targeting methods")]
        [DisplayName("Strict selector")]
        [Description("Every enabled attribute in the selector must match exactly (OpenRPA's normal selector).")]
        public bool UseStrict { get; set; }

        [Category("Targeting methods")]
        [DisplayName("Fuzzy selector")]
        [Description("Attributes may differ a little: the most similar element above the threshold is used.")]
        public bool UseFuzzy { get; set; }

        [Category("Targeting methods")]
        [DisplayName("Fuzzy threshold")]
        [Description("0..1. Lower finds more, but risks the wrong element. Default 0.7.")]
        public double FuzzyThreshold { get; set; }

        [Category("Targeting methods")]
        [DisplayName("Anchor")]
        [Description("Find a label by its text, then take the nearest field of the same type next to it.")]
        public bool UseAnchor { get; set; }

        [Category("Anchor")]
        [DisplayName("Anchor text")]
        [Description("Text of the label next to the field, e.g. 工單單號 or 'WO Number'.")]
        public InArgument<string> AnchorText { get; set; }

        [Category("Anchor")]
        [DisplayName("Field is ... of the anchor")]
        [Description("Right, Left, Below, Above or Any.")]
        public string AnchorDirection { get; set; }

        [Category("Input")]
        [DisplayName("Input mode")]
        [Description("SetValue: write through UI Automation, no keyboard (like UiPath Simulate). Type: click the field and type keys.")]
        public string InputMode { get; set; }

        [Category("Input")]
        [DisplayName("Empty field")]
        [Description("Clear the field before typing (Type mode).")]
        public bool EmptyField { get; set; }

        [Category("Output")]
        [DisplayName("Used method")]
        [Description("Strict, Fuzzy or Anchor: which method found the field.")]
        public OutArgument<string> UsedMethod { get; set; }

        [Category("Output")]
        [DisplayName("Match score")]
        public OutArgument<double> MatchScore { get; set; }

        [Category("Output")]
        public OutArgument<IElement> Element { get; set; }

        protected override void Execute(NativeActivityContext context)
        {
            var text = Text.Get(context) ?? "";
            var selector = Selector.Get(context);
            selector = OpenRPA.Interfaces.Selector.Selector.ReplaceVariables(selector, context.DataContext);
            var timeout = Timeout == null ? TimeSpan.FromSeconds(10) : Timeout.Get(context);
            var anchorText = AnchorText == null ? null : AnchorText.Get(context);

            var result = new TargetSettings
            {
                Selector = selector,
                Timeout = timeout,
                UseStrict = UseStrict,
                UseFuzzy = UseFuzzy,
                FuzzyThreshold = FuzzyThreshold,
                UseAnchor = UseAnchor,
                AnchorText = anchorText,
                AnchorDirection = AnchorDirection,
            }.Find(UIKitAppScope.From(context));
            if (result == null)
                throw new ElementNotFoundException("Set Text (Target): no element found with the enabled targeting methods within " + timeout);

            var element = new UIElement(result.Element);
            if (string.Equals(InputMode, "Type", StringComparison.OrdinalIgnoreCase))
            {
                UIKitHelpers.BringToFront(result.Element);
                result.Element.Focus();
                if (EmptyField)
                {
                    Keyboard.TypeSimultaneously(VirtualKeyShort.CONTROL, VirtualKeyShort.KEY_A);
                    Keyboard.Type(VirtualKeyShort.DELETE);
                }
                Keyboard.Type(text);
            }
            else
            {
                element.Value = text;
            }
            Log.Information(string.Format("Set Text (Target): wrote {0} characters using {1} (score {2:0.00}) into {3}", text.Length, result.Method, result.Score, result.Attributes));
            UsedMethod.Set(context, result.Method);
            MatchScore.Set(context, result.Score);
            Element.Set(context, element);
        }
    }
}
