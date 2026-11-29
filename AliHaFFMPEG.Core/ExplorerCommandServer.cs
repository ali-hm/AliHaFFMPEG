using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.Marshalling;
using System.Runtime.Versioning;
using System.Threading;

namespace AliHaFFMPEG.Core
{
    public sealed class ExplorerSelectionEvaluation
    {
        public IReadOnlyList<string> SanitizedPaths { get; init; } = Array.Empty<string>();
        public bool IsVisible { get; init; }
    }

    public static class ExplorerSelectionEvaluator
    {
        public static ExplorerSelectionEvaluation Evaluate(
            IEnumerable<string> rawPaths,
            Func<string, bool> directoryExists = null)
        {
            var sanitized = SingleInstanceChannel.SanitizeLaunchPaths(rawPaths);
            if (sanitized.Count == 0)
            {
                return new ExplorerSelectionEvaluation
                {
                    SanitizedPaths = sanitized,
                    IsVisible = false
                };
            }

            var checkDir = directoryExists ?? Directory.Exists;
            var anySupported = false;
            for (var i = 0; i < sanitized.Count; i++)
            {
                var path = sanitized[i];
                if (ContainerCatalog.IsInputMediaFile(path) || checkDir(path))
                {
                    anySupported = true;
                    break;
                }
            }

            return new ExplorerSelectionEvaluation
            {
                SanitizedPaths = sanitized,
                IsVisible = anySupported
            };
        }
    }

    /// <summary>
    /// Out-of-proc COM ExeServer hosting IExplorerCommand for Windows 11 File Explorer.
    /// </summary>
    [SupportedOSPlatform("windows")]
    public static partial class ExplorerCommandServer
    {
        private const int S_OK = 0;
        private const int S_FALSE = 1;
        private const int E_FAIL = unchecked((int)0x80004005);
        private const int E_NOTIMPL = unchecked((int)0x80004001);
        private const int E_NOINTERFACE = unchecked((int)0x80004002);
        private const int E_POINTER = unchecked((int)0x80004003);
        private const int CLASS_E_NOAGGREGATION = unchecked((int)0x80040110);
        private const uint COINIT_APARTMENTTHREADED = 0x2;
        private const uint CLSCTX_LOCAL_SERVER = 0x4;
        private const uint REGCLS_MULTIPLEUSE = 0x1;
        private const uint ECS_ENABLED = 0;
        private const uint ECS_HIDDEN = 2;
        private const uint ECF_DEFAULT = 0;
        private const uint SIGDN_FILESYSPATH = 0x80058000;
        private const uint QS_ALLINPUT = 0x04FF;
        private const uint MWMO_INPUTAVAILABLE = 0x0004;
        private const uint PM_REMOVE = 0x0001;
        private const uint WAIT_OBJECT_0 = 0;
        private const uint WM_QUIT = 0x0012;

        public static bool HasEmbeddingArgument(string[] args)
        {
            if (args == null)
            {
                return false;
            }

            for (var i = 0; i < args.Length; i++)
            {
                var arg = (args[i] ?? string.Empty).Trim();
                if (string.Equals(arg, "-Embedding", StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(arg, "/Embedding", StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }
            }
            return false;
        }

        public static int Run(
            string executablePath,
            Action<IReadOnlyList<string>> onInvokePaths,
            int idleTimeoutMs = 15000)
        {
            if (!OperatingSystem.IsWindows())
            {
                return 1;
            }

            ArgumentNullException.ThrowIfNull(onInvokePaths);
            var resolvedExe = ExplorerContextMenu.ResolveExecutablePath(executablePath);
            var installDir = Path.GetDirectoryName(resolvedExe);
            var idleWindowMs = Math.Max(1000, idleTimeoutMs);

            var initHr = CoInitializeEx(IntPtr.Zero, COINIT_APARTMENTTHREADED);
            var initializedCom = initHr == S_OK || initHr == S_FALSE;

            var state = new ServerLifetimeState();
            var wrappers = new StrategyBasedComWrappers();
            var factory = new ExplorerCommandClassFactory(resolvedExe, onInvokePaths, wrappers, state);

            uint cookie = 0;
            EventWaitHandle shutdownEvent = null;
            try
            {
                shutdownEvent = new EventWaitHandle(
                    initialState: false,
                    EventResetMode.ManualReset,
                    SparsePackageManager.GetComShutdownEventName(installDir));

                var factoryPtr = wrappers.GetOrCreateComInterfaceForObject(factory, CreateComInterfaceFlags.None);
                try
                {
                    var clsid = SparsePackageManager.CommandClsid;
                    var regHr = CoRegisterClassObject(ref clsid, factoryPtr, CLSCTX_LOCAL_SERVER, REGCLS_MULTIPLEUSE, out cookie);
                    if (regHr < 0)
                    {
                        return regHr;
                    }
                }
                finally
                {
                    Marshal.Release(factoryPtr);
                }

                var waitHandles = new[] { shutdownEvent.SafeWaitHandle.DangerousGetHandle() };
                var quit = false;
                while (!quit)
                {
                    while (PeekMessageW(out var msg, IntPtr.Zero, 0, 0, PM_REMOVE))
                    {
                        if (msg.message == WM_QUIT)
                        {
                            quit = true;
                            break;
                        }
                        TranslateMessage(ref msg);
                        DispatchMessageW(ref msg);
                    }

                    if (quit)
                    {
                        break;
                    }

                    if (state.ShouldExit(idleWindowMs))
                    {
                        break;
                    }

                    var waitResult = MsgWaitForMultipleObjectsEx(1, waitHandles, 1000, QS_ALLINPUT, MWMO_INPUTAVAILABLE);
                    if (waitResult == WAIT_OBJECT_0)
                    {
                        break;
                    }
                }

                GC.KeepAlive(factory);
                return 0;
            }
            finally
            {
                if (cookie != 0)
                {
                    try
                    {
                        var revokeHr = CoRevokeClassObject(cookie);
                        if (revokeHr < 0)
                        {
                            System.Diagnostics.Trace.WriteLine($"CoRevokeClassObject failed: 0x{revokeHr:X8}");
                        }
                    }
                    catch
                    {
                    }
                }
                shutdownEvent?.Dispose();
                if (initializedCom)
                {
                    try { CoUninitialize(); } catch { }
                }
            }
        }

        internal sealed class ServerLifetimeState
        {
            private long _lastActivityTick = Environment.TickCount64;
            private int _activeCalls;
            private int _serverLocks;

            public void Touch()
                => Interlocked.Exchange(ref _lastActivityTick, Environment.TickCount64);

            public void BeginCall()
            {
                Interlocked.Increment(ref _activeCalls);
                Touch();
            }

            public void EndCall()
            {
                Touch();
                Interlocked.Decrement(ref _activeCalls);
            }

            public void AdjustLock(bool lockServer)
            {
                Touch();
                if (lockServer)
                {
                    Interlocked.Increment(ref _serverLocks);
                }
                else
                {
                    Interlocked.Decrement(ref _serverLocks);
                }
            }

            public bool ShouldExit(int idleTimeoutMs)
            {
                if (Volatile.Read(ref _activeCalls) > 0 || Volatile.Read(ref _serverLocks) > 0)
                {
                    return false;
                }
                var elapsed = Environment.TickCount64 - Volatile.Read(ref _lastActivityTick);
                return elapsed >= idleTimeoutMs;
            }
        }

        [GeneratedComInterface]
        [Guid("00000001-0000-0000-C000-000000000046")]
        internal partial interface IClassFactory
        {
            [PreserveSig]
            int CreateInstance(IntPtr pUnkOuter, in Guid riid, out IntPtr ppvObject);

            [PreserveSig]
            int LockServer([MarshalAs(UnmanagedType.Bool)] bool fLock);
        }

        [GeneratedComInterface]
        [Guid("43826d1e-e718-42ee-bc55-a1e261c37bfe")]
        internal partial interface IShellItem
        {
            [PreserveSig]
            int BindToHandler(IntPtr pbc, in Guid bhid, in Guid riid, out IntPtr ppv);

            [PreserveSig]
            int GetParent(out IntPtr ppsi);

            [PreserveSig]
            int GetDisplayName(uint sigdnName, out IntPtr ppszName);

            [PreserveSig]
            int GetAttributes(uint sfgaoMask, out uint psfgaoAttribs);

            [PreserveSig]
            int Compare(IntPtr psi, uint hint, out int piOrder);
        }

        [GeneratedComInterface]
        [Guid("b63ea76d-1f85-456f-a19c-48159efa858b")]
        internal partial interface IShellItemArray
        {
            [PreserveSig]
            int BindToHandler(IntPtr pbc, in Guid bhid, in Guid riid, out IntPtr ppvOut);

            [PreserveSig]
            int GetPropertyStore(int flags, in Guid riid, out IntPtr ppv);

            [PreserveSig]
            int GetPropertyDescriptionList(IntPtr keyType, in Guid riid, out IntPtr ppv);

            [PreserveSig]
            int GetAttributes(int attribFlags, uint sfgaoMask, out uint psfgaoAttribs);

            [PreserveSig]
            int GetCount(out uint pdwNumItems);

            [PreserveSig]
            int GetItemAt(uint dwIndex, [MarshalAs(UnmanagedType.Interface)] out IShellItem ppsi);

            [PreserveSig]
            int EnumItems(out IntPtr ppenumShellItems);
        }

        [GeneratedComInterface]
        [Guid("a08ce4d0-fa25-44ab-b57c-c7b1c323e0b9")]
        internal partial interface IExplorerCommand
        {
            [PreserveSig]
            int GetTitle([MarshalAs(UnmanagedType.Interface)] IShellItemArray psiItemArray, out IntPtr ppszName);

            [PreserveSig]
            int GetIcon([MarshalAs(UnmanagedType.Interface)] IShellItemArray psiItemArray, out IntPtr ppszIcon);

            [PreserveSig]
            int GetToolTip([MarshalAs(UnmanagedType.Interface)] IShellItemArray psiItemArray, out IntPtr ppszInfotip);

            [PreserveSig]
            int GetCanonicalName(out Guid pguidCommandName);

            [PreserveSig]
            int GetState([MarshalAs(UnmanagedType.Interface)] IShellItemArray psiItemArray, [MarshalAs(UnmanagedType.Bool)] bool fOkToBeSlow, out uint pCmdState);

            [PreserveSig]
            int Invoke([MarshalAs(UnmanagedType.Interface)] IShellItemArray psiItemArray, IntPtr pbc);

            [PreserveSig]
            int GetFlags(out uint pFlags);

            [PreserveSig]
            int EnumSubCommands(out IntPtr ppEnum);
        }

        [GeneratedComClass]
        internal sealed partial class ExplorerCommandClassFactory : IClassFactory
        {
            private static readonly Guid IUnknownIid = new Guid("00000000-0000-0000-C000-000000000046");
            private static readonly Guid IExplorerCommandIid = new Guid("a08ce4d0-fa25-44ab-b57c-c7b1c323e0b9");

            private readonly string _exePath;
            private readonly Action<IReadOnlyList<string>> _onInvokePaths;
            private readonly StrategyBasedComWrappers _wrappers;
            private readonly ServerLifetimeState _state;

            public ExplorerCommandClassFactory(
                string exePath,
                Action<IReadOnlyList<string>> onInvokePaths,
                StrategyBasedComWrappers wrappers,
                ServerLifetimeState state)
            {
                _exePath = exePath;
                _onInvokePaths = onInvokePaths;
                _wrappers = wrappers;
                _state = state;
            }

            public int CreateInstance(IntPtr pUnkOuter, in Guid riid, out IntPtr ppvObject)
            {
                ppvObject = IntPtr.Zero;
                _state.Touch();
                if (pUnkOuter != IntPtr.Zero)
                {
                    return CLASS_E_NOAGGREGATION;
                }

                if (riid != IExplorerCommandIid && riid != IUnknownIid)
                {
                    return E_NOINTERFACE;
                }

                var cmd = new AliHaExplorerCommand(_exePath, _onInvokePaths, _state);
                var unkPtr = _wrappers.GetOrCreateComInterfaceForObject(cmd, CreateComInterfaceFlags.None);
                if (riid == IUnknownIid)
                {
                    ppvObject = unkPtr;
                    return S_OK;
                }

                var iidCopy = riid;
                var qiHr = Marshal.QueryInterface(unkPtr, in iidCopy, out ppvObject);
                Marshal.Release(unkPtr);
                return qiHr;
            }

            public int LockServer(bool fLock)
            {
                _state.AdjustLock(fLock);
                return S_OK;
            }
        }

        [GeneratedComClass]
        internal sealed partial class AliHaExplorerCommand : IExplorerCommand
        {
            private readonly string _exePath;
            private readonly Action<IReadOnlyList<string>> _onInvokePaths;
            private readonly ServerLifetimeState _state;

            public AliHaExplorerCommand(
                string exePath,
                Action<IReadOnlyList<string>> onInvokePaths,
                ServerLifetimeState state)
            {
                _exePath = exePath;
                _onInvokePaths = onInvokePaths;
                _state = state;
            }

            public int GetTitle(IShellItemArray psiItemArray, out IntPtr ppszName)
            {
                _state.Touch();
                ppszName = Marshal.StringToCoTaskMemUni(ExplorerContextMenu.MenuLabel);
                return ppszName != IntPtr.Zero ? S_OK : E_POINTER;
            }

            public int GetIcon(IShellItemArray psiItemArray, out IntPtr ppszIcon)
            {
                _state.Touch();
                ppszIcon = Marshal.StringToCoTaskMemUni(ExplorerContextMenu.BuildIconValue(_exePath));
                return ppszIcon != IntPtr.Zero ? S_OK : E_POINTER;
            }

            public int GetToolTip(IShellItemArray psiItemArray, out IntPtr ppszInfotip)
            {
                _state.Touch();
                ppszInfotip = IntPtr.Zero;
                return E_NOTIMPL;
            }

            public int GetCanonicalName(out Guid pguidCommandName)
            {
                _state.Touch();
                pguidCommandName = SparsePackageManager.CommandClsid;
                return S_OK;
            }

            public int GetState(IShellItemArray psiItemArray, bool fOkToBeSlow, out uint pCmdState)
            {
                _state.BeginCall();
                try
                {
                    var paths = ExtractFileSystemPaths(psiItemArray);
                    var eval = ExplorerSelectionEvaluator.Evaluate(paths);
                    pCmdState = eval.IsVisible ? ECS_ENABLED : ECS_HIDDEN;
                    return S_OK;
                }
                catch
                {
                    pCmdState = ECS_HIDDEN;
                    return S_OK;
                }
                finally
                {
                    _state.EndCall();
                }
            }

            public int Invoke(IShellItemArray psiItemArray, IntPtr pbc)
            {
                _state.BeginCall();
                try
                {
                    var paths = ExtractFileSystemPaths(psiItemArray);
                    var eval = ExplorerSelectionEvaluator.Evaluate(paths);
                    if (eval.SanitizedPaths.Count > 0)
                    {
                        _onInvokePaths(eval.SanitizedPaths);
                    }
                    return S_OK;
                }
                catch
                {
                    return E_FAIL;
                }
                finally
                {
                    _state.EndCall();
                }
            }

            public int GetFlags(out uint pFlags)
            {
                _state.Touch();
                pFlags = ECF_DEFAULT;
                return S_OK;
            }

            public int EnumSubCommands(out IntPtr ppEnum)
            {
                _state.Touch();
                ppEnum = IntPtr.Zero;
                return E_NOTIMPL;
            }

            private static List<string> ExtractFileSystemPaths(IShellItemArray psiItemArray)
            {
                var paths = new List<string>();
                if (psiItemArray == null)
                {
                    return paths;
                }

                if (psiItemArray.GetCount(out var count) != S_OK || count == 0)
                {
                    return paths;
                }

                var maxItems = (uint)Math.Min(count, (uint)SingleInstanceChannel.MaxPathsPerMessage);
                for (uint i = 0; i < maxItems; i++)
                {
                    if (psiItemArray.GetItemAt(i, out var item) != S_OK || item == null)
                    {
                        continue;
                    }

                    if (item.GetDisplayName(SIGDN_FILESYSPATH, out var namePtr) == S_OK && namePtr != IntPtr.Zero)
                    {
                        try
                        {
                            var path = Marshal.PtrToStringUni(namePtr);
                            if (!string.IsNullOrWhiteSpace(path))
                            {
                                paths.Add(path);
                            }
                        }
                        finally
                        {
                            Marshal.FreeCoTaskMem(namePtr);
                        }
                    }
                }

                return paths;
            }
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct POINT
        {
            public int X;
            public int Y;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct MSG
        {
            public IntPtr hwnd;
            public uint message;
            public UIntPtr wParam;
            public IntPtr lParam;
            public uint time;
            public POINT pt;
            public uint lPrivate;
        }

        [DllImport("ole32.dll")]
        private static extern int CoInitializeEx(IntPtr pvReserved, uint dwCoInit);

        [DllImport("ole32.dll")]
        private static extern void CoUninitialize();

        [DllImport("ole32.dll")]
        private static extern int CoRegisterClassObject(
            ref Guid rclsid,
            IntPtr pUnk,
            uint dwClsContext,
            uint flags,
            out uint lpdwRegister);

        [DllImport("ole32.dll")]
        private static extern int CoRevokeClassObject(uint dwRegister);

        [DllImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool PeekMessageW(out MSG lpMsg, IntPtr hWnd, uint wMsgFilterMin, uint wMsgFilterMax, uint wRemoveMsg);

        [DllImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool TranslateMessage(ref MSG lpMsg);

        [DllImport("user32.dll")]
        private static extern IntPtr DispatchMessageW(ref MSG lpMsg);

        [DllImport("user32.dll", SetLastError = true)]
        private static extern uint MsgWaitForMultipleObjectsEx(
            uint nCount,
            [In] IntPtr[] pHandles,
            uint dwMilliseconds,
            uint dwWakeMask,
            uint dwFlags);
    }
}
