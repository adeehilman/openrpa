using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Linq;
using FlaUI.Core.AutomationElements;
using FlaUI.Core.Definitions;
using Newtonsoft.Json.Linq;
using OpenRPA.Interfaces;
using OpenRPA.Windows;

namespace OpenRPA.UIKit
{
    public class ResolveResult
    {
        /// <summary>The Windows element; null when the target was found through SAP GUI Scripting.</summary>
        public AutomationElement Element { get; set; }
        public Sap.SapElement Sap { get; set; }

        /// <summary>The element to read, write and click, whichever way it was found.</summary>
        public IElement Ui { get { return Sap != null ? (IElement)Sap : new UIElement(Element); } }

        public void BringToFront()
        {
            if (Sap != null) OpenRPA.UIKit.Sap.SapGui.Focus(Sap.Session);
            else UIKitHelpers.BringToFront(Element);
        }

        /// <summary>Strict, Fuzzy, Anchor or SAP: which targeting method found the element.</summary>
        public string Method { get; set; }
        public double Score { get; set; }
        public ElementAttributes Attributes { get; set; }
    }

    /// <summary>
    /// Finds a target the way UiPath's "Targeting methods" do: several methods are tried in a
    /// fixed order and the first one that finds the element wins.
    ///   1. Strict: OpenRPA's own Windows selector (every enabled attribute must match).
    ///   2. Fuzzy: every element of the target's ControlType in the window is scored for
    ///      similarity to the selector's last item; the best one at or above the threshold wins.
    ///   3. Anchor: find a label by its text, then take the nearest element of the target's
    ///      ControlType on the given side of it.
    /// The selector is the JSON an OpenRPA Windows recorder or Get Element produces:
    /// item 0 = process, item 1 = window, last item = the target element.
    /// </summary>
    public static class TargetResolver
    {
        public static ResolveResult Resolve(string selectorJson, bool useStrict, bool useFuzzy, double fuzzyThreshold,
            bool useAnchor, string anchorText, string anchorDirection, TimeSpan timeout)
        {
            return Resolve(selectorJson, useStrict, useFuzzy, fuzzyThreshold, useAnchor, anchorText, anchorDirection, timeout, null);
        }

        /// <summary>
        /// Same as above. When scopeWindow is given (the window of an enclosing Use Application/Browser),
        /// Fuzzy and Anchor search only inside that window, and a Strict match in another window is ignored.
        /// </summary>
        public static ResolveResult Resolve(string selectorJson, bool useStrict, bool useFuzzy, double fuzzyThreshold,
            bool useAnchor, string anchorText, string anchorDirection, TimeSpan timeout, AutomationElement scopeWindow)
        {
            if (string.IsNullOrWhiteSpace(selectorJson)) throw new ArgumentException("Selector is empty");
            var sapId = Sap.SapTarget.IdOf(selectorJson);
            if (sapId != null)
                return Sap.SapTarget.Resolve(sapId, timeout, scopeWindow == null ? null : new UIKitAppScope { Hwnd = UIKitHelpers.Handle(scopeWindow) });
            var items = JArray.Parse(selectorJson);
            if (items.Count < 2) throw new ArgumentException("Selector needs at least a process/window item and a target item");
            var target = ReadAttributes(items.Last as JObject);
            var sw = Stopwatch.StartNew();
            int round = 0;
            do
            {
                round++;
                if (useStrict)
                {
                    var found = Strict(selectorJson);
                    if (found != null && scopeWindow != null && !InWindow(found, scopeWindow)) found = null;
                    if (found != null)
                    {
                        Log.Information("UIKit: target found with Strict selector (round " + round + ")");
                        return new ResolveResult { Element = found, Method = "Strict", Score = 1, Attributes = Describe(found) };
                    }
                }
                if (useFuzzy || useAnchor)
                {
                    var windows = scopeWindow != null ? new List<AutomationElement> { scopeWindow } : Windows(items);
                    if (useFuzzy)
                    {
                        var fuzzy = Fuzzy(windows, target, fuzzyThreshold);
                        if (fuzzy != null)
                        {
                            Log.Information(string.Format("UIKit: target found with Fuzzy selector, score {0:0.00} (round {1}): {2}", fuzzy.Score, round, fuzzy.Attributes));
                            return fuzzy;
                        }
                    }
                    if (useAnchor && !string.IsNullOrWhiteSpace(anchorText))
                    {
                        var anchored = Anchor(windows, target, anchorText, anchorDirection);
                        if (anchored != null)
                        {
                            Log.Information(string.Format("UIKit: target found with Anchor '{0}' (round {1}): {2}", anchorText, round, anchored.Attributes));
                            return anchored;
                        }
                    }
                }
                if (sw.Elapsed < timeout) System.Threading.Thread.Sleep(500);
            } while (sw.Elapsed < timeout);
            return null;
        }

        public static ElementAttributes ReadAttributes(JObject item)
        {
            var result = new ElementAttributes();
            if (item == null) return result;
            result.Name = Value(item, "Name");
            result.ControlType = Value(item, "ControlType");
            result.ClassName = Value(item, "ClassName");
            result.AutomationId = Value(item, "AutomationId") ?? Value(item, "SapId");
            return result;
        }

        private static string Value(JObject item, string name)
        {
            var token = item.Properties().FirstOrDefault(p => string.Equals(p.Name, name, StringComparison.OrdinalIgnoreCase));
            return token == null ? null : token.Value.ToString();
        }

        public static ElementAttributes Describe(AutomationElement element)
        {
            var result = new ElementAttributes();
            try { if (element.Properties.Name.IsSupported) result.Name = element.Properties.Name.ValueOrDefault; } catch (Exception) { }
            try { if (element.Properties.ControlType.IsSupported) result.ControlType = element.Properties.ControlType.ValueOrDefault.ToString(); } catch (Exception) { }
            try { if (element.Properties.ClassName.IsSupported) result.ClassName = element.Properties.ClassName.ValueOrDefault; } catch (Exception) { }
            try { if (element.Properties.AutomationId.IsSupported) result.AutomationId = element.Properties.AutomationId.ValueOrDefault; } catch (Exception) { }
            return result;
        }

        /// <summary>Is the element inside the given top-level window (or in a dialog, menu or dropdown that belongs to it)?</summary>
        private static bool InWindow(AutomationElement element, AutomationElement window)
        {
            try
            {
                var top = UIKitHelpers.TopWindow(element);
                long a = UIKitHelpers.Handle(top), b = UIKitHelpers.Handle(window);
                if (a != 0 && b != 0) return Win32Window.BelongsTo(a, b);
                return element.Properties.ProcessId.ValueOrDefault == window.Properties.ProcessId.ValueOrDefault;
            }
            catch (Exception)
            {
                return true;
            }
        }

        private static AutomationElement Strict(string selectorJson)
        {
            try
            {
                var elements = WindowsSelector.GetElementsWithuiSelector(new WindowsSelector(selectorJson), null, 1, null);
                if (elements != null && elements.Length > 0) return elements[0].RawElement as AutomationElement;
            }
            catch (Exception ex)
            {
                Log.Debug("UIKit: strict search failed: " + ex.Message);
            }
            return null;
        }

        /// <summary>The window(s) the target lives in: the selector's first two items.</summary>
        private static List<AutomationElement> Windows(JArray items)
        {
            var result = new List<AutomationElement>();
            try
            {
                var windowSelector = new JArray(items[0], items[1]).ToString();
                var elements = WindowsSelector.GetElementsWithuiSelector(new WindowsSelector(windowSelector), null, 5, null);
                if (elements != null)
                {
                    foreach (var e in elements)
                    {
                        var raw = e.RawElement as AutomationElement;
                        if (raw != null) result.Add(raw);
                    }
                }
            }
            catch (Exception ex)
            {
                Log.Debug("UIKit: window search failed: " + ex.Message);
            }
            return result;
        }

        private static AutomationElement[] Candidates(AutomationElement window, ElementAttributes target)
        {
            try
            {
                ControlType controlType;
                if (!string.IsNullOrEmpty(target.ControlType) && Enum.TryParse(target.ControlType, true, out controlType))
                    return window.FindAllDescendants(window.ConditionFactory.ByControlType(controlType));
                return window.FindAllDescendants();
            }
            catch (Exception ex)
            {
                Log.Debug("UIKit: listing candidates failed: " + ex.Message);
                return new AutomationElement[] { };
            }
        }

        private static ResolveResult Fuzzy(List<AutomationElement> windows, ElementAttributes target, double threshold)
        {
            ResolveResult best = null;
            foreach (var window in windows)
            {
                foreach (var candidate in Candidates(window, target))
                {
                    var attributes = Describe(candidate);
                    var score = FuzzyMatch.Score(target, attributes);
                    if (score >= threshold && (best == null || score > best.Score))
                        best = new ResolveResult { Element = candidate, Method = "Fuzzy", Score = score, Attributes = attributes };
                }
            }
            return best;
        }

        private static ResolveResult Anchor(List<AutomationElement> windows, ElementAttributes target, string anchorText, string direction)
        {
            foreach (var window in windows)
            {
                AutomationElement anchor = null;
                double anchorScore = 0;
                AutomationElement[] all;
                try { all = window.FindAllDescendants(); } catch (Exception) { continue; }
                foreach (var e in all)
                {
                    string name = null;
                    try { name = e.Properties.Name.ValueOrDefault; } catch (Exception) { }
                    if (string.IsNullOrEmpty(name)) continue;
                    var s = FuzzyMatch.Similarity(anchorText, name);
                    if (s >= 0.8 && s > anchorScore) { anchor = e; anchorScore = s; }
                }
                if (anchor == null) continue;
                var a = anchor.BoundingRectangle;
                AutomationElement nearest = null;
                double nearestDistance = double.MaxValue;
                foreach (var candidate in Candidates(window, target))
                {
                    if (candidate.Equals(anchor)) continue;
                    Rectangle c;
                    try { c = candidate.BoundingRectangle; } catch (Exception) { continue; }
                    if (c.Width == 0 || c.Height == 0) continue;
                    if (!OnSide(a, c, direction)) continue;
                    double dx = (c.Left + c.Width / 2.0) - (a.Left + a.Width / 2.0);
                    double dy = (c.Top + c.Height / 2.0) - (a.Top + a.Height / 2.0);
                    double distance = Math.Sqrt(dx * dx + dy * dy);
                    if (distance < nearestDistance) { nearest = candidate; nearestDistance = distance; }
                }
                if (nearest != null)
                    return new ResolveResult { Element = nearest, Method = "Anchor", Score = anchorScore, Attributes = Describe(nearest) };
            }
            return null;
        }

        /// <summary>Is the candidate on the given side of the anchor (Right, Left, Below, Above; anything else = any side)?</summary>
        public static bool OnSide(Rectangle anchor, Rectangle candidate, string direction)
        {
            bool overlapsVertically = candidate.Bottom > anchor.Top && candidate.Top < anchor.Bottom;
            bool overlapsHorizontally = candidate.Right > anchor.Left && candidate.Left < anchor.Right;
            switch ((direction ?? "").Trim().ToLowerInvariant())
            {
                case "right": return candidate.Left >= anchor.Right - 5 && overlapsVertically;
                case "left": return candidate.Right <= anchor.Left + 5 && overlapsVertically;
                case "below": return candidate.Top >= anchor.Bottom - 5 && overlapsHorizontally;
                case "above": return candidate.Bottom <= anchor.Top + 5 && overlapsHorizontally;
                default: return true;
            }
        }
    }
}
