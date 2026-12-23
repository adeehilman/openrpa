using Microsoft.Office.Interop.Outlook;
using OpenRPA.Interfaces;
using System;
using System.Activities;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;

namespace OpenRPA.OutlookDesktop.Activities
{
    [System.ComponentModel.Designer(typeof(GetOutlookMailMessagesDesigner), typeof(System.ComponentModel.Design.IDesigner))]
    [System.Drawing.ToolboxBitmap(typeof(ResFinder), "Resources.toolbox.getoutlookmailmessages.png")]
    [LocalizedToolboxTooltip("activity_getoutlookmailmessages_tooltip", typeof(Resources.strings))]
    [LocalizedDisplayName("activity_getoutlookmailmessages", typeof(Resources.strings))]
    public sealed class GetOutlookMailMessages : CodeActivity
    {
        [RequiredArgument, Category("Input")]
        [Description("Folder name (e.g. Inbox) or full folder path (e.g. \\\\user@company.com\\Inbox\\Sub)")]
        public InArgument<string> Folder { get; set; }
        [Category("Input")]
        public InArgument<bool> UnreadOnly { get; set; }
        [Category("Input")]
        [Description("Maximum number of messages to return. 0 means no limit")]
        public InArgument<int> MaxResults { get; set; }
        [Category("Input")]
        [Description("Outlook Restrict filter, e.g. [SenderEmailAddress] = 'x@y.com'")]
        public InArgument<string> Filter { get; set; }
        [Category("Output")]
        public OutArgument<IEnumerable<OutlookMailMessage>> Messages { get; set; }
        public GetOutlookMailMessages()
        {
            UnreadOnly = false;
            MaxResults = 100;
        }
        protected override void Execute(CodeActivityContext context)
        {
            var app = OutlookHelper.GetApplication();
            var folder = OutlookHelper.GetFolder(app, Folder.Get(context));
            var filter = Filter.Get(context);
            if (UnreadOnly.Get(context))
            {
                filter = string.IsNullOrEmpty(filter) ? "[Unread]=true" : filter + " and [Unread]=true";
            }
            var maxresults = MaxResults.Get(context);
            Items items = folder.Items;
            items.Sort("[ReceivedTime]", true);
            if (!string.IsNullOrEmpty(filter)) items = items.Restrict(filter);
            var result = new List<OutlookMailMessage>();
            foreach (var item in items)
            {
                if (item is MailItem mailItem)
                {
                    result.Add(new OutlookMailMessage(mailItem));
                    if (maxresults > 0 && result.Count >= maxresults) break;
                }
            }
            Messages.Set(context, result);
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
