using System;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using OpenRPA.Interfaces;

namespace OpenRPA.UIKit.Sap
{
    /// <summary>
    /// Talks to SAP GUI for Windows through SAP GUI Scripting, the same API UiPath's SAP activities use.
    /// The scripting engine is taken from the Running Object Table ("SAPGUI"), which also works when
    /// OpenRPA runs 64-bit and SAP GUI is 32-bit (the call goes out of process to saplogon.exe).
    /// Everything is late bound (dynamic), so no SAP GUI DLL is needed to build or load this plugin.
    /// </summary>
    public static class SapGui
    {
        public const string ScriptingHelp =
            "Check that SAP GUI Scripting is enabled: SAP GUI Options > Accessibility & Scripting > Scripting > Enable scripting " +
            "(untick the two 'Notify when...' boxes), and that the SAP system allows it (profile parameter sapgui/user_scripting = TRUE, ask SAP Basis).";

        /// <summary>The SAP GUI scripting engine (GuiApplication), or null when SAP Logon is not running.</summary>
        public static dynamic TryGetEngine()
        {
            object rot;
            try { rot = Microsoft.VisualBasic.Interaction.GetObject("SAPGUI"); }
            catch (Exception) { return null; }
            if (rot == null) return null;
            try
            {
                object engine = rot.GetType().InvokeMember("GetScriptingEngine", BindingFlags.InvokeMethod, null, rot, null);
                return engine;
            }
            catch (Exception ex)
            {
                throw new InvalidOperationException("SAP Logon is running, but its scripting engine is not available. " + ScriptingHelp, ex.InnerException ?? ex);
            }
        }

        public static dynamic GetEngine(TimeSpan timeout)
        {
            var sw = Stopwatch.StartNew();
            do
            {
                var engine = TryGetEngine();
                if (engine != null) return engine;
                if (sw.Elapsed < timeout) System.Threading.Thread.Sleep(1000);
            } while (sw.Elapsed < timeout);
            throw new TimeoutException("SAP Logon is not running (no SAP GUI scripting engine within " + timeout + "). Start it with the SAP Logon activity first.");
        }

        public static string FindSapLogon(string configured)
        {
            if (!string.IsNullOrWhiteSpace(configured)) return configured;
            var candidates = new[]
            {
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86), @"SAP\FrontEnd\SAPgui\saplogon.exe"),
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), @"SAP\FrontEnd\SAPgui\saplogon.exe"),
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), @"SAP\FrontEnd\SAPGUI\saplogon.exe"),
            };
            foreach (var c in candidates) if (File.Exists(c)) return c;
            return "saplogon.exe";
        }

        public static int Count(dynamic collection)
        {
            try { return (int)collection.Count; } catch (Exception) { return 0; }
        }

        /// <summary>Find a session: by id (e.g. "/app/con[0]/ses[0]"), else the one with focus, else the first one.</summary>
        public static dynamic FindSession(dynamic engine, string sessionId, bool preferLoginScreen = false)
        {
            if (!string.IsNullOrWhiteSpace(sessionId))
            {
                try { return engine.FindById(sessionId.Trim()); }
                catch (Exception ex) { throw new ArgumentException("SAP session '" + sessionId + "' not found: " + ex.Message, ex); }
            }
            dynamic first = null;
            int connections = Count(engine.Connections);
            for (int c = 0; c < connections; c++)
            {
                dynamic conn = engine.Connections.ElementAt(c);
                int sessions = Count(conn.Children);
                for (int s = 0; s < sessions; s++)
                {
                    dynamic session = conn.Children.ElementAt(s);
                    if (first == null) first = session;
                    if (preferLoginScreen && Program(session) == "SAPMSYST") return session;
                }
            }
            if (!preferLoginScreen)
            {
                try { var active = engine.ActiveSession; if (active != null) return active; } catch (Exception) { }
            }
            if (first == null) throw new InvalidOperationException("No SAP session is open. Use the SAP Logon activity first.");
            return first;
        }

        public static long WindowHandle(dynamic session)
        {
            try { return Convert.ToInt64(session.FindById("wnd[0]").Handle); } catch (Exception) { return 0; }
        }

        /// <summary>
        /// The session to use: explicit id, else the enclosing SAP Logon / Use Application scope
        /// (its session id, or the SAP window it points at), else the default rule of FindSession.
        /// </summary>
        public static dynamic SessionFor(dynamic engine, string sessionId, UIKitAppScope scope, bool preferLoginScreen = false)
        {
            if (!string.IsNullOrWhiteSpace(sessionId)) return FindSession(engine, sessionId);
            if (scope != null)
            {
                if (!string.IsNullOrWhiteSpace(scope.SapSessionId))
                {
                    try { return engine.FindById(scope.SapSessionId); } catch (Exception) { }
                }
                if (scope.Hwnd != 0)
                {
                    int connections = Count(engine.Connections);
                    for (int c = 0; c < connections; c++)
                    {
                        dynamic conn = engine.Connections.ElementAt(c);
                        int sessions = Count(conn.Children);
                        for (int s = 0; s < sessions; s++)
                        {
                            dynamic session = conn.Children.ElementAt(s);
                            if (WindowHandle(session) == scope.Hwnd) return session;
                        }
                    }
                }
            }
            return FindSession(engine, null, preferLoginScreen);
        }

        public static string Program(dynamic session)
        {
            try { return (string)session.Info.Program; } catch (Exception) { return ""; }
        }

        public static string Transaction(dynamic session)
        {
            try { return (string)session.Info.Transaction; } catch (Exception) { return ""; }
        }

        /// <summary>The logged-in user of a session ("" on the login screen or when unknown).</summary>
        public static string User(dynamic session)
        {
            try { return ((string)session.Info.User ?? "").Trim(); } catch (Exception) { return ""; }
        }

        public static string Client(dynamic session)
        {
            try { return ((string)session.Info.Client ?? "").Trim(); } catch (Exception) { return ""; }
        }

        /// <summary>True when the session is past the login screen (program SAPMSYST).</summary>
        public static bool IsLoggedIn(dynamic session)
        {
            var program = Program(session);
            return !string.IsNullOrEmpty(program) && program != "SAPMSYST";
        }

        public static void WaitWhileBusy(dynamic session, TimeSpan timeout)
        {
            var sw = Stopwatch.StartNew();
            while (sw.Elapsed < timeout)
            {
                bool busy;
                try { busy = (bool)session.Busy; } catch (Exception) { busy = false; }
                if (!busy) return;
                System.Threading.Thread.Sleep(200);
            }
        }

        /// <summary>Status bar message type (S, W, E, A, I or empty) and text of the main window.</summary>
        public static string Status(dynamic session, out string text)
        {
            text = "";
            try
            {
                dynamic sbar = session.FindById("wnd[0]/sbar");
                text = (string)sbar.Text;
                return (string)sbar.MessageType;
            }
            catch (Exception) { return ""; }
        }

        public static void ThrowOnError(dynamic session, string what)
        {
            string text;
            var type = Status(session, out text);
            if (type == "E" || type == "A")
                throw new InvalidOperationException(what + ": SAP says: " + text);
            if (!string.IsNullOrEmpty(text)) Log.Information(what + ": SAP status: " + text);
        }

        public static dynamic TryFind(dynamic session, string id)
        {
            try { return session.FindById(id); } catch (Exception) { return null; }
        }

        public static void Focus(dynamic session)
        {
            try
            {
                dynamic wnd = session.FindById("wnd[0]");
                try { if ((bool)wnd.Iconic) wnd.Restore(); } catch (Exception) { }
                Microsoft.VisualBasic.Interaction.AppActivate((string)wnd.Text);
            }
            catch (Exception) { }
        }

        public static string Plain(System.Security.SecureString secure)
        {
            if (secure == null) return null;
            return new System.Net.NetworkCredential(string.Empty, secure).Password;
        }
    }
}
