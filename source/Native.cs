using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;

namespace CodexContinueButton
{
    [StructLayout(LayoutKind.Sequential)]
    public struct RECT
    {
        public int Left;
        public int Top;
        public int Right;
        public int Bottom;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct POINT
    {
        public int X;
        public int Y;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct WINDOWPOS
    {
        public IntPtr hwnd;
        public IntPtr hwndInsertAfter;
        public int x;
        public int y;
        public int cx;
        public int cy;
        public uint flags;
    }

    public class WinInfo
    {
        public IntPtr Hwnd;
        public string Title;
        public string Proc;
        public string ProcPath;
        public string ClassName;
        public RECT Rect;
        public bool IsForeground;
        public int Width { get { return Rect.Right - Rect.Left; } }
        public int Height { get { return Rect.Bottom - Rect.Top; } }
        public int Area { get { return Width * Height; } }
    }

    internal static class Native
    {
        public const int GWL_EXSTYLE = -20;
        public const int WS_EX_TOOLWINDOW = 0x00000080;
        public const int WS_EX_APPWINDOW = 0x00040000;

        public const int SW_SHOW = 5;
        public const int SW_RESTORE = 9;

        public static readonly IntPtr HWND_BOTTOM = new IntPtr(1);
        public const uint SWP_NOSIZE = 0x0001;
        public const uint SWP_NOMOVE = 0x0002;
        public const uint SWP_NOZORDER = 0x0004;
        public const uint SWP_NOACTIVATE = 0x0010;
        public const uint SWP_FRAMECHANGED = 0x0020;

        public const uint WM_WINDOWPOSCHANGING = 0x0046;

        public delegate bool EnumWindowsProc(IntPtr hWnd, IntPtr lParam);

        [DllImport("user32.dll")]
        public static extern bool EnumWindows(EnumWindowsProc lpEnumFunc, IntPtr lParam);

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        public static extern int GetWindowText(IntPtr hWnd, StringBuilder lpString, int nMaxCount);

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        public static extern int GetWindowTextLength(IntPtr hWnd);

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        public static extern int GetClassName(IntPtr hWnd, StringBuilder lpClassName, int nMaxCount);

        [DllImport("user32.dll")]
        public static extern bool IsWindowVisible(IntPtr hWnd);

        [DllImport("user32.dll")]
        public static extern bool IsWindow(IntPtr hWnd);

        [DllImport("user32.dll")]
        public static extern bool IsIconic(IntPtr hWnd);

        [DllImport("user32.dll")]
        public static extern bool ShowWindow(IntPtr hWnd, int nCmdShow);

        [DllImport("user32.dll")]
        public static extern bool SetForegroundWindow(IntPtr hWnd);

        [DllImport("user32.dll")]
        public static extern IntPtr GetForegroundWindow();

        [DllImport("user32.dll")]
        public static extern bool BringWindowToTop(IntPtr hWnd);

        [DllImport("user32.dll")]
        public static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint lpdwProcessId);

        [DllImport("kernel32.dll")]
        public static extern uint GetCurrentThreadId();

        [DllImport("user32.dll")]
        public static extern bool AttachThreadInput(uint idAttach, uint idAttachTo, bool fAttach);

        [DllImport("user32.dll")]
        public static extern IntPtr SetFocus(IntPtr hWnd);

        [DllImport("user32.dll")]
        public static extern bool GetWindowRect(IntPtr hWnd, out RECT lpRect);

        [DllImport("user32.dll")]
        public static extern bool GetClientRect(IntPtr hWnd, out RECT lpRect);

        [DllImport("user32.dll")]
        public static extern bool ClientToScreen(IntPtr hWnd, ref POINT lpPoint);

        [DllImport("user32.dll")]
        public static extern bool GetCursorPos(out POINT lpPoint);

        [DllImport("user32.dll")]
        public static extern bool SetCursorPos(int X, int Y);

        [DllImport("user32.dll")]
        public static extern bool SetWindowPos(IntPtr hWnd, IntPtr hWndInsertAfter, int X, int Y, int cx, int cy, uint uFlags);

        [DllImport("user32.dll")]
        public static extern int GetWindowLong(IntPtr hWnd, int nIndex);

        [DllImport("user32.dll")]
        public static extern int SetWindowLong(IntPtr hWnd, int nIndex, int dwNewLong);

        [DllImport("user32.dll")]
        public static extern bool SwitchToThisWindow(IntPtr hWnd, bool fAltTab);

        [DllImport("user32.dll")]
        public static extern int GetSystemMetrics(int nIndex);

        [DllImport("user32.dll", SetLastError = true)]
        public static extern uint SendInput(uint nInputs, INPUT[] pInputs, int cbSize);

        [DllImport("user32.dll")]
        public static extern uint MapVirtualKey(uint uCode, uint uMapType);

        // ---------- SendInput 结构 ----------

        [StructLayout(LayoutKind.Sequential)]
        internal struct INPUT
        {
            public uint type;
            public INPUTUNION U;
        }

        [StructLayout(LayoutKind.Explicit)]
        internal struct INPUTUNION
        {
            [FieldOffset(0)] public MOUSEINPUT mi;
            [FieldOffset(0)] public KEYBDINPUT ki;
            [FieldOffset(0)] public HARDWAREINPUT hi;
        }

        [StructLayout(LayoutKind.Sequential)]
        internal struct MOUSEINPUT
        {
            public int dx;
            public int dy;
            public uint mouseData;
            public uint dwFlags;
            public uint time;
            public IntPtr dwExtraInfo;
        }

        [StructLayout(LayoutKind.Sequential)]
        internal struct KEYBDINPUT
        {
            public ushort wVk;
            public ushort wScan;
            public uint dwFlags;
            public uint time;
            public IntPtr dwExtraInfo;
        }

        [StructLayout(LayoutKind.Sequential)]
        internal struct HARDWAREINPUT
        {
            public uint uMsg;
            public ushort wParamL;
            public ushort wParamH;
        }

        private const uint INPUT_MOUSE = 0;
        private const uint INPUT_KEYBOARD = 1;
        private const uint KEYEVENTF_KEYUP = 0x0002;

        private const uint MOUSEEVENTF_MOVE = 0x0001;
        private const uint MOUSEEVENTF_LEFTDOWN = 0x0002;
        private const uint MOUSEEVENTF_LEFTUP = 0x0004;
        private const uint MOUSEEVENTF_ABSOLUTE = 0x8000;
        private const uint MOUSEEVENTF_VIRTUALDESK = 0x4000;

        private static readonly int InputSize = Marshal.SizeOf(typeof(INPUT));

        private static INPUT MakeKey(ushort vk, bool keyUp)
        {
            INPUT input = new INPUT();
            input.type = INPUT_KEYBOARD;
            input.U.ki.wVk = vk;
            input.U.ki.wScan = (ushort)MapVirtualKey(vk, 0);
            input.U.ki.dwFlags = keyUp ? KEYEVENTF_KEYUP : 0;
            input.U.ki.time = 0;
            input.U.ki.dwExtraInfo = IntPtr.Zero;
            return input;
        }

        public static void SendCtrlV()
        {
            INPUT[] inputs = new INPUT[4];
            inputs[0] = MakeKey(0x11, false); // Ctrl down
            inputs[1] = MakeKey(0x56, false); // V down
            inputs[2] = MakeKey(0x56, true);  // V up
            inputs[3] = MakeKey(0x11, true);  // Ctrl up
            SendInput((uint)inputs.Length, inputs, InputSize);
        }

        public static void SendEnter()
        {
            INPUT[] inputs = new INPUT[2];
            inputs[0] = MakeKey(0x0D, false); // Enter down
            inputs[1] = MakeKey(0x0D, true);  // Enter up
            SendInput((uint)inputs.Length, inputs, InputSize);
        }

        private static void TapKey(ushort vk)
        {
            INPUT[] inputs = new INPUT[2];
            inputs[0] = MakeKey(vk, false);
            inputs[1] = MakeKey(vk, true);
            SendInput((uint)inputs.Length, inputs, InputSize);
        }

        public static void ClickAt(int x, int y)
        {
            int vx = GetSystemMetrics(76); // SM_XVIRTUALSCREEN
            int vy = GetSystemMetrics(77); // SM_YVIRTUALSCREEN
            int vw = GetSystemMetrics(78); // SM_CXVIRTUALSCREEN
            int vh = GetSystemMetrics(79); // SM_CYVIRTUALSCREEN
            if (vw <= 1 || vh <= 1) return;

            int ax = (int)Math.Round((x - vx) * 65535.0 / (vw - 1));
            int ay = (int)Math.Round((y - vy) * 65535.0 / (vh - 1));

            INPUT move = new INPUT();
            move.type = INPUT_MOUSE;
            move.U.mi.dx = ax;
            move.U.mi.dy = ay;
            move.U.mi.dwFlags = MOUSEEVENTF_MOVE | MOUSEEVENTF_ABSOLUTE | MOUSEEVENTF_VIRTUALDESK;
            SendInput(1, new INPUT[] { move }, InputSize);
            Thread.Sleep(25);

            INPUT[] click = new INPUT[2];
            click[0] = new INPUT();
            click[0].type = INPUT_MOUSE;
            click[0].U.mi.dwFlags = MOUSEEVENTF_LEFTDOWN;
            click[1] = new INPUT();
            click[1].type = INPUT_MOUSE;
            click[1].U.mi.dwFlags = MOUSEEVENTF_LEFTUP;
            SendInput(2, click, InputSize);
        }

        // ---------- 窗口查找 ----------

        private static readonly Dictionary<uint, string> ProcNameCache = new Dictionary<uint, string>();
        private static readonly Dictionary<uint, string> ProcPathCache = new Dictionary<uint, string>();

        private static void GetProcessInfo(uint pid, out string name, out string path)
        {
            lock (ProcNameCache)
            {
                if (ProcNameCache.TryGetValue(pid, out name))
                {
                    ProcPathCache.TryGetValue(pid, out path);
                    return;
                }
            }
            name = "";
            path = "";
            try
            {
                using (Process p = Process.GetProcessById((int)pid))
                {
                    name = (p.ProcessName ?? "").ToLowerInvariant();
                    try { path = p.MainModule != null ? (p.MainModule.FileName ?? "") : ""; }
                    catch { path = ""; }
                }
            }
            catch
            {
                name = "";
                path = "";
            }
            lock (ProcNameCache)
            {
                ProcNameCache[pid] = name;
                ProcPathCache[pid] = path;
            }
        }

        public static List<WinInfo> GetVisibleWindows()
        {
            List<WinInfo> list = new List<WinInfo>();
            IntPtr fg = GetForegroundWindow();
            EnumWindowsProc callback = delegate(IntPtr hWnd, IntPtr lParam)
            {
                try
                {
                    if (!IsWindowVisible(hWnd)) return true;
                    int len = GetWindowTextLength(hWnd);
                    if (len <= 0) return true;
                    StringBuilder titleSb = new StringBuilder(len + 2);
                    GetWindowText(hWnd, titleSb, titleSb.Capacity);
                    string title = titleSb.ToString();
                    if (string.IsNullOrWhiteSpace(title)) return true;

                    RECT rc;
                    if (!GetWindowRect(hWnd, out rc)) return true;
                    int w = rc.Right - rc.Left;
                    int h = rc.Bottom - rc.Top;
                    if (w < 200 || h < 120) return true;

                    StringBuilder clsSb = new StringBuilder(256);
                    GetClassName(hWnd, clsSb, clsSb.Capacity);

                    uint pid;
                    GetWindowThreadProcessId(hWnd, out pid);
                    string procName;
                    string procPath;
                    GetProcessInfo(pid, out procName, out procPath);

                    WinInfo info = new WinInfo();
                    info.Hwnd = hWnd;
                    info.Title = title;
                    info.Proc = procName;
                    info.ProcPath = procPath;
                    info.ClassName = clsSb.ToString();
                    info.Rect = rc;
                    info.IsForeground = (hWnd == fg);
                    list.Add(info);
                }
                catch
                {
                    // 单个窗口读取失败不影响其它窗口
                }
                return true;
            };
            EnumWindows(callback, IntPtr.Zero);
            return list;
        }

        // ---------- 激活窗口 ----------

        public static bool ForceForeground(IntPtr hwnd)
        {
            if (hwnd == IntPtr.Zero || !IsWindow(hwnd)) return false;
            try
            {
                if (IsIconic(hwnd)) ShowWindow(hwnd, SW_RESTORE);
                else ShowWindow(hwnd, SW_SHOW);
            }
            catch { }

            if (GetForegroundWindow() == hwnd) return true;

            uint dummy;
            IntPtr fg = GetForegroundWindow();
            uint fgThread = fg != IntPtr.Zero ? GetWindowThreadProcessId(fg, out dummy) : 0;
            uint curThread = GetCurrentThreadId();
            uint targetThread = GetWindowThreadProcessId(hwnd, out dummy);

            bool attachedFg = false;
            bool attachedTarget = false;
            try
            {
                if (fgThread != 0 && fgThread != curThread)
                    attachedFg = AttachThreadInput(curThread, fgThread, true);
                if (targetThread != 0 && targetThread != curThread)
                    attachedTarget = AttachThreadInput(curThread, targetThread, true);

                BringWindowToTop(hwnd);
                SetForegroundWindow(hwnd);
                SetFocus(hwnd);
            }
            catch { }
            finally
            {
                if (attachedFg) AttachThreadInput(curThread, fgThread, false);
                if (attachedTarget) AttachThreadInput(curThread, targetThread, false);
            }

            Thread.Sleep(70);
            if (GetForegroundWindow() == hwnd) return true;

            // 发送一次 Alt 轻敲，绕过 Windows 的前台窗口锁
            try
            {
                TapKey(0x12);
                Thread.Sleep(30);
                SetForegroundWindow(hwnd);
            }
            catch { }
            Thread.Sleep(70);
            if (GetForegroundWindow() == hwnd) return true;

            try { SwitchToThisWindow(hwnd, true); }
            catch { }
            Thread.Sleep(90);
            return GetForegroundWindow() == hwnd;
        }

        public static bool LaunchCodexDesktop()
        {
            try
            {
                ProcessStartInfo psi = new ProcessStartInfo("explorer.exe", "shell:AppsFolder\\OpenAI.Codex_2p2nqsd0c76g0!App");
                psi.UseShellExecute = true;
                Process.Start(psi);
                return true;
            }
            catch { }

            try
            {
                ProcessStartInfo psi = new ProcessStartInfo("codex", "app");
                psi.UseShellExecute = true;
                psi.CreateNoWindow = true;
                Process.Start(psi);
                return true;
            }
            catch { }

            return false;
        }
    }
}