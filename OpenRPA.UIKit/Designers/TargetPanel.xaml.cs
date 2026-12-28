using System;
using System.Activities;
using System.Activities.Expressions;
using System.Activities.Presentation.Model;
using System.ComponentModel;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using OpenRPA.Interfaces;

namespace OpenRPA.UIKit.Designers
{
    /// <summary>
    /// The target card every UIKit activity shows: a screenshot of the target, a short description,
    /// and Indicate / Selector / Highlight buttons. It reads and writes the activity's
    /// Selector and Image properties (and FilePath for Use Application/Browser).
    /// </summary>
    public partial class TargetPanel : UserControl
    {
        public TargetPanel()
        {
            InitializeComponent();
        }

        public static readonly DependencyProperty ModelItemProperty = DependencyProperty.Register(
            "ModelItem", typeof(ModelItem), typeof(TargetPanel), new PropertyMetadata(null, OnModelItemChanged));

        public ModelItem ModelItem
        {
            get { return (ModelItem)GetValue(ModelItemProperty); }
            set { SetValue(ModelItemProperty, value); }
        }

        public static readonly DependencyProperty WindowModeProperty = DependencyProperty.Register(
            "WindowMode", typeof(bool), typeof(TargetPanel), new PropertyMetadata(false, OnWindowModeChanged));

        /// <summary>true for Use Application/Browser: indicate picks the whole application window.</summary>
        public bool WindowMode
        {
            get { return (bool)GetValue(WindowModeProperty); }
            set { SetValue(WindowModeProperty, value); }
        }

        public static readonly DependencyProperty OptionalProperty = DependencyProperty.Register(
            "Optional", typeof(bool), typeof(TargetPanel), new PropertyMetadata(false, OnWindowModeChanged));

        /// <summary>true when the activity also works without a target (Keyboard Shortcuts).</summary>
        public bool Optional
        {
            get { return (bool)GetValue(OptionalProperty); }
            set { SetValue(OptionalProperty, value); }
        }

        private static void OnModelItemChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            var panel = (TargetPanel)d;
            var old = e.OldValue as ModelItem;
            if (old != null) old.PropertyChanged -= panel.ModelItem_PropertyChanged;
            var now = e.NewValue as ModelItem;
            if (now != null) now.PropertyChanged += panel.ModelItem_PropertyChanged;
            panel.Refresh();
        }

        private static void OnWindowModeChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            ((TargetPanel)d).Refresh();
        }

        private void ModelItem_PropertyChanged(object sender, PropertyChangedEventArgs e)
        {
            if (e.PropertyName == "Image" || e.PropertyName == "Selector") Refresh();
        }

        private string SelectorValue()
        {
            if (ModelItem == null) return null;
            try { return ModelItem.GetValue<string>("Selector"); } catch (Exception) { return null; }
        }

        private void Refresh()
        {
            IndicateButton.Content = WindowMode ? "Indicate application" : "Indicate target on screen";
            Placeholder.Text = WindowMode ? "No application yet: click 'Indicate application'"
                : Optional ? "No target: keys go to the application window" : "No target yet: click 'Indicate target on screen'";
            if (ModelItem == null) return;
            var selector = SelectorValue();
            Summary.Text = UIKitHelpers.Describe(selector, WindowMode);
            string image = null;
            try { image = ModelItem.Properties["Image"].ComputedValue as string; } catch (Exception) { }
            if (string.IsNullOrEmpty(image))
            {
                Preview.Source = null;
                Placeholder.Visibility = Visibility.Visible;
                if (!string.IsNullOrEmpty(selector)) Placeholder.Text = "(no screenshot)";
                return;
            }
            try
            {
                var bitmap = Task.Run(() => Interfaces.Image.Util.LoadBitmap(image)).Result;
                if (bitmap == null) { Preview.Source = null; Placeholder.Visibility = Visibility.Visible; return; }
                using (bitmap)
                {
                    Preview.Source = Interfaces.Image.Util.BitmapToImageSource(bitmap, Interfaces.Image.Util.ActivityPreviewImageWidth, Interfaces.Image.Util.ActivityPreviewImageHeight);
                }
                Placeholder.Visibility = Visibility.Collapsed;
            }
            catch (Exception ex)
            {
                Log.Debug("UIKit: preview failed: " + ex.Message);
                Preview.Source = null;
                Placeholder.Visibility = Visibility.Visible;
            }
        }

        private void Apply(IndicateResult result)
        {
            if (result == null || ModelItem == null || string.IsNullOrEmpty(result.Selector)) return;
            using (var edit = ModelItem.BeginEdit("Indicate"))
            {
                ModelItem.Properties["Selector"].SetValue(new InArgument<string>() { Expression = new Literal<string>(result.Selector) });
                if (ModelItem.Properties["Image"] != null) ModelItem.Properties["Image"].SetValue(result.Image);
                if (WindowMode && !string.IsNullOrEmpty(result.ProcessPath) && ModelItem.Properties["FilePath"] != null)
                {
                    string current = null;
                    try { current = ModelItem.GetValue<string>("FilePath"); } catch (Exception) { }
                    if (string.IsNullOrEmpty(current))
                        ModelItem.Properties["FilePath"].SetValue(new InArgument<string>() { Expression = new Literal<string>(result.ProcessPath) });
                }
                edit.Complete();
            }
            Refresh();
        }

        private void Indicate_Click(object sender, RoutedEventArgs e)
        {
            if (WindowMode) Indicator.Indicate(true, Apply);
            else Indicator.IndicateInScope(DesignScope.Find(ModelItem), Apply);
        }

        private void Explorer_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                Apply(Indicator.Explore(SelectorValue(), WindowMode));
            }
            catch (Exception ex)
            {
                MessageBox.Show("Selector window failed: " + ex.Message, "UIKit");
            }
        }

        private void Highlight_Click(object sender, RoutedEventArgs e)
        {
            var selector = SelectorValue();
            if (string.IsNullOrWhiteSpace(selector)) { Summary.Text = "Nothing to highlight yet"; return; }
            var windowMode = WindowMode;
            bool strict = true, fuzzy = true;
            double threshold = 0.7;
            try
            {
                if (ModelItem.Properties["UseStrict"] != null) strict = (bool)ModelItem.Properties["UseStrict"].ComputedValue;
                if (ModelItem.Properties["UseFuzzy"] != null) fuzzy = (bool)ModelItem.Properties["UseFuzzy"].ComputedValue;
                if (ModelItem.Properties["FuzzyThreshold"] != null) threshold = (double)ModelItem.Properties["FuzzyThreshold"].ComputedValue;
            }
            catch (Exception) { }
            // Search where the activity will search when it runs: in the enclosing application's window.
            var scope = windowMode ? null : DesignScope.Find(ModelItem);
            Summary.Text = "Searching...";
            Task.Run(() =>
            {
                string message;
                try
                {
                    if (windowMode)
                    {
                        var window = UIKitHelpers.FindWindow(selector, TimeSpan.FromSeconds(3));
                        if (window != null) { window.Highlight(false, System.Drawing.Color.Red, TimeSpan.FromSeconds(1)); message = "Found the window"; }
                        else message = "Window not found";
                    }
                    else
                    {
                        var window = scope != null && scope.IsIndicated ? scope.FindWindow(TimeSpan.Zero) : null;
                        var found = TargetResolver.Resolve(selector, strict, fuzzy, threshold, false, null, null, TimeSpan.FromSeconds(3), window);
                        if (found != null)
                        {
                            new UIElement(found.Element).Highlight(false, System.Drawing.Color.Red, TimeSpan.FromSeconds(1));
                            message = string.Format("Found with {0} selector (score {1:0.00})", found.Method, found.Score);
                        }
                        else message = "Target not found";
                    }
                }
                catch (Exception ex)
                {
                    message = "Error: " + ex.Message;
                }
                Dispatcher.Invoke(() => Summary.Text = message);
            });
        }
    }
}
