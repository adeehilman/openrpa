using Microsoft.Office.Interop.Outlook;
using OpenRPA.Interfaces;
using System;
using System.Activities;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;

namespace OpenRPA.OutlookDesktop.Activities
{
    [System.ComponentModel.Designer(typeof(SetOutlookMailCategoriesDesigner), typeof(System.ComponentModel.Design.IDesigner))]
    [System.Drawing.ToolboxBitmap(typeof(ResFinder), "Resources.toolbox.setoutlookmailcategories.png")]
    [LocalizedToolboxTooltip("activity_setoutlookmailcategories_tooltip", typeof(Resources.strings))]
    [LocalizedDisplayName("activity_setoutlookmailcategories", typeof(Resources.strings))]
    public sealed class SetOutlookMailCategories : CodeActivity
    {
        [RequiredArgument, Category("Input")]
        public InArgument<OutlookMailMessage> Message { get; set; }
        [RequiredArgument, Category("Input")]
        public InArgument<string[]> Categories { get; set; }
        [Category("Input")]
        [Description("True adds to the existing categories, false replaces them")]
        public InArgument<bool> Append { get; set; }
        public SetOutlookMailCategories()
        {
            Append = false;
        }
        protected override void Execute(CodeActivityContext context)
        {
            var message = OutlookHelper.Require(Message.Get(context));
            var categories = new List<string>();
            if (Append.Get(context) && !string.IsNullOrEmpty(message.MailItem.Categories))
            {
                categories.AddRange(message.MailItem.Categories.Split(',').Select(x => x.Trim()));
            }
            var newcategories = Categories.Get(context);
            if (newcategories != null) categories.AddRange(newcategories.Where(x => !string.IsNullOrEmpty(x)).Select(x => x.Trim()));
            message.MailItem.Categories = string.Join(", ", categories.Distinct());
            message.MailItem.Save();
        }
        public new string DisplayName
        {
            get
            {
                var displayName = base.DisplayName;
                if (displayName == this.GetType().Name)
                {
                    var displayNameAttribute = this.GetType().GetCustomAttributes(typeof(DisplayNameAttribute), true).FirstOrDefault() as DisplayNameAttribute;
                    if (displayNameAttribute != null) displayName = displayNameAttribute.DisplayName;
                }
                return displayName;
            }
            set
            {
                base.DisplayName = value;
            }
        }
    }
}
