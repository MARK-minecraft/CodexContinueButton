using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Threading;

namespace CodexContinueButton
{
    public enum WatchStatus
    {
        Off,
        Idle,
        Busy,
        NoWindow,
        Unavailable,
        Sending
    }

    /// <summary>
    /// 后台监视 Codex 桌面版的任务状态：
    /// 1) 轮询窗口的 UI Automation 状态（停止按钮 / 处理中文字），从“运行中”变为“空闲”即认为任务结束；
    /// 2) 作为补充，同时监听 Codex 桌面版日志文件中新出现的 turn/completed、task_complete 等事件。
    /// </summary>
    public class AutoWatcher : IDisposable
    {
        private readonly AppConfig _cfg;
        private readonly object _gate = new object();
        private readonly CancellationTokenSource _cts = new CancellationTokenSource();

        private Thread _uiThread;
        private Thread _logThread;

        private bool _sawBusy;
        private int _idleTicks;
        private DateTime _lastCompletionUtc = DateTime.MinValue;
        private volatile bool _sending;
        private int _autoStreak;

        private string _logPath;
        private long _logOffset;

        /// <summary>状态变化（可能来自后台线程，调用方需切回 UI 线程）。</summary>
        public event Action<WatchStatus> StatusChanged;

        /// <summary>检测到一次任务结束（source 为 "ui" 或 "log"）。</summary>
        public event Action<string> CompletionDetected;

        public AutoWatcher(AppConfig cfg)
        {
            _cfg = cfg;
        }

        public int AutoStreak
        {
            get { lock (_gate) { return _autoStreak; } }
        }

        public void Start()
        {
            _uiThread = new Thread(UiLoop);
            _uiThread.IsBackground = true;
            _uiThread.Name = "CodexUiWatch";
            _uiThread.Start();

            _logThread = new Thread(LogLoop);
            _logThread.IsBackground = true;
            _logThread.Name = "CodexLogWatch";
            _logThread.Start();
        }

        public void Dispose()
        {
            try { _cts.Cancel(); } catch { }
        }

        private void SetStatus(WatchStatus status)
        {
            try
            {
                Action<WatchStatus> handler = StatusChanged;
                if (handler != null) handler(status);
            }
            catch { }
        }

        public void NotifySendingStarted()
        {
            _sending = true;
            SetStatus(WatchStatus.Sending);
        }

        public void NotifySendingEnded()
        {
            _sending = false;
        }

        public void IncrementAutoStreak()
        {
            lock (_gate) { _autoStreak++; }
        }

        /// <summary>用户手动点击发送：重新计数，并等待新一轮任务。</summary>
        public void NotifyManualSend()
        {
            lock (_gate)
            {
                _autoStreak = 0;
                _sawBusy = false;
                _idleTicks = 0;
            }
        }

        /// <summary>设置变更后重置状态判断，避免用旧状态触发自动发送。</summary>
        public void ResetForConfigChange()
        {
            lock (_gate)
            {
                _sawBusy = false;
                _idleTicks = 0;
            }
        }

        private void TriggerCompletion(string source)
        {
            DateTime now = DateTime.UtcNow;
            lock (_gate)
            {
                // 去重：UI 检测与日志监听可能同时报同一次结束
                if ((now - _lastCompletionUtc).TotalSeconds < 6.0) return;
                _lastCompletionUtc = now;
                _sawBusy = false;
                _idleTicks = 0;
            }
            try
            {
                Action<string> handler = CompletionDetected;
                if (handler != null) handler(source);
            }
            catch { }
        }

        // ---------- UI 状态轮询 ----------

        private void UiLoop()
        {
            while (!_cts.IsCancellationRequested)
            {
                int sleepMs = 1000;
                try
                {
                    if (!_cfg.AutoSend)
                    {
                        SetStatus(WatchStatus.Off);
                        lock (_gate) { _sawBusy = false; _idleTicks = 0; }
                        sleepMs = 700;
                    }
                    else if (_sending)
                    {
                        sleepMs = 200;
                    }
                    else
                    {
                        bool isDesktop;
                        WinInfo target = CodexAutomation.FindTargetWindow(_cfg.TargetMode ?? "auto", out isDesktop);
                        if (target == null)
                        {
                            SetStatus(WatchStatus.NoWindow);
                            lock (_gate) { _sawBusy = false; _idleTicks = 0; }
                        }
                        else if (!isDesktop)
                        {
                            // 终端里的 Codex 无法读取界面状态，只支持手动点击发送
                            SetStatus(WatchStatus.Unavailable);
                            lock (_gate) { _sawBusy = false; _idleTicks = 0; }
                        }
                        else
                        {
                            UiState state = CodexAutomation.GetUiState(target.Hwnd);
                            if (state == UiState.Busy)
                            {
                                lock (_gate)
                                {
                                    _sawBusy = true;
                                    _idleTicks = 0;
                                }
                                SetStatus(WatchStatus.Busy);
                            }
                            else if (state == UiState.Idle)
                            {
                                SetStatus(WatchStatus.Idle);
                                bool fire = false;
                                lock (_gate)
                                {
                                    if (_sawBusy)
                                    {
                                        _idleTicks++;
                                        // 连续两次读到空闲，才判定任务真正结束
                                        if (_idleTicks >= 2)
                                        {
                                            _sawBusy = false;
                                            _idleTicks = 0;
                                            fire = true;
                                        }
                                    }
                                }
                                if (fire) TriggerCompletion("ui");
                            }
                            else
                            {
                                SetStatus(WatchStatus.Unavailable);
                            }
                        }
                    }
                }
                catch
                {
                    // 忽略单次轮询异常
                }

                try
                {
                    if (_cts.Token.WaitHandle.WaitOne(sleepMs)) break;
                }
                catch
                {
                    break;
                }
            }
        }

        // ---------- 日志监听（补充通道） ----------

        private void LogLoop()
        {
            while (!_cts.IsCancellationRequested)
            {
                try
                {
                    string file = FindNewestDesktopLog();
                    if (file != null)
                    {
                        FileInfo fi = new FileInfo(file);
                        long len = fi.Exists ? fi.Length : 0;

                        if (!string.Equals(file, _logPath, StringComparison.OrdinalIgnoreCase))
                        {
                            // 新日志文件：从末尾开始，只处理以后追加的内容
                            _logPath = file;
                            _logOffset = len;
                        }
                        if (len < _logOffset) _logOffset = 0;

                        if (len > _logOffset)
                        {
                            using (FileStream fs = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
                            {
                                fs.Seek(_logOffset, SeekOrigin.Begin);
                                int toRead = (int)Math.Min(len - _logOffset, 4 * 1024 * 1024);
                                byte[] buffer = new byte[toRead];
                                int read = fs.Read(buffer, 0, toRead);
                                _logOffset += read;
                                string chunk = Encoding.UTF8.GetString(buffer, 0, read);
                                string[] lines = chunk.Split('\n');
                                foreach (string raw in lines)
                                {
                                    string line = raw.Trim();
                                    if (line.Length == 0) continue;

                                    if (line.IndexOf("turn/completed", StringComparison.OrdinalIgnoreCase) >= 0
                                        || line.IndexOf("\"task_complete\"", StringComparison.OrdinalIgnoreCase) >= 0
                                        || line.IndexOf("'task_complete'", StringComparison.OrdinalIgnoreCase) >= 0
                                        || line.IndexOf("agent-turn-complete", StringComparison.OrdinalIgnoreCase) >= 0)
                                    {
                                        TriggerCompletion("log");
                                    }
                                    else if (line.IndexOf("turn/started", StringComparison.OrdinalIgnoreCase) >= 0
                                        || line.IndexOf("\"task_started\"", StringComparison.OrdinalIgnoreCase) >= 0
                                        || line.IndexOf("'task_started'", StringComparison.OrdinalIgnoreCase) >= 0)
                                    {
                                        lock (_gate)
                                        {
                                            _sawBusy = true;
                                            _idleTicks = 0;
                                        }
                                    }
                                }
                            }
                        }
                    }
                }
                catch
                {
                    // 忽略日志读取异常
                }

                try
                {
                    if (_cts.Token.WaitHandle.WaitOne(1200)) break;
                }
                catch
                {
                    break;
                }
            }
        }

        private static string FindNewestDesktopLog()
        {
            string best = null;
            DateTime bestTime = DateTime.MinValue;
            try
            {
                string localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
                List<string> logRoots = new List<string>();

                string packages = Path.Combine(localAppData, "Packages");
                if (Directory.Exists(packages))
                {
                    try
                    {
                        foreach (string dir in Directory.GetDirectories(packages, "OpenAI.Codex_*"))
                        {
                            logRoots.Add(Path.Combine(dir, "LocalCache", "Local", "Codex", "Logs"));
                        }
                    }
                    catch { }
                }
                logRoots.Add(Path.Combine(localAppData, "Codex", "Logs"));

                DateTime now = DateTime.Now;
                foreach (string root in logRoots)
                {
                    if (!Directory.Exists(root)) continue;
                    for (int dayOffset = 0; dayOffset < 2; dayOffset++)
                    {
                        DateTime day = now.AddDays(-dayOffset);
                        string dir = Path.Combine(root, day.ToString("yyyy"), day.ToString("MM"), day.ToString("dd"));
                        if (!Directory.Exists(dir)) continue;
                        try
                        {
                            foreach (string f in Directory.GetFiles(dir, "codex-desktop-*.log"))
                            {
                                DateTime t = File.GetLastWriteTimeUtc(f);
                                if (t > bestTime)
                                {
                                    bestTime = t;
                                    best = f;
                                }
                            }
                        }
                        catch { }
                    }
                }
            }
            catch { }
            return best;
        }
    }
}