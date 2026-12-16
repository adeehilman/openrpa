using System;
using System.Activities;
using System.ComponentModel;
using OpenRPA;
using OpenRPA.Interfaces;
using OpenRPA.UIKit;

namespace Company.Activities.Samples
{
    /// <summary>
    /// Example of a UI activity built on UIKit: the target is indicated on screen (Indicate button,
    /// Strict/Fuzzy/Anchor targeting, works inside Use Application/Browser), the package only
    /// writes what to do with the element found.
    /// </summary>
    [DisplayName("Get Attribute")]
    [Description("Reads an attribute of a target: Name, Value, AutomationId, ClassName, ControlType, IsEnabled or BoundingRectangle.")]
    [Designer(typeof(OpenRPA.UIKit.Designers.TargetDesigner), typeof(System.ComponentModel.Design.IDesigner))]
    public class GetAttribute : UIKitTargetActivity
    {
        public GetAttribute()
        {
            DisplayName = "Get Attribute";
            Attribute = new InArgument<string>("Name");
        }

        [Category("Input")]
        [Description("Name, Value, AutomationId, ClassName, ControlType, IsEnabled or BoundingRectangle.")]
        public InArgument<string> Attribute { get; set; }

        [Category("Output")]
        public OutArgument<string> Result { get; set; }

        protected override void Run(NativeActivityContext context, ResolveResult target, UIKitAppScope scope)
        {
            var name = (Attribute.Get(context) ?? "Name").Trim();
            var e = target.Element;
            string value;
            switch (name.ToLowerInvariant())
            {
                case "value": value = new UIElement(e).Value; break;
                case "automationid": value = e.Properties.AutomationId.ValueOrDefault; break;
                case "classname": value = e.Properties.ClassName.ValueOrDefault; break;
                case "controltype": value = e.Properties.ControlType.ValueOrDefault.ToString(); break;
                case "isenabled": value = e.Properties.IsEnabled.ValueOrDefault.ToString(); break;
                case "boundingrectangle": value = e.BoundingRectangle.ToString(); break;
                default: value = e.Properties.Name.ValueOrDefault; break;
            }
            Result.Set(context, value ?? "");
            Log.Debug("Get Attribute: " + name + " = " + value);
        }
    }
}
