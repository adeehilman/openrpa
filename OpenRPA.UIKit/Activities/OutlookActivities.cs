using System;
using System.Activities;
using System.Collections.Generic;
using System.ComponentModel;
using System.IO;
using System.Linq;
using OpenRPA.Interfaces;

namespace OpenRPA.UIKit.Outlook
{
    /// <summary>Like UiPath's Get Outlook Mail Messages: emails from a folder, filtered, newest first.</summary>
    [DisplayName("Get Outlook Mail Messages")]
    [Description("Gets emails from an Outlook (desktop) folder: unread only, subject/sender contains, received since, newest first. Loop over the result with For Each.")]
    [Designer(typeof(Designers.AutoDesigner), typeof(System.ComponentModel.Design.IDesigner))]
    public class GetOutlookMailMessages : CodeActivity
    {
        public GetOutlookMailMessages()
        {
            DisplayName = "Get Outlook Mail Messages";
            Folder = new InArgument<string>("Inbox");
            Top = new InArgument<int>(30);
            OnlyUnread = true;
        }

        [Category("Input")]
        [Description("Folder path, e.g. \"Inbox\" or \"Inbox\\Invoices\". Standard names (Inbox, Sent Items, Drafts) work in any Outlook language.")]
        public InArgument<string> Folder { get; set; }

        [Category("Input")]
        [DisplayName("Subject contains")]
        public InArgument<string> SubjectContains { get; set; }

        [Category("Input")]
        [DisplayName("From contains")]
        [Description("Part of the sender address or name, e.g. \"@supplier.com\".")]
        public InArgument<string> FromContains { get; set; }

        [Category("Options")]
        [Description("Mailbox/account (display name or e-mail). Empty = the default mailbox.")]
        public InArgument<string> Account { get; set; }

        [Category("Options")]
        [DisplayName("Only unread")]
        public bool OnlyUnread { get; set; }

        [Category("Options")]
        [DisplayName("Received since")]
        [Description("Only emails received on or after this time. Empty = no limit.")]
        public InArgument<DateTime?> ReceivedSince { get; set; }

        [Category("Options")]
        [DisplayName("With attachments only")]
        public bool WithAttachmentsOnly { get; set; }

        [Category("Options")]
        [Description("Maximum number of emails. 0 = all.")]
        public InArgument<int> Top { get; set; }

        [Category("Options")]
        [DisplayName("Mark as read")]
        public bool MarkAsRead { get; set; }

        [Category("Options")]
        [DisplayName("Filter (advanced)")]
        [Description("Extra Outlook DASL condition, e.g. \"urn:schemas:httpmail:importance\" = 2. Combined with AND.")]
        public InArgument<string> Filter { get; set; }

        [Category("Output")]
        [DisplayName("Messages")]
        public OutArgument<List<OutlookMail>> Result { get; set; }

        protected override void Execute(CodeActivityContext context)
        {
            var folderPath = Folder.Get(context) ?? "Inbox";
            var subject = SubjectContains.Get(context);
            var from = FromContains.Get(context);
            var since = ReceivedSince.Get(context);
            var top = Top.Get(context);
            var extra = Filter.Get(context);

            var conditions = new List<string>();
            if (OnlyUnread) conditions.Add("\"urn:schemas:httpmail:read\" = 0");
            if (WithAttachmentsOnly) conditions.Add("\"urn:schemas:httpmail:hasattachment\" = 1");
            if (!string.IsNullOrWhiteSpace(subject)) conditions.Add("\"urn:schemas:httpmail:subject\" LIKE '%" + OutlookApp.Like(subject) + "%'");
            if (!string.IsNullOrWhiteSpace(from))
                conditions.Add("(\"urn:schemas:httpmail:fromemail\" LIKE '%" + OutlookApp.Like(from) + "%' OR \"urn:schemas:httpmail:fromname\" LIKE '%" + OutlookApp.Like(from) + "%')");
            if (!string.IsNullOrWhiteSpace(extra)) conditions.Add("(" + extra + ")");

            dynamic app = OutlookApp.Application();
            dynamic ns = OutlookApp.Session(app);
            dynamic folder = OutlookApp.Folder(ns, Account.Get(context), folderPath);
            dynamic items = folder.Items;
            items.Sort("[ReceivedTime]", true);
            dynamic filtered = conditions.Count == 0 ? items : items.Restrict("@SQL=" + string.Join(" AND ", conditions));

            var result = new List<OutlookMail>();
            dynamic item = filtered.GetFirst();
            while (item != null)
            {
                if ((int)item.Class == OutlookApp.MailItemClass)
                {
                    DateTime received = item.ReceivedTime;
                    if (since.HasValue && received < since.Value) break; // sorted newest first
                    result.Add(OutlookApp.ToMail(item, folderPath, true));
                    if (MarkAsRead && (bool)item.UnRead) { item.UnRead = false; item.Save(); }
                    if (top > 0 && result.Count >= top) break;
                }
                item = filtered.GetNext();
            }
            Result.Set(context, result);
            Log.Information("Get Outlook Mail Messages: " + result.Count + " email(s) from " + folderPath);
        }
    }

    /// <summary>Like UiPath's Save Attachments.</summary>
    [DisplayName("Save Email Attachments")]
    [Description("Saves the attachments of an email to a folder. Filter e.g. \"*.xlsx;*.xls\". Outputs the saved file paths.")]
    [Designer(typeof(Designers.AutoDesigner), typeof(System.ComponentModel.Design.IDesigner))]
    public class SaveEmailAttachments : CodeActivity
    {
        public SaveEmailAttachments()
        {
            DisplayName = "Save Email Attachments";
            SkipInlineImages = true;
        }

        [RequiredArgument]
        [Category("Input")]
        [DisplayName("Email")]
        public InArgument<OutlookMail> Mail { get; set; }

        [RequiredArgument]
        [Category("Input")]
        [DisplayName("Folder path")]
        [Description("Where to save, e.g. \"C:\\RPA\\Input\". Created if missing.")]
        public InArgument<string> FolderPath { get; set; }

        [Category("Input")]
        [Description("e.g. \"*.xlsx;*.xls\" or \"*.pdf\". Empty = all files.")]
        public InArgument<string> Filter { get; set; }

        [Category("Options")]
        [DisplayName("Overwrite")]
        [Description("Off: an existing file gets a (2), (3)... suffix.")]
        public bool Overwrite { get; set; }

        [Category("Options")]
        [DisplayName("Skip inline images")]
        [Description("Skip pictures shown inside the message body (signatures, logos).")]
        public bool SkipInlineImages { get; set; }

        [Category("Output")]
        [DisplayName("Saved files")]
        public OutArgument<List<string>> SavedFiles { get; set; }

        protected override void Execute(CodeActivityContext context)
        {
            var mail = Mail.Get(context);
            var folderPath = FolderPath.Get(context);
            var filter = Filter.Get(context);
            Directory.CreateDirectory(folderPath);
            dynamic ns = OutlookApp.Session(OutlookApp.Application());
            dynamic item = OutlookApp.Item(ns, mail);
            var saved = new List<string>();
            int count = item.Attachments.Count;
            for (int i = 1; i <= count; i++)
            {
                dynamic att = item.Attachments.Item(i);
                string name = att.FileName;
                if (string.IsNullOrEmpty(name) || !OutlookApp.Matches(name, filter)) continue;
                if (SkipInlineImages)
                {
                    bool hidden = false;
                    try { hidden = (bool)att.PropertyAccessor.GetProperty("http://schemas.microsoft.com/mapi/proptag/0x7FFE000B"); } catch (Exception) { }
                    if (hidden) continue;
                }
                foreach (var c in Path.GetInvalidFileNameChars()) name = name.Replace(c, '_');
                var target = Path.Combine(folderPath, name);
                if (!Overwrite)
                {
                    int n = 2;
                    while (File.Exists(target)) target = Path.Combine(folderPath, Path.GetFileNameWithoutExtension(name) + " (" + n++ + ")" + Path.GetExtension(name));
                }
                att.SaveAsFile(target);
                saved.Add(target);
            }
            SavedFiles.Set(context, saved);
            Log.Information("Save Email Attachments: " + saved.Count + " file(s) from '" + mail.Subject + "'");
        }
    }

    /// <summary>Like UiPath's Move Outlook Mail Message.</summary>
    [DisplayName("Move Outlook Mail Message")]
    [Description("Moves an email to another folder, e.g. \"Inbox\\Processed\".")]
    [Designer(typeof(Designers.AutoDesigner), typeof(System.ComponentModel.Design.IDesigner))]
    public class MoveOutlookMailMessage : CodeActivity
    {
        public MoveOutlookMailMessage() { DisplayName = "Move Outlook Mail Message"; }

        [RequiredArgument]
        [Category("Input")]
        [DisplayName("Email")]
        public InArgument<OutlookMail> Mail { get; set; }

        [RequiredArgument]
        [Category("Input")]
        [DisplayName("Destination folder")]
        [Description("e.g. \"Inbox\\Processed\" (must exist).")]
        public InArgument<string> Destination { get; set; }

        [Category("Options")]
        [Description("Mailbox of the destination folder. Empty = the default mailbox.")]
        public InArgument<string> Account { get; set; }

        protected override void Execute(CodeActivityContext context)
        {
            var mail = Mail.Get(context);
            var destination = Destination.Get(context);
            dynamic ns = OutlookApp.Session(OutlookApp.Application());
            dynamic item = OutlookApp.Item(ns, mail);
            dynamic folder = OutlookApp.Folder(ns, Account.Get(context), destination);
            dynamic moved = item.Move(folder);
            mail.EntryId = moved.EntryID;
            mail.StoreId = folder.StoreID;
            mail.Folder = destination;
            Log.Information("Move Outlook Mail Message: '" + mail.Subject + "' -> " + destination);
        }
    }

    /// <summary>Like UiPath's Mark As Read / Unread.</summary>
    [DisplayName("Mark Email As Read")]
    [Description("Marks an email as read (or unread).")]
    [Designer(typeof(Designers.AutoDesigner), typeof(System.ComponentModel.Design.IDesigner))]
    public class MarkEmailAsRead : CodeActivity
    {
        public MarkEmailAsRead() { DisplayName = "Mark Email As Read"; Read = true; }

        [RequiredArgument]
        [Category("Input")]
        [DisplayName("Email")]
        public InArgument<OutlookMail> Mail { get; set; }

        [Category("Options")]
        [Description("On = read, off = unread.")]
        public bool Read { get; set; }

        protected override void Execute(CodeActivityContext context)
        {
            var mail = Mail.Get(context);
            dynamic item = OutlookApp.Item(OutlookApp.Session(OutlookApp.Application()), mail);
            item.UnRead = !Read;
            item.Save();
            mail.IsRead = Read;
        }
    }

    /// <summary>Like UiPath's Send Outlook Mail Message.</summary>
    [DisplayName("Send Outlook Mail Message")]
    [Description("Sends an email (or saves it as a draft) from Outlook desktop, with attachments.")]
    [Designer(typeof(Designers.AutoDesigner), typeof(System.ComponentModel.Design.IDesigner))]
    public class SendOutlookMailMessage : CodeActivity
    {
        public SendOutlookMailMessage() { DisplayName = "Send Outlook Mail Message"; }

        [RequiredArgument]
        [Category("Input")]
        [Description("Recipients, separated by ; e.g. \"a@company.com; b@company.com\".")]
        public InArgument<string> To { get; set; }

        [RequiredArgument]
        [Category("Input")]
        public InArgument<string> Subject { get; set; }

        [Category("Input")]
        public InArgument<string> Body { get; set; }

        [Category("Input")]
        [Description("File paths to attach.")]
        public InArgument<IEnumerable<string>> Attachments { get; set; }

        [Category("Options")]
        public InArgument<string> Cc { get; set; }

        [Category("Options")]
        public InArgument<string> Bcc { get; set; }

        [Category("Options")]
        [DisplayName("Is HTML")]
        public bool IsHtml { get; set; }

        [Category("Options")]
        [Description("Send from this account (e-mail). Empty = the default account.")]
        public InArgument<string> Account { get; set; }

        [Category("Options")]
        [DisplayName("Save as draft")]
        [Description("Save in Drafts instead of sending (useful while testing).")]
        public bool SaveAsDraft { get; set; }

        protected override void Execute(CodeActivityContext context)
        {
            dynamic app = OutlookApp.Application();
            dynamic ns = OutlookApp.Session(app);
            dynamic mail = app.CreateItem(0);
            mail.To = To.Get(context);
            mail.CC = Cc.Get(context) ?? "";
            mail.BCC = Bcc.Get(context) ?? "";
            mail.Subject = Subject.Get(context) ?? "";
            if (IsHtml) mail.HTMLBody = Body.Get(context) ?? "";
            else mail.Body = Body.Get(context) ?? "";
            var files = Attachments.Get(context);
            if (files != null)
            {
                foreach (var f in files.Where(f => !string.IsNullOrWhiteSpace(f)))
                {
                    if (!File.Exists(f)) throw new FileNotFoundException("Attachment not found: " + f, f);
                    mail.Attachments.Add(Path.GetFullPath(f));
                }
            }
            var account = Account.Get(context);
            if (!string.IsNullOrWhiteSpace(account))
            {
                dynamic found = null;
                int n = ns.Accounts.Count;
                for (int i = 1; i <= n; i++)
                {
                    dynamic acc = ns.Accounts.Item(i);
                    if (string.Equals((string)acc.SmtpAddress, account.Trim(), StringComparison.OrdinalIgnoreCase)) { found = acc; break; }
                }
                if (found == null) throw new ArgumentException("Outlook account '" + account + "' not found");
                mail.SendUsingAccount = found;
            }
            if (SaveAsDraft) { mail.Save(); Log.Information("Send Outlook Mail Message: saved as draft: " + (string)mail.Subject); }
            else { mail.Send(); Log.Information("Send Outlook Mail Message: sent to " + (string)mail.To); }
        }
    }

    /// <summary>Like UiPath's Reply To Outlook Mail Message.</summary>
    [DisplayName("Reply To Outlook Mail Message")]
    [Description("Replies (or replies to all) to an email; the text goes above the original message.")]
    [Designer(typeof(Designers.AutoDesigner), typeof(System.ComponentModel.Design.IDesigner))]
    public class ReplyToOutlookMailMessage : CodeActivity
    {
        public ReplyToOutlookMailMessage() { DisplayName = "Reply To Outlook Mail Message"; }

        [RequiredArgument]
        [Category("Input")]
        [DisplayName("Email")]
        public InArgument<OutlookMail> Mail { get; set; }

        [Category("Input")]
        public InArgument<string> Body { get; set; }

        [Category("Input")]
        public InArgument<IEnumerable<string>> Attachments { get; set; }

        [Category("Options")]
        [DisplayName("Reply all")]
        public bool ReplyAll { get; set; }

        [Category("Options")]
        [DisplayName("Save as draft")]
        public bool SaveAsDraft { get; set; }

        protected override void Execute(CodeActivityContext context)
        {
            var original = Mail.Get(context);
            dynamic item = OutlookApp.Item(OutlookApp.Session(OutlookApp.Application()), original);
            dynamic reply = ReplyAll ? item.ReplyAll() : item.Reply();
            var text = Body.Get(context) ?? "";
            // Keep Outlook's quoted original below the new text.
            string html = reply.HTMLBody;
            var encoded = System.Net.WebUtility.HtmlEncode(text).Replace("\n", "<br>");
            int bodyTag = html == null ? -1 : html.IndexOf("<body", StringComparison.OrdinalIgnoreCase);
            if (bodyTag >= 0)
            {
                int close = html.IndexOf('>', bodyTag);
                reply.HTMLBody = html.Substring(0, close + 1) + "<div>" + encoded + "</div><br>" + html.Substring(close + 1);
            }
            else reply.Body = text + "\r\n\r\n" + (string)reply.Body;
            var files = Attachments.Get(context);
            if (files != null) foreach (var f in files.Where(f => !string.IsNullOrWhiteSpace(f))) reply.Attachments.Add(Path.GetFullPath(f));
            if (SaveAsDraft) reply.Save(); else reply.Send();
            Log.Information("Reply To Outlook Mail Message: " + (SaveAsDraft ? "draft saved" : "sent") + " for '" + original.Subject + "'");
        }
    }
}
