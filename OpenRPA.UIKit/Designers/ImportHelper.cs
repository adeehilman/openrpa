using System;
using System.Activities;
using System.Activities.Expressions;
using System.Activities.Presentation;
using System.Activities.Presentation.Hosting;
using System.Activities.Presentation.Model;
using System.Activities.Presentation.Services;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Reflection;
using OpenRPA.Interfaces;

namespace OpenRPA.UIKit.Designers
{
    /// <summary>
    /// Adds the namespaces an activity needs (its own and those of its argument types, e.g.
    /// OpenRPA.UIKit.Outlook for List&lt;OutlookMail&gt;) to the workflow's Imports, so expressions and
    /// variables of those types compile without the user adding the import by hand.
    /// Only missing namespaces are added, so opening a workflow that has them changes nothing.
    /// </summary>
    public static class ImportHelper
    {
        public static void EnsureImports(EditingContext context, ModelItem item)
        {
            if (context == null || item == null) return;
            try
            {
                var wanted = NamespacesFor(item.ItemType);
                if (wanted.Count == 0) return;

                var imported = context.Items.GetValue<ImportedNamespaceContextItem>();
                try { imported.EnsureInitialized(context); } catch (Exception) { }
                var missing = wanted.Where(ns => !imported.ImportedNamespaces.Contains(ns)).ToList();
                if (missing.Count == 0) return;

                var modelService = context.Services.GetService<ModelService>();
                var root = modelService == null ? null : modelService.Root;
                if (root == null) return;

                if (!AddThroughImportsModel(root, missing)) AddToRootObject(root, missing);

                foreach (var ns in missing)
                {
                    if (!imported.ImportedNamespaces.Contains(ns)) imported.ImportedNamespaces.Add(ns);
                }
                context.Items.SetValue(imported);
                AddAssemblyReference(context, item.ItemType);
                Log.Information("UIKit: added imports " + string.Join(", ", missing));
            }
            catch (Exception ex)
            {
                Log.Error("UIKit EnsureImports: " + ex.ToString());
            }
        }

        /// <summary>The activity's namespace and the namespaces of every type its arguments use.</summary>
        public static List<string> NamespacesFor(Type activityType)
        {
            var result = new List<string>();
            Add(result, activityType);
            foreach (var p in activityType.GetProperties(BindingFlags.Public | BindingFlags.Instance))
            {
                var t = p.PropertyType;
                if (t.IsGenericType && typeof(Argument).IsAssignableFrom(t)) Add(result, t.GetGenericArguments()[0]);
            }
            return result;
        }

        private static void Add(List<string> result, Type type)
        {
            if (type == null) return;
            if (type.IsArray) { Add(result, type.GetElementType()); return; }
            if (!string.IsNullOrEmpty(type.Namespace) && !result.Contains(type.Namespace)) result.Add(type.Namespace);
            if (type.IsGenericType)
            {
                foreach (var arg in type.GetGenericArguments()) Add(result, arg);
            }
        }

        /// <summary>
        /// The designer keeps the Imports panel in a collection property "Imports" on the root,
        /// holding its own (non-public) NamespaceData items. Adding there is what the Imports panel
        /// does, so it is saved and can be undone like a manual import.
        /// </summary>
        private static bool AddThroughImportsModel(ModelItem root, List<string> namespaces)
        {
            try
            {
                var property = root.Properties["Imports"];
                var imports = property == null ? null : property.Collection;
                if (imports == null) return false;
                var dataType = typeof(WorkflowDesigner).Assembly.GetTypes().FirstOrDefault(t => t.Name == "NamespaceData");
                var nsProperty = dataType == null ? null : dataType.GetProperty("Namespace", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                if (nsProperty == null) return false;
                using (var scope = root.BeginEdit("Add imports"))
                {
                    foreach (var ns in namespaces)
                    {
                        var data = Activator.CreateInstance(dataType, true);
                        nsProperty.SetValue(data, ns);
                        imports.Add(data);
                    }
                    scope.Complete();
                }
                return true;
            }
            catch (Exception ex)
            {
                Log.Debug("UIKit EnsureImports (Imports model): " + ex.Message);
                return false;
            }
        }

        /// <summary>Fallback: write the imports straight onto the root ActivityBuilder.</summary>
        private static void AddToRootObject(ModelItem root, List<string> namespaces)
        {
            var builder = root.GetCurrentValue() as ActivityBuilder;
            if (builder == null) return;
            var existing = TextExpression.GetNamespacesForImplementation(builder);
            var list = existing == null ? new Collection<string>() : new Collection<string>(existing.ToList());
            foreach (var ns in namespaces) if (!list.Contains(ns)) list.Add(ns);
            TextExpression.SetNamespacesForImplementation(builder, list);
        }

        private static void AddAssemblyReference(EditingContext context, Type type)
        {
            var acci = context.Items.GetValue<AssemblyContextControlItem>();
            // null means "everything loaded" to OpenRPA; adding one name would narrow it.
            if (acci == null || acci.ReferencedAssemblyNames == null) return;
            var name = type.Assembly.GetName();
            if (acci.ReferencedAssemblyNames.Any(n => n.FullName == name.FullName)) return;
            acci.ReferencedAssemblyNames.Add(name);
            context.Items.SetValue(acci);
        }
    }
}
