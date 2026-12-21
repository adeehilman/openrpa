using System;
using System.Activities;
using System.Activities.Presentation;
using System.Activities.Presentation.Converters;
using System.Activities.Presentation.Model;
using System.Activities.Presentation.View;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Media;

namespace OpenRPA.UIKit.Designers
{
    /// <summary>
    /// A designer built from the activity's own properties, so activity packages need no .xaml
    /// (and can be built on Linux). Use it on any activity:
    ///   [Designer(typeof(OpenRPA.UIKit.Designers.AutoDesigner), typeof(System.ComponentModel.Design.IDesigner))]
    /// It shows, in declaration order:
    ///   - every InArgument/OutArgument/InOutArgument in category "Input" or "Output", or marked
    ///     [RequiredArgument] (all arguments when none of them is), as a label + expression box;
    ///   - every property of type Activity (e.g. Body) as a drop area.
    /// Everything else stays in the Properties panel. [Browsable(false)] hides a property.
    /// Labels come from [DisplayName], hints and tooltips from [Description].
    /// </summary>
    public class AutoDesigner : ActivityDesigner
    {
        private static readonly ArgumentToExpressionConverter Converter = new ArgumentToExpressionConverter();

        protected override void OnModelItemChanged(object newItem)
        {
            base.OnModelItemChanged(newItem);
            try { Content = Build(newItem as ModelItem); }
            catch (Exception ex) { Content = new TextBlock { Text = "Designer error: " + ex.Message, Foreground = Brushes.DarkRed }; }
            EnsureImportsOnce(newItem as ModelItem);
        }

        private bool importsChecked;
        /// <summary>
        /// Once per designer (on drop and on open), after the designer has finished loading:
        /// add the namespaces this activity needs to the workflow's Imports.
        /// </summary>
        private void EnsureImportsOnce(ModelItem item)
        {
            if (importsChecked || item == null) return;
            importsChecked = true;
            Dispatcher.BeginInvoke(new Action(() => ImportHelper.EnsureImports(Context, item)),
                System.Windows.Threading.DispatcherPriority.ApplicationIdle);
        }

        private static T Attribute<T>(ModelProperty property) where T : Attribute
        {
            try { return property.Attributes.OfType<T>().FirstOrDefault(); } catch (Exception) { return null; }
        }

        private static bool IsArgument(Type type, out Type valueType, out string direction)
        {
            valueType = null;
            direction = null;
            if (type == null || !type.IsGenericType) return false;
            var definition = type.GetGenericTypeDefinition();
            if (definition == typeof(InArgument<>)) direction = "In";
            else if (definition == typeof(OutArgument<>)) direction = "Out";
            else if (definition == typeof(InOutArgument<>)) direction = "Out";
            else return false;
            valueType = type.GetGenericArguments()[0];
            return true;
        }

        private static string Label(ModelProperty property)
        {
            var display = Attribute<DisplayNameAttribute>(property);
            return display != null && !string.IsNullOrEmpty(display.DisplayName) ? display.DisplayName : property.Name;
        }

        private static string Help(ModelProperty property)
        {
            var description = Attribute<DescriptionAttribute>(property);
            return description == null ? null : description.Description;
        }

        private static string TypeName(Type type)
        {
            if (type == typeof(string)) return "Text";
            if (type.IsGenericType) return type.Name.Split('`')[0] + "<" + string.Join(", ", type.GetGenericArguments().Select(TypeName)) + ">";
            return type.Name;
        }

        private System.Windows.UIElement Build(ModelItem item)
        {
            var panel = new StackPanel { MinWidth = 260, MaxWidth = 380 };
            if (item == null) return panel;

            var properties = item.Properties.Where(p =>
            {
                var browsable = Attribute<BrowsableAttribute>(p);
                return browsable == null || browsable.Browsable;
            }).ToList();

            var arguments = new List<Tuple<ModelProperty, Type, string>>();
            foreach (var p in properties)
            {
                Type valueType; string direction;
                if (IsArgument(p.PropertyType, out valueType, out direction))
                    arguments.Add(Tuple.Create(p, valueType, direction));
            }
            var shown = arguments.Where(a =>
            {
                var category = Attribute<CategoryAttribute>(a.Item1);
                var name = category == null ? "" : category.Category;
                return name == "Input" || name == "Output" || Attribute<RequiredArgumentAttribute>(a.Item1) != null;
            }).ToList();
            if (shown.Count == 0) shown = arguments;

            if (shown.Count > 0)
            {
                var grid = new Grid();
                grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                int row = 0;
                foreach (var a in shown)
                {
                    var property = a.Item1;
                    grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
                    var required = Attribute<RequiredArgumentAttribute>(property) != null;
                    var label = new TextBlock
                    {
                        Text = Label(property) + (required ? " *" : ""),
                        VerticalAlignment = VerticalAlignment.Center,
                        Margin = new Thickness(0, 3, 8, 3),
                        Foreground = new SolidColorBrush(Color.FromRgb(0x5A, 0x65, 0x70)),
                        ToolTip = Help(property),
                    };
                    Grid.SetRow(label, row);
                    grid.Children.Add(label);

                    var box = new ExpressionTextBox
                    {
                        OwnerActivity = item,
                        ExpressionType = a.Item2,
                        UseLocationExpression = a.Item3 == "Out",
                        HintText = a.Item3 == "Out" ? "Variable (" + TypeName(a.Item2) + ")" : TypeName(a.Item2),
                        Margin = new Thickness(0, 3, 0, 3),
                        ToolTip = Help(property),
                    };
                    BindingOperations.SetBinding(box, ExpressionTextBox.ExpressionProperty, new Binding
                    {
                        Source = item,
                        Path = new PropertyPath(property.Name),
                        Mode = BindingMode.TwoWay,
                        Converter = Converter,
                        ConverterParameter = a.Item3,
                    });
                    Grid.SetRow(box, row);
                    Grid.SetColumn(box, 1);
                    grid.Children.Add(box);
                    row++;
                }
                panel.Children.Add(grid);
            }

            foreach (var p in properties.Where(p => typeof(Activity).IsAssignableFrom(p.PropertyType)))
            {
                panel.Children.Add(new TextBlock
                {
                    Text = Label(p),
                    Margin = new Thickness(0, 6, 0, 0),
                    FontSize = 11,
                    Foreground = new SolidColorBrush(Color.FromRgb(0x5A, 0x65, 0x70)),
                });
                var presenter = new WorkflowItemPresenter { HintText = "Drop activities here", MinWidth = 240, MinHeight = 40 };
                BindingOperations.SetBinding(presenter, WorkflowItemPresenter.ItemProperty, new Binding
                {
                    Source = item,
                    Path = new PropertyPath(p.Name),
                    Mode = BindingMode.TwoWay,
                });
                panel.Children.Add(new Border
                {
                    BorderBrush = new SolidColorBrush(Color.FromRgb(0xD0, 0xD7, 0xDE)),
                    BorderThickness = new Thickness(1),
                    Margin = new Thickness(0, 4, 0, 0),
                    Padding = new Thickness(2),
                    Child = presenter,
                });
            }
            return panel;
        }
    }
}
