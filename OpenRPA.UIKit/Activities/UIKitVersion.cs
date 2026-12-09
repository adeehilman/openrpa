using System;
using System.Activities;
using System.ComponentModel;
using System.Reflection;
using OpenRPA.Interfaces;

namespace OpenRPA.UIKit
{
    /// <summary>
    /// Shows which version of the OpenRPA.UIKit plugin is loaded and from where.
    /// Used to prove that an update (manual copy or the launcher) really arrived.
    /// </summary>
    [DisplayName("UIKit Version")]
    [Description("Returns the version of the loaded OpenRPA.UIKit plugin and writes it to the output window.")]
    public class UIKitVersion : CodeActivity
    {
        [Category("Output")]
        public OutArgument<string> Version { get; set; }

        protected override void Execute(CodeActivityContext context)
        {
            var assembly = typeof(UIKitVersion).Assembly;
            var info = assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>();
            var version = info != null ? info.InformationalVersion : assembly.GetName().Version.ToString();
            var message = "OpenRPA.UIKit " + version + " loaded from " + assembly.Location;
            Log.Output(message);
            Version.Set(context, version);
        }
    }
}
