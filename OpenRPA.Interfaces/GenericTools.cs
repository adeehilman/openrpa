using OpenRPA.Input;
using System;
using System.Activities.Hosting;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading.Tasks;

namespace OpenRPA.Interfaces
{
    public class GenericTools
    {
        public static void Minimize()
        {
            try
            {
                Minimize(MainWindow);
            }
            catch (Exception ex)
            {
                Log.Error(ex.ToString());
            }
        }
        public static void Minimize(System.Windows.Window window)
        {
            if (window == null) return;
            RunUI(() =>
            {
                try
                {
                    if (window.WindowState != System.Windows.WindowState.Minimized)
                    {
                        NativeMethods.ShowWindow(new System.Windows.Interop.WindowInteropHelper(window).Handle, NativeMethods.SW_MINIMIZE);

                    }
                }
                catch (Exception ex)
                {
                    Log.Error(ex.ToString());
                }
            }, 1000);
        }
        public static void Minimize(IntPtr hWnd)
        {
            try
            {
                NativeMethods.ShowWindow(hWnd, NativeMethods.SW_MINIMIZE);
            }
            catch (Exception ex)
            {
                Log.Error(ex.ToString());
            }
        }
        public static void Maximized(IntPtr hWnd)
        {
            try
            {
                NativeMethods.ShowWindow(hWnd, NativeMethods.SW_MAXIMIZE);
            }
            catch (Exception ex)
            {
                Log.Error(ex.ToString());
            }
        }
        public static void Restore()
        {
            if (MainWindow == null) return;
            Restore(MainWindow);
        }
        /// <summary>
        /// Makes the window visible. When it was hidden (e.g. minimized to the tray) or minimized,
        /// it is also shown in the taskbar, restored to its last size, moved back onto a screen
        /// if needed, and brought to the front.
        /// </summary>
        public static void Restore(System.Windows.Window window)
        {
            if (window == null) return;
            RunUI(() =>
            {
                try
                {
                    // Read the state before changing it: the old code set Visibility first and
                    // then tested it, so a hidden window was never brought back to the front.
                    bool wasHidden = !window.IsVisible || window.Visibility != System.Windows.Visibility.Visible;
                    bool wasMinimized = window.WindowState == System.Windows.WindowState.Minimized;
                    window.Visibility = System.Windows.Visibility.Visible;
                    if (!wasHidden && !wasMinimized) return;
                    window.Show();
                    window.ShowInTaskbar = true;
                    IntPtr hWnd = new System.Windows.Interop.WindowInteropHelper(window).Handle;
                    if (window.WindowState == System.Windows.WindowState.Minimized)
                    {
                        // SW_RESTORE returns to the size before minimizing (maximized stays maximized).
                        if (hWnd != IntPtr.Zero) NativeMethods.ShowWindow(hWnd, NativeMethods.SW_RESTORE);
                        else window.WindowState = System.Windows.WindowState.Normal;
                    }
                    EnsureOnScreen(window);
                    if (hWnd != IntPtr.Zero) NativeMethods.SetForegroundWindow(hWnd);
                    window.Activate();
                    // Windows may refuse to bring a window of a background app to the front; a
                    // short Topmost toggle makes it come up above the other windows.
                    window.Topmost = true;
                    window.Topmost = false;
                    window.Focus();
                }
                catch (Exception ex)
                {
                    Log.Error(ex.ToString());
                }
            }, 1000);
        }
        /// <summary>Moves a normal (not maximized) window back to the primary screen when it is off all screens.</summary>
        public static void EnsureOnScreen(System.Windows.Window window)
        {
            if (window == null || window.WindowState != System.Windows.WindowState.Normal) return;
            if (double.IsNaN(window.Left) || double.IsNaN(window.Top)) return;
            var left = System.Windows.SystemParameters.VirtualScreenLeft;
            var top = System.Windows.SystemParameters.VirtualScreenTop;
            var right = left + System.Windows.SystemParameters.VirtualScreenWidth;
            var bottom = top + System.Windows.SystemParameters.VirtualScreenHeight;
            // The title bar must be reachable: at least 100 pixels of it on the screens, horizontally and vertically.
            var width = window.ActualWidth > 0 ? window.ActualWidth : window.Width;
            bool visible = window.Left + 100 < right && window.Left + width - 100 > left
                && window.Top >= top - 20 && window.Top + 30 < bottom;
            if (visible) return;
            var area = System.Windows.SystemParameters.WorkArea;
            window.Width = Math.Min(window.Width, area.Width);
            window.Height = Math.Min(window.Height, area.Height);
            window.Left = area.Left + (area.Width - window.Width) / 2;
            window.Top = area.Top + (area.Height - window.Height) / 2;
        }
        public static void Restore(IntPtr hWnd)
        {
            try
            {
                NativeMethods.ShowWindow(hWnd, NativeMethods.SW_RESTORE);
                NativeMethods.SetForegroundWindow(hWnd);

            }
            catch (Exception ex)
            {
                Log.Error(ex.ToString());
            }
        }
        /// <summary>
        /// Handle of the current main window. Not cached: in agent mode the main window is
        /// replaced by the AgentWindow after startup, and a cached handle pointed at the old one.
        /// </summary>
        public static IntPtr Handle
        {
            get
            {
                if (MainWindow == null) return IntPtr.Zero;
                return new System.Windows.Interop.WindowInteropHelper(MainWindow).Handle;
            }
        }
        public static System.Windows.Window MainWindow { get; set; }
        public static IDesigner Designer { get => ((IMainWindow)MainWindow).Designer; }
        public static async Task RunUIAsync(Func<Task> action)
        {
            await RunUIAsync(MainWindow, action);
        }
        public static async Task RunUIAsync(System.Windows.Window window, Func<Task> action)
        {
            if (window != null)
            {
                await window.Dispatcher.Invoke(action);
            }
            else
            {
                await action();
            }
        }
        public static async Task<T> RunUIAsync<T>(Func<Task<T>> action)
        {
            return await RunUIAsync(MainWindow, action);
        }
        public static async Task<T> RunUIAsync<T>(System.Windows.Window window, Func<Task<T>> action)
        {
            if (window != null)
            {
                return await window.Dispatcher.Invoke(action);
            }
            else
            {
                return await action();
            }
        }
        private static readonly object statelock = new object();
        public static void RunUI(Action action, int timeout_ms = 10000)
        {
            if (System.Windows.Application.Current == null || System.Windows.Application.Current.Dispatcher.CheckAccess())
            {
                action();
            } else
            {
                try
                {
                    if (System.Threading.Monitor.TryEnter(statelock, timeout_ms))
                    {
                        try
                        {
                            if (AutomationHelper.syncContext == null)
                            {
                                AutomationHelper.syncContext = System.Threading.SynchronizationContext.Current;
                            }
                            AutomationHelper.syncContext.Send(o =>
                            {
                                try
                                {
                                    action();
                                }
                                catch (Exception ex)
                                {
                                    Log.Error(ex.ToString());
                                }
                            }, null);

                        }
                        finally
                        {
                            System.Threading.Monitor.Exit(statelock);
                        }
                    }
                    else { 
                        // throw new LockNotReceivedException("Failed returning list of workflow instances"); 
                        Log.Error("Failed getting exclusive UIThread lock");
                    }
                }
                catch (Exception ex)
                {
                    Log.Error(ex.ToString());
                }
            }
        }
        private delegate void SafeCallDelegate();
        public static void RunUI(System.Windows.Forms.Form window, Action action)
        {
            try
            {
                if (window != null)
                {
                    var d = new SafeCallDelegate(action);
                    window.Invoke(d);
                }
                else
                {
                    action();
                }
            }
            catch (Exception ex)
            {
                Log.Error(ex.ToString());
            }
        }
        public static string ToShortString() => ToShortString(Guid.NewGuid());
        public static string ToShortString(Guid guid)
        {
            var base64Guid = Convert.ToBase64String(guid.ToByteArray());
            // Replace URL unfriendly characters with better ones
            base64Guid = base64Guid.Replace('+', '-').Replace('/', '_');
            // Remove the trailing ==
            return base64Guid.Substring(0, base64Guid.Length - 2);
        }
        public static Guid FromShortString(string str)
        {
            str = str.Replace('_', '/').Replace('-', '+');
            var byteArray = Convert.FromBase64String(str + "==");
            return new Guid(byteArray);
        }
        public static string YoutubeLikeId()
        {
            System.Threading.Thread.Sleep(1);//make everything unique while looping
            long ticks = (long)(DateTime.UtcNow.Subtract(new DateTime(1970, 1, 1, 0, 0, 0, 0))).TotalMilliseconds;//EPOCH
            char[] baseChars = new char[] { '0','1','2','3','4','5','6','7','8','9',
            'A','B','C','D','E','F','G','H','I','J','K','L','M','N','O','P','Q','R','S','T','U','V','W','X','Y','Z',
            'a','b','c','d','e','f','g','h','i','j','k','l','m','n','o','p','q','r','s','t','u','v','w','x'};
            int i = 32;
            char[] buffer = new char[i];
            int targetBase = baseChars.Length;
            do
            {
                buffer[--i] = baseChars[ticks % targetBase];
                ticks /= targetBase;
            }
            while (ticks > 0);
            char[] result = new char[32 - i];
            Array.Copy(buffer, i, result, 0, 32 - i);
            return new string(result);
        }
        public static void ActivateWindow(System.Windows.Window window)
        {
            var hwnd = new System.Windows.Interop.WindowInteropHelper(window).EnsureHandle();

            var threadId1 = GetWindowThreadProcessId(GetForegroundWindow(), IntPtr.Zero);
            var threadId2 = GetWindowThreadProcessId(hwnd, IntPtr.Zero);

            if (threadId1 != threadId2)
            {
                AttachThreadInput(threadId1, threadId2, true);
                SetForegroundWindow(hwnd);
                AttachThreadInput(threadId1, threadId2, false);
            }
            else
                SetForegroundWindow(hwnd);
        }

        [DllImport("user32.dll", SetLastError = true)]
        public static extern IntPtr SetForegroundWindow(IntPtr hWnd);

        [DllImport("user32.dll")]
        public static extern uint GetWindowThreadProcessId(IntPtr hWnd, IntPtr ProcessId);

        [DllImport("user32.dll")]
        public static extern bool AttachThreadInput(uint idAttach, uint idAttachTo, bool fAttach);
        [DllImport("user32.dll")]
        public static extern IntPtr GetForegroundWindow();
        [DllImport("USER32.DLL")]
        public static extern int GetWindowTextLength(IntPtr hWnd);
        [DllImport("USER32.DLL")]
        public static extern int GetWindowText(IntPtr hWnd, StringBuilder lpString, int nMaxCount);
        public static void OpenUrl(string url)
        {
            try
            {
                System.Diagnostics.Process.Start(url);
            }
            catch
            {
                url = url.Replace("&", "^&");
                System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(url) { UseShellExecute = true });
                // hack because of this: https://github.com/dotnet/corefx/issues/10361
                //if (RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
                //{
                //    url = url.Replace("&", "^&");
                //    Process.Start(new System.Diagnostics.ProcessStartInfo(url) { UseShellExecute = true });
                //}
                //else if (RuntimeInformation.IsOSPlatform(OSPlatform.Linux))
                //{
                //    System.Diagnostics.Process.Start("xdg-open", url);
                //}
                //else if (RuntimeInformation.IsOSPlatform(OSPlatform.OSX))
                //{
                //    System.Diagnostics.Process.Start("open", url);
                //}
                //else
                //{
                //    throw;
                //}
            }
        }

    }
}
