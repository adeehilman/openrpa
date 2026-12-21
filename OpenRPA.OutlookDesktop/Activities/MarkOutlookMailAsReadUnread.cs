using Microsoft.Office.Interop.Outlook;
using OpenRPA.Interfaces;
using System;
using System.Activities;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;

namespace OpenRPA.OutlookDesktop.Activities
{
    [System.ComponentModel.Designer(typeof(MarkOutlookMailAsReadUnreadDesigner), typeof(System.ComponentModel.Design.IDesigner))]
    [System.Drawing.ToolboxBitmap(typeof(ResFinder), "Resources.toolbox.markoutlookmailasreadunread.png")]
    [LocalizedToolboxTooltip("activity_markoutlookmailasreadunread_tooltip", typeof(Resources.strings))]
    [LocalizedDisplayName("activity_markoutlookmailasreadunread", typeof(Resources.strings))]
    public sealed class MarkOutlookMailAsReadUnread : CodeActivity
    {
        [RequiredArgument, Category("Input")]
        public InArgument<OutlookMailMessage> Message { get; set; }
        [RequiredArgument, Category("Input")]
        [Description("True marks the message as read, false as unread")]
        public InArgument<bool> MarkAsRead { get; set; }
        public MarkOutlookMailAsReadUnread()
        {
            MarkAsRead = true;
        }
        protected override void Execute(CodeActivityContext context)
        {
            var message = OutlookHelper.Require(Message.Get(context));
            message.MailItem.UnRead = !MarkAsRead.Get(context);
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
