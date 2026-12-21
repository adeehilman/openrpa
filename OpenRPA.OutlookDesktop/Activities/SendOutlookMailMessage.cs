using Microsoft.Office.Interop.Outlook;
using OpenRPA.Interfaces;
using System;
using System.Activities;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;

namespace OpenRPA.OutlookDesktop.Activities
{
    [System.ComponentModel.Designer(typeof(SendOutlookMailMessageDesigner), typeof(System.ComponentModel.Design.IDesigner))]
    [System.Drawing.ToolboxBitmap(typeof(ResFinder), "Resources.toolbox.sendoutlookmailmessage.png")]
    [LocalizedToolboxTooltip("activity_sendoutlookmailmessage_tooltip", typeof(Resources.strings))]
    [LocalizedDisplayName("activity_sendoutlookmailmessage", typeof(Resources.strings))]
    public sealed class SendOutlookMailMessage : CodeActivity
    {
        [RequiredArgument, Category("Input")]
        public InArgument<string> To { get; set; }
        [Category("Input")]
        public InArgument<string> CC { get; set; }
        [Category("Input")]
        public InArgument<string> BCC { get; set; }
        [Category("Input")]
        public InArgument<string> Subject { get; set; }
        [Category("Input")]
        public InArgument<string> Body { get; set; }
        [Category("Input")]
        public InArgument<bool> IsBodyHtml { get; set; }
        [Category("Input")]
        [Description("Full paths of files to attach")]
        public InArgument<string[]> Attachments { get; set; }
        [Category("Input")]
        [Description("SMTP address of the account to send from. Empty uses the default account")]
        public InArgument<string> Account { get; set; }
        public SendOutlookMailMessage()
        {
            IsBodyHtml = false;
        }
        protected override void Execute(CodeActivityContext context)
        {
            var app = OutlookHelper.GetApplication();
            var mail = (MailItem)app.CreateItem(OlItemType.olMailItem);
            mail.To = To.Get(context);
            mail.CC = CC.Get(context);
            mail.BCC = BCC.Get(context);
            mail.Subject = Subject.Get(context);
            if (IsBodyHtml.Get(context)) mail.HTMLBody = Body.Get(context);
            else mail.Body = Body.Get(context);
            var attachments = Attachments.Get(context);
            if (attachments != null)
            {
                foreach (var file in attachments)
                {
                    if (!string.IsNullOrEmpty(file)) mail.Attachments.Add(file);
                }
            }
            var account = OutlookHelper.GetAccount(app, Account.Get(context));
            if (account != null) mail.SendUsingAccount = account;
            mail.Send();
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
