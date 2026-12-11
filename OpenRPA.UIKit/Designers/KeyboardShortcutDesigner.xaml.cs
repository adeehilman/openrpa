namespace OpenRPA.UIKit.Designers
{
    public partial class KeyboardShortcutDesigner
    {
        public KeyboardShortcutDesigner()
        {
            InitializeComponent();
        }

        private void Record_Click(object sender, System.Windows.RoutedEventArgs e)
        {
            var window = new ShortcutRecorder();
            window.Owner = System.Windows.Window.GetWindow(this);
            if (window.ShowDialog() == true && !string.IsNullOrEmpty(window.Shortcut))
            {
                ModelItem.Properties["Shortcut"].SetValue(new System.Activities.InArgument<string>()
                {
                    Expression = new System.Activities.Expressions.Literal<string>(window.Shortcut)
                });
            }
        }
    }
}
