using System;
using System.Collections.Generic;
using System.Collections.Specialized;
using System.Diagnostics;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Media.Imaging;

namespace CodexContinueButton
{
    public enum SendOutcome
    {
        Success,
        NoWindow,
        LaunchFailed,
        Failed
    }

    public enum UiState
    {
        Unknown,
        Idle,
        Busy
    }

    /// <summary>
    /// 通过窗口自动化向 Codex 发送文本，并读取 Codex 桌面版“正在生成/空闲”的状态。
    /// </summary>
    public static class CodexAutomation
    {
        private static readonly HashSet<string> TerminalProcs = new HashSet<string>
        {
            "windowsterminal", "wt", "openconsole", "conhost", "cmd", "powershell", "pwsh",
            "wezterm-gui", "alacritty", "mintty", "hyper", "codex"
        };

        private static readonly HashSet<string> TerminalClasses = new HashSet<string>
        {
            "ConsoleWindowClass", "CASCADIA_HOSTING_WINDOW_CLASS", "mintty", "Alacritty"
        };

        public static bool IsDesktopWindow(WinInfo w)
        {
            if (w == null) return false;
            string proc = w.Proc ?? "";
            string cls = w.ClassName ?? "";
            if (proc == "chatgpt") return true;
            // 新版/独立安装的 Codex 桌面版可能叫 Codex.exe；终端/控制台窗口除外
            if (proc == "codex" && !TerminalClasses.Contains(cls) && !cls.StartsWith("Console", StringComparison.OrdinalIgnoreCase))
                return true;
            if (!string.IsNullOrEmpty(w.ProcPath) && w.ProcPath.IndexOf("OpenAI.Codex", StringComparison.OrdinalIgnoreCase) >= 0
                && !TerminalClasses.Contains(cls))
                return true;
            return false;
        }

        public static bool IsTerminalWindow(WinInfo w)
        {
            if (w == null) return false;
            if (IsDesktopWindow(w)) return false;
            if (TerminalProcs.Contains(w.Proc ?? "")) return true;
            if (TerminalClasses.Contains(w.ClassName ?? "")) return true;
            return false;
        }

        private static bool TitleLooksLikeCodex(string title)
        {
            if (string.IsNullOrEmpty(title)) return false;
            return title.IndexOf("codex", StringComparison.OrdinalIgnoreCase) >= 0;
        }

        /// <summary>
        /// 找到要发送的目标窗口。找不到返回 null。
        /// targetMode: auto | desktop | terminal
        /// </summary>
        public static WinInfo FindTargetWindow(string targetMode, out bool isDesktopApp)
        {
            isDesktopApp = false;
            string mode = targetMode ?? "auto";
            List<WinInfo> windows = Native.GetVisibleWindows();

            List<WinInfo> desktops = new List<WinInfo>();
            List<WinInfo> terminals = new List<WinInfo>();
            WinInfo fg = null;

            foreach (WinInfo w in windows)
            {
                if (w.IsForeground) fg = w;
                if (mode != "terminal" && IsDesktopWindow(w)) desktops.Add(w);
                else if (mode != "desktop" && IsTerminalWindow(w)) terminals.Add(w);
            }

            desktops = desktops.OrderByDescending(x => x.Area).ToList();
            terminals = terminals.OrderByDescending(x => x.Area).ToList();

            if (mode == "desktop")
            {
                WinInfo pick = null;
                if (fg != null && desktops.Contains(fg)) pick = fg;
                else if (desktops.Count > 0) pick = desktops[0];
                if (pick != null) { isDesktopApp = true; return pick; }
                return null;
            }

            if (mode == "terminal")
            {
                WinInfo pick = null;
                if (fg != null && terminals.Contains(fg)) pick = fg;
                else if (terminals.Count > 0) pick = terminals[0];
                if (pick != null) { isDesktopApp = false; return pick; }
                return null;
            }

            // auto：优先前景窗口；其次 Codex 桌面版；最后标题含 codex 的终端
            if (fg != null)
            {
                if (desktops.Contains(fg)) { isDesktopApp = true; return fg; }
                if (terminals.Contains(fg) && TitleLooksLikeCodex(fg.Title)) { isDesktopApp = false; return fg; }
            }
            if (desktops.Count > 0) { isDesktopApp = true; return desktops[0]; }
            foreach (WinInfo t in terminals)
            {
                if (TitleLooksLikeCodex(t.Title)) { isDesktopApp = false; return t; }
            }
            return null;
        }

        // ---------- 读取 Codex 状态（仅桌面版） ----------

        private static readonly string[] WorkingWords = new string[]
        {
            "working…", "working...", "处理中…", "处理中...", "处理中", "正在处理…", "正在处理...", "正在处理",
            "thinking…", "thinking...", "思考中…", "思考中...", "运行中…", "运行中...", "running…", "running..."
        };

        private static bool IsStopName(string raw)
        {
            if (string.IsNullOrEmpty(raw)) return false;
            string n = raw.Trim().ToLowerInvariant();
            if (n.Length == 0 || n.Length > 40) return false;
            if (n == "stop" || n.StartsWith("stop ", StringComparison.Ordinal) || n.Contains("stop generating")) return true;
            if (n.Contains("停止") || n.Contains("中止") || n.Contains("中断") || n.Contains("中斷")) return true;
            return false;
        }

        private static bool IsWorkingName(string raw)
        {
            if (string.IsNullOrEmpty(raw)) return false;
            string n = raw.Trim().ToLowerInvariant();
            foreach (string w in WorkingWords)
            {
                if (n == w || n.StartsWith(w, StringComparison.Ordinal)) return true;
            }
            return false;
        }

        /// <summary>
        /// 通过 UI Automation 判断 Codex 桌面版窗口当前是否在生成回复。
        /// 找不到无障碍树或窗口无法访问时返回 Unknown。
        /// </summary>
        public static UiState GetUiState(IntPtr hwnd)
        {
            if (hwnd == IntPtr.Zero || !Native.IsWindow(hwnd)) return UiState.Unknown;
            try
            {
                AutomationElement root = AutomationElement.FromHandle(hwnd);
                if (root == null) return UiState.Unknown;
                RECT wr;
                if (!Native.GetWindowRect(hwnd, out wr)) return UiState.Unknown;
                double windowHeight = Math.Max(1, wr.Bottom - wr.Top);
                double windowWidth = Math.Max(1, wr.Right - wr.Left);
                double bottomZone = wr.Top + windowHeight * 0.58;
                double statusZone = wr.Top + windowHeight * 0.70;
                bool iconic = Native.IsIconic(hwnd);

                // 1) 生成中会出现“停止生成 / Stop generating”按钮（位于底部输入区）
                var buttonCond = new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.Button);
                AutomationElementCollection buttons = root.FindAll(TreeScope.Descendants, buttonCond);
                int btnCount = Math.Min(buttons.Count, 300);
                bool sawAnyButton = btnCount > 0;
                for (int i = 0; i < btnCount; i++)
                {
                    try
                    {
                        AutomationElement el = buttons[i];
                        string name = el.Current.Name ?? "";
                        if (name.Length == 0)
                        {
                            string help = el.Current.HelpText ?? "";
                            if (help.Length == 0) continue;
                            name = help;
                        }
                        if (!IsStopName(name)) continue;
                        if (!iconic)
                        {
                            Rect r = el.Current.BoundingRectangle;
                            if (!r.IsEmpty && r.Width > 1 && r.Height > 1)
                            {
                                if (r.Top < bottomZone) continue;
                                if (r.Width > windowWidth * 0.6) continue;
                            }
                        }
                        return UiState.Busy;
                    }
                    catch { }
                }

                // 2) 输入框附近出现“处理中… / Working…”之类的短文本也算生成中
                var textCond = new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.Text);
                AutomationElementCollection texts = root.FindAll(TreeScope.Descendants, textCond);
                int textCount = Math.Min(texts.Count, 500);
                bool sawAnyText = textCount > 0;
                for (int i = 0; i < textCount; i++)
                {
                    try
                    {
                        AutomationElement el = texts[i];
                        string name = el.Current.Name ?? "";
                        if (name.Length == 0 || name.Length > 32) continue;
                        if (!IsWorkingName(name)) continue;
                        Rect r = el.Current.BoundingRectangle;
                        if (r.IsEmpty || r.Height > windowHeight * 0.3) continue;
                        if (r.Top < statusZone) continue;
                        return UiState.Busy;
                    }
                    catch { }
                }

                // 完全没有子元素，说明无障碍树没有开启，不能断言是空闲
                if (!sawAnyButton && !sawAnyText) return UiState.Unknown;
                return UiState.Idle;
            }
            catch
            {
                return UiState.Unknown;
            }
        }

        // ---------- 聚焦输入框 ----------

        private static bool FocusComposerViaUia(IntPtr hwnd)
        {
            try
            {
                AutomationElement root = AutomationElement.FromHandle(hwnd);
                if (root == null) return false;
                RECT wr;
                if (!Native.GetWindowRect(hwnd, out wr)) return false;
                double windowHeight = Math.Max(1, wr.Bottom - wr.Top);
                double minBottom = wr.Top + windowHeight * 0.58;

                System.Windows.Automation.Condition editCond = new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.Edit);
                System.Windows.Automation.Condition docCond = new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.Document);
                System.Windows.Automation.Condition cond = new OrCondition(editCond, docCond);
                AutomationElementCollection els = root.FindAll(TreeScope.Descendants, cond);

                AutomationElement best = null;
                double bestBottom = double.MinValue;
                Rect bestRect = Rect.Empty;
                int count = Math.Min(els.Count, 200);
                for (int i = 0; i < count; i++)
                {
                    try
                    {
                        AutomationElement el = els[i];
                        if (!el.Current.IsEnabled) continue;
                        Rect r = el.Current.BoundingRectangle;
                        if (r.IsEmpty || r.Width < 120 || r.Height < 18) continue;
                        if (r.Height > windowHeight * 0.6) continue;      // 排除整页文档容器
                        if (r.Bottom < minBottom) continue;                // 输入框在窗口底部
                        if (r.Bottom > bestBottom)
                        {
                            best = el;
                            bestBottom = r.Bottom;
                            bestRect = r;
                        }
                    }
                    catch { }
                }
                if (best == null) return false;

                try { best.SetFocus(); } catch { }
                Thread.Sleep(80);

                try
                {
                    AutomationElement focused = AutomationElement.FocusedElement;
                    if (focused != null && SameElement(focused, best))
                    {
                        return true;
                    }
                }
                catch { }

                if (!bestRect.IsEmpty)
                {
                    Native.ClickAt((int)Math.Round(bestRect.Left + bestRect.Width / 2.0),
                                   (int)Math.Round(bestRect.Top + bestRect.Height / 2.0));
                    Thread.Sleep(90);
                    return true;
                }
                return false;
            }
            catch
            {
                return false;
            }
        }

        private static bool SameElement(AutomationElement a, AutomationElement b)
        {
            try
            {
                int[] ra = a.GetRuntimeId();
                int[] rb = b.GetRuntimeId();
                if (ra == null || rb == null || ra.Length != rb.Length) return false;
                for (int i = 0; i < ra.Length; i++)
                {
                    if (ra[i] != rb[i]) return false;
                }
                return true;
            }
            catch
            {
                return false;
            }
        }

        private static bool PrepareTarget(IntPtr hwnd, bool isDesktop)
        {
            bool ok = Native.ForceForeground(hwnd);
            if (!ok) return false;
            Thread.Sleep(110);
            if (Native.GetForegroundWindow() != hwnd) return false;
            if (!isDesktop) return true;

            if (FocusComposerViaUia(hwnd)) return true;

            // UI Automation 不可用时的兜底：点击窗口底部中央的输入区域
            ClickComposerFallback(hwnd);
            Thread.Sleep(120);
            return Native.GetForegroundWindow() == hwnd;
        }

        private static void ClickComposerFallback(IntPtr hwnd)
        {
            RECT cr;
            if (!Native.GetClientRect(hwnd, out cr)) return;
            int width = cr.Right - cr.Left;
            int height = cr.Bottom - cr.Top;
            if (width <= 0 || height <= 0) return;
            int offset = Math.Max(84, Math.Min(120, height * 11 / 100));
            POINT p = new POINT();
            p.X = width / 2;
            p.Y = Math.Max(10, height - offset);
            if (!Native.ClientToScreen(hwnd, ref p)) return;
            Native.ClickAt(p.X, p.Y);
        }

        // ---------- 发送 ----------

        public static async Task<SendOutcome> SendTextAsync(string text, AppConfig cfg, Action<string> progress)
        {
            text = (text ?? "").Trim();
            if (text.Length == 0) text = "继续";

            string mode = cfg.TargetMode ?? "auto";
            bool isDesktop;
            WinInfo target = FindTargetWindow(mode, out isDesktop);

            if (target == null && cfg.LaunchIfMissing && mode != "terminal")
            {
                if (progress != null) progress("正在启动 Codex…");
                if (!Native.LaunchCodexDesktop()) return SendOutcome.LaunchFailed;
                for (int i = 0; i < 40 && target == null; i++)
                {
                    await Task.Delay(500);
                    target = FindTargetWindow(mode, out isDesktop);
                }
            }
            if (target == null) return SendOutcome.NoWindow;

            IntPtr hwnd = target.Hwnd;

            bool ready = await Task.Run(() => PrepareTarget(hwnd, isDesktop));
            if (!ready) return SendOutcome.Failed;

            if (Native.GetForegroundWindow() != hwnd)
            {
                bool again = await Task.Run(() => Native.ForceForeground(hwnd));
                if (!again) return SendOutcome.Failed;
                await Task.Delay(90);
            }
            if (Native.GetForegroundWindow() != hwnd) return SendOutcome.Failed;

            ClipboardSnapshot snapshot = ClipboardSnapshot.Capture();
            try
            {
                bool clipOk = false;
                for (int i = 0; i < 6 && !clipOk; i++)
                {
                    try
                    {
                        Clipboard.SetText(text);
                        clipOk = true;
                    }
                    catch
                    {
                        await Task.Delay(60);
                    }
                }
                if (!clipOk) return SendOutcome.Failed;

                await Task.Delay(70);
                if (Native.GetForegroundWindow() != hwnd) return SendOutcome.Failed;

                Native.SendCtrlV();
                await Task.Delay(280);

                // 粘贴期间如果焦点被切到别的窗口，就不要再按回车
                if (Native.GetForegroundWindow() != hwnd) return SendOutcome.Failed;

                Native.SendEnter();
                await Task.Delay(420);
                return SendOutcome.Success;
            }
            finally
            {
                try { snapshot.Restore(); } catch { }
            }
        }

        // ---------- 剪贴板备份与恢复 ----------

        private class ClipboardSnapshot
        {
            private bool _hadText;
            private string _text;
            private bool _hadImage;
            private BitmapSource _image;
            private bool _hadFiles;
            private string[] _files;

            public static ClipboardSnapshot Capture()
            {
                ClipboardSnapshot s = new ClipboardSnapshot();
                try
                {
                    if (Clipboard.ContainsText())
                    {
                        s._hadText = true;
                        s._text = Clipboard.GetText();
                    }
                }
                catch { }
                try
                {
                    if (Clipboard.ContainsImage())
                    {
                        s._hadImage = true;
                        s._image = Clipboard.GetImage();
                    }
                }
                catch { }
                try
                {
                    if (Clipboard.ContainsFileDropList())
                    {
                        s._hadFiles = true;
                        StringCollection col = Clipboard.GetFileDropList();
                        if (col != null)
                        {
                            string[] arr = new string[col.Count];
                            col.CopyTo(arr, 0);
                            s._files = arr;
                        }
                    }
                }
                catch { }
                return s;
            }

            public void Restore()
            {
                try
                {
                    if (_hadText)
                    {
                        Clipboard.SetText(_text ?? "");
                    }
                    else if (_hadImage && _image != null)
                    {
                        Clipboard.SetImage(_image);
                    }
                    else if (_hadFiles && _files != null)
                    {
                        StringCollection col = new StringCollection();
                        col.AddRange(_files);
                        Clipboard.SetFileDropList(col);
                    }
                }
                catch { }
            }
        }
    }
}