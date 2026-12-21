using Microsoft.Office.Interop.Outlook;
using OpenRPA.Interfaces;
using System;
using System.Activities;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;

namespace OpenRPA.OutlookDesktop.Activities
{
    [System.ComponentModel.Designer(typeof(ReplyToOutlookMailMessageDesigner), typeof(System.ComponentModel.Design.IDesigner))]
    [System.Drawing.ToolboxBitmap(typeof(ResFinder), "Resources.toolbox.replytooutlookmailmessage.png")]
    [LocalizedToolboxTooltip("activity_replytooutlookmailmessage_tooltip", typeof(Resources.strings))]
    [LocalizedDisplayName("activity_replytooutlookmailmessage", typeof(Resources.strings))]
    public sealed class ReplyToOutlookMailMessage : CodeActivity
    {
        [RequiredArgument, Category("Input")]
        public InArgument<OutlookMailMessage> Message { get; set; }
        [Category("Input")]
        public InArgument<string> Body { get; set; }
        [Category("Input")]
        public InArgument<bool> ReplyAll { get; set; }
        [Category("Input")]
        public InArgument<bool> IsBodyHtml { get; set; }
        [Category("Input")]
        public InArgument<string[]> Attachments { get; set; }
        public ReplyToOutlookMailMessage()
        {
            ReplyAll = false;
            IsBodyHtml = false;
        }
        protected override void Execute(CodeActivityContext context)
        {
            var message = OutlookHelper.Require(Message.Get(context));
            var reply = ReplyAll.Get(context) ? message.MailItem.ReplyAll() : message.MailItem.Reply();
            var body = Body.Get(context);
            if (IsBodyHtml.Get(context)) reply.HTMLBody = body + reply.HTMLBody;
            else reply.Body = body + reply.Body;
            var attachments = Attachments.Get(context);
            if (attachments != null)
            {
                foreach (var file in attachments)
                {
                    if (!string.IsNullOrEmpty(file)) reply.Attachments.Add(file);
                }
            }
            reply.Send();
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
