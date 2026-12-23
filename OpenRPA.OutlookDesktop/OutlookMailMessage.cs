using Microsoft.Office.Interop.Outlook;
using System;
using System.Collections.Generic;

namespace OpenRPA.OutlookDesktop
{
    /// <summary>Wrapper around an Outlook MailItem that is safe to show and serialize in workflows.</summary>
    public class OutlookMailMessage
    {
        public OutlookMailMessage() { }
        public OutlookMailMessage(MailItem mailItem)
        {
            MailItem = mailItem;
        }
        [System.Runtime.Serialization.IgnoreDataMember, Newtonsoft.Json.JsonIgnore]
        public MailItem MailItem { get; private set; }
        public string EntryID => MailItem?.EntryID;
        public string Subject => MailItem?.Subject;
        public string SenderName => MailItem?.SenderName;
        public string SenderEmailAddress => MailItem?.SenderEmailAddress;
        public string To => MailItem?.To;
        public string CC => MailItem?.CC;
        public string BCC => MailItem?.BCC;
        public string Body => MailItem?.Body;
        public string HTMLBody => MailItem?.HTMLBody;
        public DateTime ReceivedTime => MailItem?.ReceivedTime ?? DateTime.MinValue;
        public bool UnRead => MailItem?.UnRead ?? false;
        public string Categories => MailItem?.Categories;
        public string[] AttachmentNames
        {
            get
            {
                var result = new List<string>();
                if (MailItem == null) return result.ToArray();
                foreach (Microsoft.Office.Interop.Outlook.Attachment a in MailItem.Attachments) result.Add(a.FileName);
                return result.ToArray();
            }
        }
        public override string ToString() => Subject;
    }
}
