using Microsoft.Office.Interop.Outlook;
using System;
using System.Linq;

namespace OpenRPA.OutlookDesktop
{
    public static class OutlookHelper
    {
        public static Application GetApplication()
        {
            var app = new Application();
            if (app.ActiveExplorer() == null)
            {
                var explorer = app.Session.GetDefaultFolder(OlDefaultFolders.olFolderInbox).GetExplorer();
                explorer.Activate();
            }
            return app;
        }
        /// <summary>
        /// Accepts either a folder name under the default mailbox (Inbox, Sent Items, Inbox\Sub)
        /// or a full folder path (\\user@company.com\Inbox\Sub).
        /// </summary>
        public static MAPIFolder GetFolder(Application app, string folderPath)
        {
            if (string.IsNullOrEmpty(folderPath)) throw new ArgumentException("Folder is required");
            var ns = app.GetNamespace("MAPI");
            MAPIFolder current;
            string[] parts;
            if (folderPath.StartsWith("\\\\"))
            {
                parts = folderPath.Substring(2).Split(new[] { '\\' }, StringSplitOptions.RemoveEmptyEntries);
                current = ns.Folders[parts[0]];
                parts = parts.Skip(1).ToArray();
            }
            else
            {
                current = ns.GetDefaultFolder(OlDefaultFolders.olFolderInbox).Parent as MAPIFolder;
                parts = folderPath.Split(new[] { '\\' }, StringSplitOptions.RemoveEmptyEntries);
            }
            foreach (var part in parts)
            {
                MAPIFolder next = null;
                foreach (MAPIFolder f in current.Folders)
                {
                    if (string.Equals(f.Name, part, StringComparison.OrdinalIgnoreCase)) { next = f; break; }
                }
                current = next ?? throw new ArgumentException("Outlook folder not found: " + folderPath);
            }
            return current;
        }
        public static Account GetAccount(Application app, string smtpAddress)
        {
            if (string.IsNullOrEmpty(smtpAddress)) return null;
            foreach (Account account in app.Session.Accounts)
            {
                if (string.Equals(account.SmtpAddress, smtpAddress, StringComparison.OrdinalIgnoreCase)) return account;
            }
            throw new ArgumentException("Outlook account not found: " + smtpAddress);
        }
        public static OutlookMailMessage Require(OutlookMailMessage message)
        {
            if (message == null || message.MailItem == null) throw new ArgumentException("Message is required");
            return message;
        }
    }
}
