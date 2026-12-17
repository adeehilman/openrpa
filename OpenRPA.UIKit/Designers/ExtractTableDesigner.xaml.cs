using System;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using OpenRPA.Interfaces;

namespace OpenRPA.UIKit.Designers
{
    public partial class ExtractTableDesigner
    {
        public ExtractTableDesigner()
        {
            InitializeComponent();
        }

        /// <summary>Find the target with the activity's settings, read up to 50 rows, show them in a grid.</summary>
        private void Preview_Click(object sender, RoutedEventArgs e)
        {
            string selector = null;
            try { selector = ModelItem.GetValue<string>("Selector"); } catch (Exception) { }
            if (string.IsNullOrWhiteSpace(selector)) { PreviewStatus.Text = "Indicate the table first"; return; }
            bool strict = true, fuzzy = true, header = false;
            double threshold = 0.7;
            try
            {
                strict = (bool)ModelItem.Properties["UseStrict"].ComputedValue;
                fuzzy = (bool)ModelItem.Properties["UseFuzzy"].ComputedValue;
                threshold = (double)ModelItem.Properties["FuzzyThreshold"].ComputedValue;
                header = (bool)ModelItem.Properties["FirstRowIsHeader"].ComputedValue;
            }
            catch (Exception) { }
            PreviewStatus.Text = "Reading...";
            Task.Run(() =>
            {
                try
                {
                    var found = TargetResolver.Resolve(selector, strict, fuzzy, threshold, false, null, null, TimeSpan.FromSeconds(5));
                    if (found == null) { Dispatcher.Invoke(() => PreviewStatus.Text = "Table not found"); return; }
                    string method;
                    var table = TableExtractor.Extract(found.Element, 50, header, out method);
                    Dispatcher.Invoke(() =>
                    {
                        PreviewStatus.Text = string.Format("{0} rows x {1} columns ({2})", table.Rows.Count, table.Columns.Count, method);
                        var window = new Window
                        {
                            Title = "Extract Table Data - preview (first 50 rows)",
                            Width = 900, Height = 500,
                            WindowStartupLocation = WindowStartupLocation.CenterScreen,
                            Content = new DataGrid { ItemsSource = table.DefaultView, IsReadOnly = true, AutoGenerateColumns = true },
                        };
                        window.Show();
                    });
                }
                catch (Exception ex)
                {
                    Dispatcher.Invoke(() => PreviewStatus.Text = "Error: " + ex.Message);
                }
            });
        }
    }
}
