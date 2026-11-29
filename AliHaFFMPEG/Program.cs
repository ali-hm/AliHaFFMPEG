using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using AliHaFFMPEG.Core;

namespace AliHaFFMPEG
{
    static class Program
    {
        private static bool _handlingFatal;

        [STAThread]
        static void Main(string[] args)
        {
            if (ExplorerCommandServer.HasEmbeddingArgument(args))
            {
                RunExplorerComHost();
                return;
            }

            var startupPaths = SingleInstanceChannel.SanitizeLaunchPaths(args);
            var dataDir = MainForm.PresetsDir;
            var mutexName = SingleInstanceChannel.GetMutexName(dataDir);
            var pipeName = SingleInstanceChannel.GetPipeName(dataDir);

            using var instanceMutex = new Mutex(initiallyOwned: true, mutexName, out var ownsMutex);
            try
            {
                if (!ownsMutex)
                {
                    var deadline = Environment.TickCount64 + 5000;
                    while (Environment.TickCount64 < deadline)
                    {
                        if (SingleInstanceChannel.TryForwardPathsOnce(pipeName, startupPaths, connectTimeoutMs: 150))
                        {
                            return;
                        }

                        try
                        {
                            if (instanceMutex.WaitOne(25))
                            {
                                ownsMutex = true;
                                break;
                            }
                        }
                        catch (AbandonedMutexException)
                        {
                            ownsMutex = true;
                            break;
                        }
                    }

                    if (!ownsMutex)
                    {
                        return;
                    }
                }

                Application.SetHighDpiMode(HighDpiMode.SystemAware);
                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
                Application.ThreadException += (_, e) => ReportUnhandledException(e.Exception, fatal: false);
                AppDomain.CurrentDomain.UnhandledException += (_, e) =>
                    ReportUnhandledException(e.ExceptionObject as Exception, fatal: e.IsTerminating);
                TaskScheduler.UnobservedTaskException += (_, e) => e.SetObserved();
                Application.SetColorMode(SystemInformation.HighContrast ? SystemColorMode.Classic : SystemColorMode.Dark);

                var mainForm = new MainForm(startupPaths);
                using var ipcCts = new CancellationTokenSource();
                using var ipcServer = SingleInstanceChannel.StartServer(
                    pipeName,
                    paths => mainForm.EnqueueExternalPaths(paths, bringToFront: true),
                    ipcCts.Token);
                mainForm.FormClosing += (_, formClosingArgs) =>
                {
                    if (!formClosingArgs.Cancel)
                    {
                        try { ipcCts.Cancel(); } catch { }
                    }
                };

                Application.Run(mainForm);
                ipcCts.Cancel();
            }
            finally
            {
                if (ownsMutex)
                {
                    try { instanceMutex.ReleaseMutex(); } catch { }
                }
            }
        }

        private static void RunExplorerComHost()
        {
            var exePath = ExplorerContextMenu.ResolveExecutablePath();
            var pipeName = SingleInstanceChannel.GetPipeName(MainForm.PresetsDir);
            ExplorerCommandServer.Run(exePath, paths => DispatchFromComInvoke(exePath, pipeName, paths));
        }

        private static void DispatchFromComInvoke(
            string exePath,
            string pipeName,
            IReadOnlyList<string> paths)
        {
            if (SingleInstanceChannel.TryForwardPathsOnce(pipeName, paths, connectTimeoutMs: 250))
            {
                return;
            }

            var workingDir = Path.GetDirectoryName(exePath) ?? Environment.CurrentDirectory;
            // Launch MainForm through explorer.exe so the UI stays unpackaged (no %APPDATA% VFS or uninstall termination).
            if (!TryLaunchViaExplorerShell(exePath, workingDir))
            {
                var psi = new ProcessStartInfo(exePath)
                {
                    UseShellExecute = false,
                    WorkingDirectory = workingDir
                };
                Process.Start(psi);
            }

            SingleInstanceChannel.TryForwardPaths(pipeName, paths, timeoutMs: 10000);
        }

        private static bool TryLaunchViaExplorerShell(string exePath, string workingDir)
        {
            object shellWindowsObj = null;
            object desktopWinObj = null;
            object shellBrowserObj = null;
            object shellViewObj = null;
            object folderViewObj = null;
            object shellAppObj = null;
            try
            {
                var shellWindowsType = Type.GetTypeFromCLSID(new Guid("9BA05972-F6A8-11CF-A442-00A0C90A8F39"));
                if (shellWindowsType == null)
                {
                    return false;
                }

                shellWindowsObj = Activator.CreateInstance(shellWindowsType);
                if (shellWindowsObj == null)
                {
                    return false;
                }

                dynamic shellWindows = shellWindowsObj;
                object empty = Type.Missing;
                object loc = 0;
                int hwnd;
                desktopWinObj = shellWindows.FindWindowSW(ref loc, ref empty, 8 /* SWC_DESKTOP */, out hwnd, 1 /* SWFO_NEEDDISPATCH */);
                if (desktopWinObj == null)
                {
                    return false;
                }

                var sp = (IShellServiceProvider)desktopWinObj;
                var sidTopLevelBrowser = new Guid("000214E2-0000-0000-C000-000000000046");
                var iidShellBrowser = typeof(IShellBrowser).GUID;
                sp.QueryService(ref sidTopLevelBrowser, ref iidShellBrowser, out shellBrowserObj);
                if (shellBrowserObj == null)
                {
                    return false;
                }

                var shellBrowser = (IShellBrowser)shellBrowserObj;
                shellBrowser.QueryActiveShellView(out shellViewObj);
                if (shellViewObj == null)
                {
                    return false;
                }

                var shellView = (IShellView)shellViewObj;
                var iidDispatch = new Guid("00020400-0000-0000-C000-000000000046");
                shellView.GetItemObject(0 /* SVGIO_BACKGROUND */, ref iidDispatch, out folderViewObj);
                if (folderViewObj == null)
                {
                    return false;
                }

                dynamic folderView = folderViewObj;
                shellAppObj = folderView.Application;
                if (shellAppObj == null)
                {
                    return false;
                }

                dynamic shellApp = shellAppObj;
                shellApp.ShellExecute(exePath, string.Empty, workingDir ?? string.Empty, "open", 1);
                return true;
            }
            catch
            {
                return false;
            }
            finally
            {
                ReleaseComQuietly(shellAppObj);
                ReleaseComQuietly(folderViewObj);
                ReleaseComQuietly(shellViewObj);
                ReleaseComQuietly(shellBrowserObj);
                ReleaseComQuietly(desktopWinObj);
                ReleaseComQuietly(shellWindowsObj);
            }
        }

        private static void ReleaseComQuietly(object comObj)
        {
            if (comObj != null && Marshal.IsComObject(comObj))
            {
                try { Marshal.ReleaseComObject(comObj); } catch { }
            }
        }

        [ComImport]
        [Guid("6D5140C1-7436-11CE-8034-00AA006009FA")]
        [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IShellServiceProvider
        {
            void QueryService(ref Guid guidService, ref Guid riid, [MarshalAs(UnmanagedType.IUnknown)] out object ppvObject);
        }

        [ComImport]
        [Guid("000214E2-0000-0000-C000-000000000046")]
        [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IShellBrowser
        {
            void GetWindow(out IntPtr phwnd);
            void ContextSensitiveHelp([MarshalAs(UnmanagedType.Bool)] bool fEnterMode);
            void InsertMenusSB(IntPtr hmenuShared, IntPtr lpMenuWidths);
            void SetMenuSB(IntPtr hmenuShared, IntPtr holemenuRes, IntPtr hwndActiveObject);
            void RemoveMenusSB(IntPtr hmenuShared);
            void SetStatusTextSB([MarshalAs(UnmanagedType.LPWStr)] string pszStatusText);
            void EnableModelessSB([MarshalAs(UnmanagedType.Bool)] bool fEnable);
            void TranslateAcceleratorSB(IntPtr pmsg, ushort wID);
            void BrowseObject(IntPtr pidl, uint wFlags);
            void GetViewStateStream(uint grfMode, out IntPtr ppStrm);
            void GetControlWindow(uint id, out IntPtr lphwnd);
            void SendControlMsg(uint id, uint uMsg, IntPtr wParam, IntPtr lParam, out IntPtr pret);
            void QueryActiveShellView([MarshalAs(UnmanagedType.IUnknown)] out object ppshv);
        }

        [ComImport]
        [Guid("000214E3-0000-0000-C000-000000000046")]
        [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IShellView
        {
            void GetWindow(out IntPtr phwnd);
            void ContextSensitiveHelp([MarshalAs(UnmanagedType.Bool)] bool fEnterMode);
            void TranslateAccelerator(IntPtr pmsg);
            void EnableModeless([MarshalAs(UnmanagedType.Bool)] bool fEnable);
            void UIActivate(uint uState);
            void Refresh();
            void CreateViewWindow(IntPtr psvPrevious, IntPtr pfs, IntPtr psb, IntPtr prcView, out IntPtr phWnd);
            void DestroyViewWindow();
            void GetCurrentInfo(IntPtr pfs);
            void AddPropertySheetPages(uint dwReserved, IntPtr pfn, IntPtr lparam);
            void SaveViewState();
            void SelectItem(IntPtr pidlItem, uint uFlags);
            void GetItemObject(uint uItem, ref Guid riid, [MarshalAs(UnmanagedType.IUnknown)] out object ppv);
        }

        private static void ReportUnhandledException(Exception ex, bool fatal)
        {
            if (ex == null || _handlingFatal)
            {
                return;
            }
            _handlingFatal = true;
            try
            {
                var prefix = fatal ? "A fatal error occurred:\n\n" : "An unexpected error occurred:\n\n";
                MessageBox.Show(prefix + ex.Message, "AliHa FFMPEG",
                    MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
            catch
            {
            }
            finally
            {
                _handlingFatal = false;
            }
        }
    }
}