using Microsoft.Office.Interop.Outlook;
using OpenRPA.Interfaces;
using System;
using System.Activities;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;

namespace OpenRPA.OutlookDesktop.Activities
{
    [System.ComponentModel.Designer(typeof(SaveOutlookMailMessageDesigner), typeof(System.ComponentModel.Design.IDesigner))]
    [System.Drawing.ToolboxBitmap(typeof(ResFinder), "Resources.toolbox.saveoutlookmailmessage.png")]
    [LocalizedToolboxTooltip("activity_saveoutlookmailmessage_tooltip", typeof(Resources.strings))]
    [LocalizedDisplayName("activity_saveoutlookmailmessage", typeof(Resources.strings))]
    public sealed class SaveOutlookMailMessage : CodeActivity
    {
        [RequiredArgument, Category("Input")]
        public InArgument<OutlookMailMessage> Message { get; set; }
        [RequiredArgument, Category("Input")]
        public InArgument<string> Folder { get; set; }
        [Category("Input")]
        [Description("File name without folder. Empty uses the subject")]
        public InArgument<string> Filename { get; set; }
        [Category("Output")]
        public OutArgument<string> FilePath { get; set; }
        protected override void Execute(CodeActivityContext context)
        {
            var message = OutlookHelper.Require(Message.Get(context));
            var filename = Filename.Get(context);
            if (string.IsNullOrEmpty(filename)) filename = message.Subject;
            if (string.IsNullOrEmpty(filename)) filename = "no_subject";
            filename = string.Concat(filename.Split(System.IO.Path.GetInvalidFileNameChars()));
            if (!filename.ToLower().EndsWith(".msg")) filename += ".msg";
            var folder = Folder.Get(context);
            System.IO.Directory.CreateDirectory(folder);
            var path = System.IO.Path.Combine(folder, filename);
            message.MailItem.SaveAs(path, OlSaveAsType.olMSGUnicode);
            FilePath.Set(context, path);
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
