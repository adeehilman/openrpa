using System;
using System.Activities;
using System.ComponentModel;
using System.Diagnostics;
using OpenRPA.Interfaces;

namespace OpenRPA.UIKit.Sap
{
    /// <summary>
    /// Like UiPath's SAP Logon: a scope. Starts SAP Logon (path) if needed, opens a connection from the
    /// SAP Logon list by its name, then runs "Do" in that SAP window: UIKit activities inside work in
    /// it and the SAP activities inside use its session.
    /// </summary>
    [DisplayName("SAP Logon")]
    [Description("Opens a connection from the SAP Logon list (e.g. 'PRD - Production'); the activities in Do work in that SAP window.")]
    [Designer(typeof(Designers.SapLogonDesigner), typeof(System.ComponentModel.Design.IDesigner))]
    public class SAPLogon : NativeActivity
    {
        public SAPLogon()
        {
            DisplayName = "SAP Logon";
            ReuseOpenConnection = true;
            WindowState = "Unchanged";
            SapLogonPath = new InArgument<string>(@"C:\Program Files (x86)\SAP\FrontEnd\SAPgui\saplogon.exe");
            Timeout = new InArgument<TimeSpan>(TimeSpan.FromSeconds(60));
            Body = new System.Activities.Statements.Sequence { DisplayName = "Do" };
        }

        [Category("Input")]
        [DisplayName("SAP Logon path")]
        [Description("saplogon.exe. Default: C:\\Program Files (x86)\\SAP\\FrontEnd\\SAPgui\\saplogon.exe. Empty = search the usual folders.")]
        public InArgument<string> SapLogonPath { get; set; }

        [RequiredArgument]
        [Category("Input")]
        [DisplayName("Connection name")]
        [Description("Connection name exactly as in the SAP Logon list, e.g. \"PRD - Production\".")]
        public InArgument<string> ConnectionName { get; set; }

        [Category("Options")]
        [DisplayName("Reuse open connection")]
        [Description("If this connection is already open, use its session instead of opening a new one.")]
        public bool ReuseOpenConnection { get; set; }

        [Category("Options")]
        [DisplayName("Resize window")]
        [Description("Unchanged or Maximize.")]
        public string WindowState { get; set; }

        [Category("Common")]
        public InArgument<TimeSpan> Timeout { get; set; }

        [Category("Output")]
        [DisplayName("Session id")]
        [Description("e.g. /app/con[0]/ses[0].")]
        public OutArgument<string> SessionId { get; set; }

        [Category("Output")]
        [DisplayName("Output element")]
        [Description("The SAP window, for OpenRPA's other activities.")]
        public OutArgument<IElement> OutputElement { get; set; }

        [Browsable(false)]
        public Activity Body { get; set; }

        private readonly Variable<UIKitAppScope> _scope = new Variable<UIKitAppScope>("_scope");

        protected override void CacheMetadata(NativeActivityMetadata metadata)
        {
            base.CacheMetadata(metadata);
            metadata.AddImplementationVariable(_scope);
        }

        protected override void Execute(NativeActivityContext context)
        {
            var name = (ConnectionName.Get(context) ?? "").Trim();
            if (name.Length == 0) throw new ArgumentException("SAP Logon: Connection name is empty");
            var timeout = Timeout == null ? TimeSpan.FromSeconds(60) : Timeout.Get(context);

            dynamic engine = SapGui.TryGetEngine();
            if (engine == null)
            {
                var path = SapGui.FindSapLogon(SapLogonPath == null ? null : SapLogonPath.Get(context));
                Log.Information("SAP Logon: starting " + path);
                Process.Start(new ProcessStartInfo(path) { UseShellExecute = true });
                engine = SapGui.GetEngine(timeout);
            }

            dynamic session = null;
            if (ReuseOpenConnection)
            {
                int connections = SapGui.Count(engine.Connections);
                for (int c = 0; c < connections && session == null; c++)
                {
                    dynamic conn = engine.Connections.ElementAt(c);
                    string description = "";
                    try { description = (string)conn.Description; } catch (Exception) { }
                    if (string.Equals(description, name, StringComparison.OrdinalIgnoreCase) && SapGui.Count(conn.Children) > 0)
                    {
                        session = conn.Children.ElementAt(0);
                        Log.Information("SAP Logon: reusing open connection '" + name + "'");
                    }
                }
            }
            if (session == null)
            {
                Log.Information("SAP Logon: opening connection '" + name + "'");
                dynamic conn;
                try { conn = engine.OpenConnection(name, true); }
                catch (Exception ex)
                {
                    throw new InvalidOperationException("SAP Logon: cannot open connection '" + name + "'. Check the exact name in the SAP Logon list. " + ex.Message, ex);
                }
                var sw = Stopwatch.StartNew();
                while (SapGui.Count(conn.Children) == 0 && sw.Elapsed < timeout) System.Threading.Thread.Sleep(500);
                if (SapGui.Count(conn.Children) == 0) throw new TimeoutException("SAP Logon: connection '" + name + "' opened but no session window appeared within " + timeout);
                session = conn.Children.ElementAt(0);
            }
            SapGui.WaitWhileBusy(session, timeout);
            if (string.Equals((WindowState ?? "").Trim(), "Maximize", StringComparison.OrdinalIgnoreCase))
            {
                try { session.FindById("wnd[0]").Maximize(); } catch (Exception) { }
            }
            SapGui.Focus(session);

            string id = session.Id;
            long hwnd = SapGui.WindowHandle(session);
            var window = UIKitHelpers.WindowFromHandle(hwnd);
            var scope = UIKitAppScope.Create(window, window == null ? null : UIKitHelpers.SelectorFor(window));
            scope.Hwnd = hwnd;
            scope.SapSessionId = id;
            context.Properties.Add(UIKitAppScope.PropertyName, scope);
            _scope.Set(context, scope);
            SessionId.Set(context, id);
            if (window != null) OutputElement.Set(context, new UIElement(window));
            Log.Information("SAP Logon: session " + id + " (" + SapGui.Program(session) + ")");

            if (Body != null) context.ScheduleActivity(Body, OnBodyComplete);
            else scope.Release();
        }

        private void OnBodyComplete(NativeActivityContext context, ActivityInstance completedInstance)
        {
            var scope = _scope.Get(context);
            if (scope != null) scope.Release();
        }
    }

    /// <summary>
    /// Like UiPath's SAP Login: fills client, user, password and language on the SAP login screen,
    /// handles the multiple-logon popup and fails with SAP's own message when the login is refused.
    /// </summary>
    [DisplayName("SAP Login")]
    [Description("Logs in on the SAP login screen: client, user, password (use Secure password from Get Credentials) and language.")]
    [Designer(typeof(Designers.SapLoginDesigner), typeof(System.ComponentModel.Design.IDesigner))]
    public class SAPLogin : NativeActivity
    {
        public SAPLogin()
        {
            DisplayName = "SAP Login";
            MultipleLogon = "Continue";
            IfAlreadyLoggedIn = "Skip";
            CloseInfoPopups = true;
            Timeout = new InArgument<TimeSpan>(TimeSpan.FromSeconds(60));
        }

        [Category("Input")]
        [DisplayName("Session id")]
        [Description("Empty = the session of the enclosing SAP Logon / Use Application, else the one showing a login screen.")]
        public InArgument<string> SessionId { get; set; }

        [Category("Input")]
        [Description("Client (Mandant), e.g. \"100\". Empty = keep the default.")]
        public InArgument<string> Client { get; set; }

        [RequiredArgument]
        [Category("Input")]
        public InArgument<string> User { get; set; }

        [Category("Input")]
        [DisplayName("Secure password")]
        [Description("SecureString, e.g. the Password output of Get Credentials. Preferred.")]
        public InArgument<System.Security.SecureString> SecurePassword { get; set; }

        [Category("Input")]
        [Description("Plain text password. Avoid: never type a password in a workflow.")]
        public InArgument<string> Password { get; set; }

        [Category("Input")]
        [Description("Logon language, e.g. \"EN\". Empty = the user's default.")]
        public InArgument<string> Language { get; set; }

        [Category("Options")]
        [DisplayName("Multiple logon")]
        [Description("When the user is already logged on elsewhere: Continue (keep the other logons), Terminate (end the other logons) or Fail.")]
        public string MultipleLogon { get; set; }

        [Category("Options")]
        [DisplayName("If already logged in")]
        [Description("When the session is already logged in: Skip (default; continue without error, but fail if it is another user or client) or Fail.")]
        public string IfAlreadyLoggedIn { get; set; }

        [Category("Output")]
        [DisplayName("Already logged in")]
        [Description("True when the session was already logged in and the login was skipped.")]
        public OutArgument<bool> AlreadyLoggedIn { get; set; }

        [Category("Options")]
        [DisplayName("Close info popups")]
        [Description("Press Enter on information popups after login (e.g. copyright, system messages).")]
        public bool CloseInfoPopups { get; set; }

        [Category("Common")]
        public InArgument<TimeSpan> Timeout { get; set; }

        protected override void Execute(NativeActivityContext context)
        {
            var timeout = Timeout == null ? TimeSpan.FromSeconds(60) : Timeout.Get(context);
            dynamic engine = SapGui.GetEngine(TimeSpan.FromSeconds(5));
            dynamic session = SapGui.SessionFor(engine, SessionId == null ? null : SessionId.Get(context), UIKitAppScope.From(context), true);
            if (AlreadyLoggedIn != null) AlreadyLoggedIn.Set(context, false);
            if (SapGui.IsLoggedIn(session))
            {
                var currentUser = SapGui.User(session);
                var currentClient = SapGui.Client(session);
                var where = "session " + (string)session.Id + " (user " + currentUser + ", client " + currentClient + ", transaction " + SapGui.Transaction(session) + ")";
                if (string.Equals((IfAlreadyLoggedIn ?? "Skip").Trim(), "Fail", StringComparison.OrdinalIgnoreCase))
                    throw new InvalidOperationException("SAP Login: already logged in, " + where + " (If already logged in = Fail)");
                var wantedUser = (User == null ? null : User.Get(context)) ?? "";
                var wantedClient = (Client == null ? null : Client.Get(context)) ?? "";
                if (wantedUser.Trim().Length > 0 && currentUser.Length > 0 && !string.Equals(wantedUser.Trim(), currentUser, StringComparison.OrdinalIgnoreCase))
                    throw new InvalidOperationException("SAP Login: " + where + " is logged in as another user than " + wantedUser.Trim() + ". Log off that session or use another one.");
                if (wantedClient.Trim().Length > 0 && currentClient.Length > 0 && wantedClient.Trim() != currentClient)
                    throw new InvalidOperationException("SAP Login: " + where + " is logged in to another client than " + wantedClient.Trim() + ". Log off that session or use another one.");
                if (AlreadyLoggedIn != null) AlreadyLoggedIn.Set(context, true);
                Log.Information("SAP Login: already logged in, skipped: " + where);
                return;
            }

            var password = SapGui.Plain(SecurePassword == null ? null : SecurePassword.Get(context));
            if (string.IsNullOrEmpty(password)) password = Password == null ? null : Password.Get(context);
            if (string.IsNullOrEmpty(password)) throw new ArgumentException("SAP Login: no password. Set Secure password (from Get Credentials).");

            var client = Client == null ? null : Client.Get(context);
            var language = Language == null ? null : Language.Get(context);
            if (!string.IsNullOrWhiteSpace(client)) session.FindById("wnd[0]/usr/txtRSYST-MANDT").Text = client.Trim();
            session.FindById("wnd[0]/usr/txtRSYST-BNAME").Text = (User.Get(context) ?? "").Trim();
            session.FindById("wnd[0]/usr/pwdRSYST-BCODE").Text = password;
            if (!string.IsNullOrWhiteSpace(language)) session.FindById("wnd[0]/usr/txtRSYST-LANGU").Text = language.Trim();
            password = null;
            SapGui.Focus(session);
            session.FindById("wnd[0]").SendVKey(0);
            SapGui.WaitWhileBusy(session, timeout);

            // Popups after login: multiple logon, then information messages.
            for (int i = 0; i < 5; i++)
            {
                dynamic popup = SapGui.TryFind(session, "wnd[1]");
                if (popup == null) break;
                dynamic continueOption = SapGui.TryFind(session, "wnd[1]/usr/radMULTI_LOGON_OPT2");
                dynamic terminateOption = SapGui.TryFind(session, "wnd[1]/usr/radMULTI_LOGON_OPT1");
                if (continueOption != null || terminateOption != null)
                {
                    var mode = (MultipleLogon ?? "Continue").Trim();
                    if (string.Equals(mode, "Fail", StringComparison.OrdinalIgnoreCase))
                        throw new InvalidOperationException("SAP Login: user is already logged on elsewhere (Multiple logon = Fail)");
                    dynamic choice = string.Equals(mode, "Terminate", StringComparison.OrdinalIgnoreCase) ? terminateOption : continueOption;
                    if (choice == null) choice = continueOption ?? terminateOption;
                    choice.Select();
                    Log.Information("SAP Login: multiple logon, chose " + mode);
                    popup.SendVKey(0);
                }
                else if (CloseInfoPopups)
                {
                    string title = "";
                    try { title = (string)popup.Text; } catch (Exception) { }
                    Log.Information("SAP Login: closing popup '" + title + "'");
                    popup.SendVKey(0);
                }
                else break;
                SapGui.WaitWhileBusy(session, timeout);
            }

            string text;
            var type = SapGui.Status(session, out text);
            if (SapGui.Program(session) == "SAPMSYST" || type == "E" || type == "A")
                throw new InvalidOperationException("SAP Login failed" + (string.IsNullOrEmpty(text) ? "" : ": SAP says: " + text));
            Log.Information("SAP Login: logged in (" + SapGui.Transaction(session) + ")");
        }
    }

    /// <summary>
    /// Checks, without failing, whether SAP is open and a session is logged in. Use it in an If before
    /// SAP Logon / SAP Login. Never throws when SAP Logon is not running or no session is open.
    /// </summary>
    [DisplayName("SAP Check Logged In")]
    [Description("Is a SAP session logged in? Outputs True/False, the user, client and session id. Never fails when SAP is closed.")]
    [Designer(typeof(Designers.AutoDesigner), typeof(System.ComponentModel.Design.IDesigner))]
    public class SAPCheckLoggedIn : NativeActivity
    {
        public SAPCheckLoggedIn()
        {
            DisplayName = "SAP Check Logged In";
        }

        [Category("Input")]
        [DisplayName("Session id")]
        [Description("Empty = the session of the enclosing SAP Logon / Use Application, else any logged-in session.")]
        public InArgument<string> SessionId { get; set; }

        [Category("Input")]
        [Description("Optional: only count it as logged in when this user is logged in.")]
        public InArgument<string> User { get; set; }

        [Category("Output")]
        [DisplayName("Logged in")]
        public OutArgument<bool> LoggedIn { get; set; }

        [Category("Output")]
        [DisplayName("Logged-in user")]
        public OutArgument<string> LoggedInUser { get; set; }

        [Category("Output")]
        [DisplayName("Logged-in client")]
        public OutArgument<string> LoggedInClient { get; set; }

        [Category("Output")]
        [DisplayName("Found session id")]
        [Description("Id of the logged-in session, for SAP Call Transaction's Session id.")]
        public OutArgument<string> FoundSessionId { get; set; }

        protected override void Execute(NativeActivityContext context)
        {
            bool loggedIn = false; string user = "", client = "", id = "";
            var wantedUser = ((User == null ? null : User.Get(context)) ?? "").Trim();
            var sessionId = SessionId == null ? null : SessionId.Get(context);
            try
            {
                dynamic engine = SapGui.TryGetEngine();
                if (engine != null)
                {
                    var candidates = new System.Collections.Generic.List<object>();
                    var scope = UIKitAppScope.From(context);
                    if (!string.IsNullOrWhiteSpace(sessionId) || (scope != null && (!string.IsNullOrWhiteSpace(scope.SapSessionId) || scope.Hwnd != 0)))
                    {
                        try { candidates.Add(SapGui.SessionFor(engine, sessionId, scope)); } catch (Exception) { }
                    }
                    else
                    {
                        int connections = SapGui.Count(engine.Connections);
                        for (int c = 0; c < connections; c++)
                        {
                            dynamic conn = engine.Connections.ElementAt(c);
                            int sessions = SapGui.Count(conn.Children);
                            for (int s = 0; s < sessions; s++) candidates.Add(conn.Children.ElementAt(s));
                        }
                    }
                    foreach (dynamic session in candidates)
                    {
                        if (!SapGui.IsLoggedIn(session)) continue;
                        var u = SapGui.User(session);
                        if (wantedUser.Length > 0 && !string.Equals(wantedUser, u, StringComparison.OrdinalIgnoreCase)) continue;
                        loggedIn = true; user = u; client = SapGui.Client(session);
                        try { id = (string)session.Id; } catch (Exception) { }
                        break;
                    }
                }
            }
            catch (Exception ex)
            {
                Log.Warning("SAP Check Logged In: " + ex.Message);
            }
            if (LoggedIn != null) LoggedIn.Set(context, loggedIn);
            if (LoggedInUser != null) LoggedInUser.Set(context, user);
            if (LoggedInClient != null) LoggedInClient.Set(context, client);
            if (FoundSessionId != null) FoundSessionId.Set(context, id);
            Log.Information("SAP Check Logged In: " + (loggedIn ? "yes, " + user + " client " + client + " " + id : "no"));
        }
    }

    /// <summary>Like UiPath's Call Transaction: starts a transaction code in a session (like typing /n + code).</summary>
    [DisplayName("SAP Call Transaction")]
    [Description("Starts a transaction, e.g. \"VA01\", ending the current one first (like /nVA01).")]
    [Designer(typeof(Designers.SapCallTransactionDesigner), typeof(System.ComponentModel.Design.IDesigner))]
    public class SAPCallTransaction : NativeActivity
    {
        public SAPCallTransaction()
        {
            DisplayName = "SAP Call Transaction";
            Timeout = new InArgument<TimeSpan>(TimeSpan.FromSeconds(60));
        }

        [RequiredArgument]
        [Category("Input")]
        [DisplayName("Transaction")]
        [Description("Transaction code, e.g. \"VA01\" or \"MM03\".")]
        public InArgument<string> TransactionCode { get; set; }

        [Category("Input")]
        [DisplayName("Session id")]
        [Description("Empty = the session of the enclosing SAP Logon / Use Application, else the active SAP session.")]
        public InArgument<string> SessionId { get; set; }

        [Category("Common")]
        public InArgument<TimeSpan> Timeout { get; set; }

        protected override void Execute(NativeActivityContext context)
        {
            var code = (TransactionCode.Get(context) ?? "").Trim();
            if (code.StartsWith("/n", StringComparison.OrdinalIgnoreCase)) code = code.Substring(2);
            if (code.Length == 0) throw new ArgumentException("SAP Call Transaction: Transaction is empty");
            var timeout = Timeout == null ? TimeSpan.FromSeconds(60) : Timeout.Get(context);
            dynamic engine = SapGui.GetEngine(TimeSpan.FromSeconds(5));
            dynamic session = SapGui.SessionFor(engine, SessionId == null ? null : SessionId.Get(context), UIKitAppScope.From(context));
            if (SapGui.Program(session) == "SAPMSYST")
                throw new InvalidOperationException("SAP Call Transaction: session is still on the login screen. Use SAP Login first.");
            SapGui.Focus(session);
            session.StartTransaction(code);
            SapGui.WaitWhileBusy(session, timeout);
            SapGui.ThrowOnError(session, "SAP Call Transaction " + code);
            var now = SapGui.Transaction(session);
            if (!string.Equals(now, code, StringComparison.OrdinalIgnoreCase))
                Log.Warning("SAP Call Transaction: asked for " + code + ", SAP shows " + now);
            else
                Log.Information("SAP Call Transaction: " + code);
        }
    }
}
