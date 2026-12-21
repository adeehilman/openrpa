using Microsoft.Office.Interop.Outlook;
using OpenRPA.Interfaces;
using System;
using System.Activities;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;

namespace OpenRPA.OutlookDesktop.Activities
{
    [System.ComponentModel.Designer(typeof(MoveOutlookMailMessageDesigner), typeof(System.ComponentModel.Design.IDesigner))]
    [System.Drawing.ToolboxBitmap(typeof(ResFinder), "Resources.toolbox.moveoutlookmailmessage.png")]
    [LocalizedToolboxTooltip("activity_moveoutlookmailmessage_tooltip", typeof(Resources.strings))]
    [LocalizedDisplayName("activity_moveoutlookmailmessage", typeof(Resources.strings))]
    public sealed class MoveOutlookMailMessage : CodeActivity
    {
        [RequiredArgument, Category("Input")]
        public InArgument<OutlookMailMessage> Message { get; set; }
        [RequiredArgument, Category("Input")]
        [Description("Folder name (e.g. Archive) or full folder path")]
        public InArgument<string> TargetFolder { get; set; }
        [Category("Output")]
        public OutArgument<OutlookMailMessage> MovedMessage { get; set; }
        protected override void Execute(CodeActivityContext context)
        {
            var message = OutlookHelper.Require(Message.Get(context));
            var app = OutlookHelper.GetApplication();
            var target = OutlookHelper.GetFolder(app, TargetFolder.Get(context));
            var moved = (MailItem)message.MailItem.Move(target);
            MovedMessage.Set(context, new OutlookMailMessage(moved));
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
