using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using OpenRPA.Interfaces;

namespace OpenRPA.UIKit.Outlook
{
    /// <summary>
    /// One email as workflow data (serializable, so it can live in a workflow variable). Activities
    /// find the real Outlook item again by EntryId + StoreId.
    /// </summary>
    [Serializable]
    public class OutlookMail
    {
        public string EntryId { get; set; }
        public string StoreId { get; set; }
        public string Subject { get; set; }
        public string From { get; set; }
        public string FromName { get; set; }
        public string To { get; set; }
        public string Cc { get; set; }
        public DateTime ReceivedTime { get; set; }
        public string Body { get; set; }
        public string HtmlBody { get; set; }
        public bool IsRead { get; set; }
        public List<string> Attachments { get; set; } = new List<string>();
        public string Folder { get; set; }
        public override string ToString() { return ReceivedTime.ToString("yyyy-MM-dd HH:mm") + " " + From + " - " + Subject; }
    }

    /// <summary>
    /// Outlook desktop (classic) through COM, late bound like the SAP helpers: no Office DLLs needed.
    /// Outlook runs out of process, so a 64-bit OpenRPA works with a 32-bit Office and the other way round.
    /// </summary>
    public static class OutlookApp
    {
        public const int MailItemClass = 43;

        public static dynamic Application()
        {
            try { return Marshal.GetActiveObject("Outlook.Application"); }
            catch (Exception) { }
            var type = Type.GetTypeFromProgID("Outlook.Application");
            if (type == null) throw new InvalidOperationException("Outlook (desktop) is not installed. New Outlook / Outlook on the web have no automation interface.");
            return Activator.CreateInstance(type);
        }

        public static dynamic Session(dynamic app)
        {
            dynamic ns = app.GetNamespace("MAPI");
            try { ns.Logon(Type.Missing, Type.Missing, false, false); } catch (Exception) { }
            return ns;
        }

        /// <summary>The store (mailbox) for an account e-mail/name, or the default store.</summary>
        public static dynamic Store(dynamic ns, string account)
        {
            if (string.IsNullOrWhiteSpace(account)) return ns.DefaultStore;
            int count = ns.Stores.Count;
            for (int i = 1; i <= count; i++)
            {
                dynamic store = ns.Stores.Item(i);
                string name = "";
                try { name = (string)store.DisplayName; } catch (Exception) { }
                if (string.Equals(name, account.Trim(), StringComparison.OrdinalIgnoreCase)) return store;
            }
            int accounts = ns.Accounts.Count;
            for (int i = 1; i <= accounts; i++)
            {
                dynamic acc = ns.Accounts.Item(i);
                string smtp = "", display = "";
                try { smtp = (string)acc.SmtpAddress; } catch (Exception) { }
                try { display = (string)acc.DisplayName; } catch (Exception) { }
                if (string.Equals(smtp, account.Trim(), StringComparison.OrdinalIgnoreCase) || string.Equals(display, account.Trim(), StringComparison.OrdinalIgnoreCase))
                    return acc.DeliveryStore;
            }
            throw new ArgumentException("Outlook account or mailbox '" + account + "' not found");
        }

        private static readonly Dictionary<string, int> DefaultFolders = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase)
        {
            { "Inbox", 6 }, { "Kotak Masuk", 6 }, { "Sent Items", 5 }, { "Sent", 5 }, { "Item Terkirim", 5 },
            { "Drafts", 16 }, { "Draf", 16 }, { "Deleted Items", 3 }, { "Junk Email", 23 }, { "Outbox", 4 },
        };

        /// <summary>
        /// Folder by path inside the account's mailbox, e.g. "Inbox", "Inbox\Invoices", "Archive\2026".
        /// The first part may be a standard folder name (Inbox, Sent Items, Drafts, ...), which also works
        /// when Outlook shows it in another language.
        /// </summary>
        public static dynamic Folder(dynamic ns, string account, string path)
        {
            dynamic store = Store(ns, account);
            var parts = (string.IsNullOrWhiteSpace(path) ? "Inbox" : path).Split(new[] { '\\', '/' }, StringSplitOptions.RemoveEmptyEntries).Select(p => p.Trim()).ToList();
            dynamic folder;
            int id;
            if (DefaultFolders.TryGetValue(parts[0], out id))
            {
                try { folder = store.GetDefaultFolder(id); }
                catch (Exception) { folder = ns.GetDefaultFolder(id); }
            }
            else
            {
                folder = Child(store.GetRootFolder(), parts[0]);
            }
            foreach (var part in parts.Skip(1)) folder = Child(folder, part);
            return folder;
        }

        private static dynamic Child(dynamic parent, string name)
        {
            int count = parent.Folders.Count;
            for (int i = 1; i <= count; i++)
            {
                dynamic f = parent.Folders.Item(i);
                if (string.Equals((string)f.Name, name, StringComparison.OrdinalIgnoreCase)) return f;
            }
            throw new ArgumentException("Outlook folder '" + name + "' not found under '" + (string)parent.Name + "'");
        }

        public static string SenderAddress(dynamic mail)
        {
            try
            {
                if ((string)mail.SenderEmailType == "EX")
                {
                    dynamic user = mail.Sender.GetExchangeUser();
                    if (user != null) return (string)user.PrimarySmtpAddress;
                }
            }
            catch (Exception) { }
            try { return (string)mail.SenderEmailAddress; } catch (Exception) { return ""; }
        }

        public static OutlookMail ToMail(dynamic item, string folderPath, bool withBody)
        {
            var m = new OutlookMail
            {
                EntryId = item.EntryID,
                StoreId = item.Parent.StoreID,
                Subject = item.Subject ?? "",
                From = SenderAddress(item),
                FromName = item.SenderName ?? "",
                To = item.To ?? "",
                Cc = item.CC ?? "",
                ReceivedTime = (DateTime)item.ReceivedTime,
                IsRead = !(bool)item.UnRead,
                Folder = folderPath,
            };
            if (withBody)
            {
                try { m.Body = item.Body; } catch (Exception) { }
                try { m.HtmlBody = item.HTMLBody; } catch (Exception) { }
            }
            int count = item.Attachments.Count;
            for (int i = 1; i <= count; i++)
            {
                try { m.Attachments.Add((string)item.Attachments.Item(i).FileName); } catch (Exception) { }
            }
            return m;
        }

        public static dynamic Item(dynamic ns, OutlookMail mail)
        {
            if (mail == null || string.IsNullOrEmpty(mail.EntryId)) throw new ArgumentException("No email (use an item from Get Outlook Mail Messages)");
            try { return ns.GetItemFromID(mail.EntryId, mail.StoreId); }
            catch (Exception ex) { throw new InvalidOperationException("Email '" + mail.Subject + "' not found any more (moved or deleted?): " + ex.Message, ex); }
        }

        /// <summary>Outlook DASL filter text: quotes doubled, % and _ escaped for LIKE.</summary>
        public static string Like(string value)
        {
            return value.Replace("'", "''").Replace("%", "[%]").Replace("_", "[_]");
        }

        /// <summary>* and ? wildcards, ; or , between several patterns, e.g. "*.xlsx;*.xls". Empty = all.</summary>
        public static bool Matches(string fileName, string patterns)
        {
            if (string.IsNullOrWhiteSpace(patterns)) return true;
            foreach (var p in patterns.Split(new[] { ';', ',' }, StringSplitOptions.RemoveEmptyEntries))
            {
                var rx = "^" + Regex.Escape(p.Trim()).Replace("\\*", ".*").Replace("\\?", ".") + "$";
                if (Regex.IsMatch(fileName, rx, RegexOptions.IgnoreCase)) return true;
            }
            return false;
        }

        public static void Release(object com)
        {
            try { if (com != null && Marshal.IsComObject(com)) Marshal.ReleaseComObject(com); } catch (Exception) { }
        }
    }
}
