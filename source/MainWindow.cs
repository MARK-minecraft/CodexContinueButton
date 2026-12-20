using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using System.Windows.Threading;
using Microsoft.Win32;
using WF = System.Windows.Forms;
using SD = System.Drawing;
using IOPath = System.IO.Path;

namespace CodexContinueButton
{
    public class MainWindow : Window
    {
        private const int ShadowPad = 14;
        private const string AutoStartKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
        private const string AutoStartName = "CodexContinueButton";

        private readonly AppConfig _config;
        private readonly AutoWatcher _watcher;

        private Grid _root;
        private Border _card;
        private Border _toast;
        private TextBlock _toastText;
        private DispatcherTimer _toastTimer;
        private StackPanel _defaultPanel;
        private TextBlock _defaultText;
        private Viewbox _iconView;
        private Ellipse _statusDot;
        private ScaleTransform _cardScale;
        private WF.NotifyIcon _tray;

        private IntPtr _hwnd = IntPtr.Zero;
        private bool _mouseDown;
        private bool _dragging;
        private Point _cursorDown;
        private double _downLeft;
        private double _downTop;

        private bool _sending;
        private bool _autoScheduled;
        private int _sendEpoch;
        private bool _settingsOpen;
        private WatchStatus _status = WatchStatus.Off;

        public AppConfig Config
        {
            get { return _config; }
        }

        public MainWindow(AppConfig config)
        {
            _config = config ?? new AppConfig();
            _config.Normalize();

            InitializeWindow();
            ApplyAppearance();
            PositionWindow();
            ApplyMode();
            InitTray();

            _watcher = new AutoWatcher(_config);
            _watcher.StatusChanged += OnWatcherStatus;
            _watcher.CompletionDetected += OnCompletionDetected;
            _watcher.Start();

            Loaded += delegate
            {
                ShowToast("左键发送「" + ShortText(_config.Text, 8) + "」 · 右键菜单", 2600);
            };
        }

        private void InitializeWindow()
        {
            Title = "Codex 继续按钮";
            WindowStyle = WindowStyle.None;
            AllowsTransparency = true;
            Background = Brushes.Transparent;
            ResizeMode = ResizeMode.NoResize;
            ShowInTaskbar = false;
            SizeToContent = SizeToContent.Manual;
            WindowStartupLocation = WindowStartupLocation.Manual;
            UseLayoutRounding = true;
            SnapsToDevicePixels = true;

            _root = new Grid();
            _root.Background = Brushes.Transparent;

            _cardScale = new ScaleTransform(1.0, 1.0);
            _card = new Border();
            _card.CornerRadius = new CornerRadius(24);
            _card.BorderThickness = new Thickness(1);
            _card.BorderBrush = new SolidColorBrush(Color.FromArgb(60, 255, 255, 255));
            _card.Margin = new Thickness(ShadowPad);
            _card.RenderTransformOrigin = new Point(0.5, 0.5);
            _card.RenderTransform = _cardScale;
            _card.Cursor = Cursors.Hand;
            _card.ClipToBounds = false;
            DropShadowEffect shadow = new DropShadowEffect();
            shadow.BlurRadius = 20;
            shadow.ShadowDepth = 3;
            shadow.Direction = 270;
            shadow.Color = Colors.Black;
            shadow.Opacity = 0.34;
            shadow.RenderingBias = RenderingBias.Performance;
            _card.Effect = shadow;

            _defaultPanel = new StackPanel();
            _defaultPanel.HorizontalAlignment = HorizontalAlignment.Center;
            _defaultPanel.VerticalAlignment = VerticalAlignment.Center;
            _defaultPanel.IsHitTestVisible = false;

            _iconView = new Viewbox();
            _iconView.Stretch = Stretch.Uniform;
            _iconView.Margin = new Thickness(0, 0, 0, 3);
            System.Windows.Shapes.Path triangle = new System.Windows.Shapes.Path();
            triangle.Data = Geometry.Parse("M 0,0 L 18,11 L 0,22 Z");
            triangle.Fill = Brushes.White;
            triangle.Opacity = 0.96;
            _iconView.Child = triangle;

            _defaultText = new TextBlock();
            _defaultText.Foreground = Brushes.White;
            _defaultText.FontWeight = FontWeights.SemiBold;
            _defaultText.FontFamily = new FontFamily("Microsoft YaHei UI, Segoe UI");
            _defaultText.TextAlignment = TextAlignment.Center;
            _defaultText.HorizontalAlignment = HorizontalAlignment.Center;
            _defaultText.TextTrimming = TextTrimming.CharacterEllipsis;

            _defaultPanel.Children.Add(_iconView);
            _defaultPanel.Children.Add(_defaultText);
            _card.Child = _defaultPanel;

            _root.Children.Add(_card);

            _toastText = new TextBlock();
            _toastText.Foreground = Brushes.White;
            _toastText.FontSize = 11.5;
            _toastText.TextAlignment = TextAlignment.Center;
            _toastText.TextWrapping = TextWrapping.NoWrap;
            _toastText.TextTrimming = TextTrimming.CharacterEllipsis;

            _toast = new Border();
            _toast.Background = new SolidColorBrush(Color.FromArgb(228, 17, 24, 39));
            _toast.CornerRadius = new CornerRadius(9);
            _toast.Padding = new Thickness(9, 4, 9, 4);
            _toast.HorizontalAlignment = HorizontalAlignment.Center;
            _toast.VerticalAlignment = VerticalAlignment.Bottom;
            _toast.Margin = new Thickness(ShadowPad + 4, 0, ShadowPad + 4, ShadowPad + 12);
            _toast.Visibility = Visibility.Collapsed;
            _toast.IsHitTestVisible = false;
            _toast.Child = _toastText;
            _root.Children.Add(_toast);

            _statusDot = new Ellipse();
            _statusDot.Width = 13;
            _statusDot.Height = 13;
            _statusDot.Stroke = Brushes.White;
            _statusDot.StrokeThickness = 2;
            _statusDot.HorizontalAlignment = HorizontalAlignment.Right;
            _statusDot.VerticalAlignment = VerticalAlignment.Bottom;
            _statusDot.Margin = new Thickness(0, 0, ShadowPad + 7, ShadowPad + 7);
            _statusDot.Fill = new SolidColorBrush(Color.FromRgb(0x9C, 0xA3, 0xAF));
            _statusDot.IsHitTestVisible = false;
            _root.Children.Add(_statusDot);

            Content = _root;

            _toastTimer = new DispatcherTimer();
            _toastTimer.Tick += delegate
            {
                _toastTimer.Stop();
                _toast.Visibility = Visibility.Collapsed;
            };

            _card.MouseLeftButtonDown += OnCardMouseDown;
            _card.MouseMove += OnCardMouseMove;
            _card.MouseLeftButtonUp += OnCardMouseUp;
            _card.MouseEnter += delegate
            {
                if (!_mouseDown) AnimateScale(1.035, 110);
            };
            _card.MouseLeave += delegate
            {
                if (!_mouseDown) AnimateScale(1.0, 130);
            };
            _card.MouseRightButtonDown += delegate(object s, MouseButtonEventArgs e) { e.Handled = true; };
            _card.MouseRightButtonUp += OnCardRightClick;
            _card.MouseWheel += OnCardWheel;
        }

        // ---------- 窗口句柄 / 桌面模式 ----------

        protected override void OnSourceInitialized(EventArgs e)
        {
            base.OnSourceInitialized(e);
            _hwnd = new WindowInteropHelper(this).Handle;

            int ex = Native.GetWindowLong(_hwnd, Native.GWL_EXSTYLE);
            ex |= Native.WS_EX_TOOLWINDOW;
            ex &= ~Native.WS_EX_APPWINDOW;
            Native.SetWindowLong(_hwnd, Native.GWL_EXSTYLE, ex);
            Native.SetWindowPos(_hwnd, IntPtr.Zero, 0, 0, 0, 0,
                Native.SWP_NOMOVE | Native.SWP_NOSIZE | Native.SWP_NOZORDER | Native.SWP_NOACTIVATE | Native.SWP_FRAMECHANGED);

            HwndSource source = HwndSource.FromHwnd(_hwnd);
            if (source != null) source.AddHook(WndProc);
            ApplyMode();
        }

        private IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
        {
            // 桌面模式：任何试图改变 Z 序的操作都压回最底层，像桌面挂件一样不遮挡其他窗口
            if (msg == (int)Native.WM_WINDOWPOSCHANGING && lParam != IntPtr.Zero && _config.Mode == "desktop")
            {
                WINDOWPOS wp = (WINDOWPOS)Marshal.PtrToStructure(lParam, typeof(WINDOWPOS));
                if (wp.hwndInsertAfter != Native.HWND_BOTTOM)
                {
                    wp.hwndInsertAfter = Native.HWND_BOTTOM;
                    wp.flags &= ~Native.SWP_NOZORDER;
                    Marshal.StructureToPtr(wp, lParam, false);
                }
            }
            return IntPtr.Zero;
        }

        private void ApplyMode()
        {
            bool topMost = _config.Mode != "desktop";
            Topmost = topMost;
            if (!topMost && _hwnd != IntPtr.Zero)
            {
                Native.SetWindowPos(_hwnd, Native.HWND_BOTTOM, 0, 0, 0, 0,
                    Native.SWP_NOMOVE | Native.SWP_NOSIZE | Native.SWP_NOACTIVATE);
            }
        }

        // ---------- 外观 / 位置 ----------

        public void ApplyAppearance()
        {
            _config.Normalize();

            double side = _config.Size + ShadowPad * 2;
            Width = side;
            Height = side;
            _card.CornerRadius = new CornerRadius(Math.Max(10, _config.Size * 0.24));

            BitmapImage bmp = null;
            if (!string.IsNullOrEmpty(_config.ImagePath) && File.Exists(_config.ImagePath))
            {
                try { bmp = LoadBitmap(_config.ImagePath, 512); }
                catch { bmp = null; }
            }

            if (bmp != null)
            {
                ImageBrush brush = new ImageBrush(bmp);
                brush.Stretch = Stretch.UniformToFill;
                _card.Background = brush;
                _defaultPanel.Visibility = Visibility.Collapsed;
            }
            else
            {
                LinearGradientBrush grad = new LinearGradientBrush();
                grad.StartPoint = new Point(0, 0);
                grad.EndPoint = new Point(1, 1);
                grad.GradientStops.Add(new GradientStop(Color.FromRgb(0x5A, 0xA9, 0xFF), 0.0));
                grad.GradientStops.Add(new GradientStop(Color.FromRgb(0x25, 0x63, 0xEB), 1.0));
                _card.Background = grad;

                _defaultPanel.Visibility = Visibility.Visible;
                string shown = ShortText(_config.Text, 4);
                _defaultText.Text = shown;
                double fontFactor = shown.Length <= 2 ? 0.21 : (shown.Length <= 3 ? 0.165 : 0.13);
                _defaultText.FontSize = Math.Max(12, _config.Size * fontFactor);
                double iconSide = Math.Max(12, _config.Size * 0.19);
                _iconView.Width = iconSide;
                _iconView.Height = iconSide;
            }

            _toast.MaxWidth = _config.Size + ShadowPad * 2 - 10;
        }

        private void PositionWindow()
        {
            Rect wa = SystemParameters.WorkArea;
            double defLeft = wa.Right - Width - 24;
            double defTop = wa.Bottom - Height - 96;

            double left = _config.Left.HasValue ? _config.Left.Value : defLeft;
            double top = _config.Top.HasValue ? _config.Top.Value : defTop;

            if (double.IsNaN(left) || double.IsInfinity(left)) left = defLeft;
            if (double.IsNaN(top) || double.IsInfinity(top)) top = defTop;

            Left = left;
            Top = top;
        }

        private void ResetPosition()
        {
            Rect wa = SystemParameters.WorkArea;
            Left = wa.Right - Width - 24;
            Top = wa.Bottom - Height - 96;
            SavePosition();
            ShowToast("已移回桌面右下角");
        }

        private void SaveConfig()
        {
            _config.Save();
        }

        private void SavePosition()
        {
            _config.Left = Left;
            _config.Top = Top;
            _config.Save();
        }

        /// <summary>设置窗口保存后调用：应用新配置并持久化。</summary>
        public void ApplyExternalConfigChange()
        {
            _config.Normalize();
            ApplyAppearance();
            ApplyMode();
            UpdateTooltip();
            _config.Save();
            if (_watcher != null) _watcher.ResetForConfigChange();
            if (!_config.AutoSend) UpdateStatus(WatchStatus.Off);
        }

        // ---------- 鼠标交互 ----------

        private Point GetCursorDip()
        {
            POINT p;
            if (!Native.GetCursorPos(out p)) return new Point(0, 0);
            DpiScale dpi = VisualTreeHelper.GetDpi(this);
            return new Point(p.X / dpi.DpiScaleX, p.Y / dpi.DpiScaleY);
        }

        private void OnCardMouseDown(object sender, MouseButtonEventArgs e)
        {
            if (e.ChangedButton != MouseButton.Left) return;
            _mouseDown = true;
            _dragging = false;
            _cursorDown = GetCursorDip();
            _downLeft = Left;
            _downTop = Top;
            _card.CaptureMouse();
            AnimateScale(0.96, 80);
            e.Handled = true;
        }

        private void OnCardMouseMove(object sender, MouseEventArgs e)
        {
            if (!_mouseDown) return;
            Point cur = GetCursorDip();
            double dx = cur.X - _cursorDown.X;
            double dy = cur.Y - _cursorDown.Y;
            if (!_dragging && (Math.Abs(dx) > 5 || Math.Abs(dy) > 5))
            {
                _dragging = true;
                _card.Cursor = Cursors.SizeAll;
                AnimateScale(1.0, 60);
            }
            if (_dragging)
            {
                Left = _downLeft + dx;
                Top = _downTop + dy;
            }
            e.Handled = true;
        }

        private void OnCardMouseUp(object sender, MouseButtonEventArgs e)
        {
            if (!_mouseDown) return;
            _mouseDown = false;
            _card.ReleaseMouseCapture();
            _card.Cursor = Cursors.Hand;

            if (_dragging)
            {
                _dragging = false;
                AnimateScale(1.0, 120);
                SavePosition();
            }
            else
            {
                AnimateScale(1.035, 120);
                _ = TriggerManualSendAsync();
            }
            e.Handled = true;
        }

        private void OnCardRightClick(object sender, MouseButtonEventArgs e)
        {
            e.Handled = true;
            if (_dragging) return;
            ContextMenu menu = BuildContextMenu();
            menu.PlacementTarget = _card;
            menu.Placement = PlacementMode.MousePoint;
            menu.IsOpen = true;
        }

        private void OnCardWheel(object sender, MouseWheelEventArgs e)
        {
            e.Handled = true;
            int step = e.Delta > 0 ? 8 : -8;
            int newSize = Math.Max(56, Math.Min(320, _config.Size + step));
            if (newSize == _config.Size) return;

            double cx = Left + Width / 2.0;
            double cy = Top + Height / 2.0;
            _config.Size = newSize;
            ApplyAppearance();
            Left = cx - Width / 2.0;
            Top = cy - Height / 2.0;
            SavePosition();
        }

        private void AnimateScale(double to, int milliseconds)
        {
            DoubleAnimation anim = new DoubleAnimation(to, TimeSpan.FromMilliseconds(Math.Max(1, milliseconds)));
            anim.EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut };
            _cardScale.BeginAnimation(ScaleTransform.ScaleXProperty, anim);
            _cardScale.BeginAnimation(ScaleTransform.ScaleYProperty, anim.Clone());
        }

        private void PulseCard()
        {
            DoubleAnimationUsingKeyFrames anim = new DoubleAnimationUsingKeyFrames();
            anim.Duration = TimeSpan.FromMilliseconds(300);
            anim.KeyFrames.Add(new EasingDoubleKeyFrame(1.0, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(0))));
            anim.KeyFrames.Add(new EasingDoubleKeyFrame(1.10, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(120))));
            anim.KeyFrames.Add(new EasingDoubleKeyFrame(1.0, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(300))));
            _cardScale.BeginAnimation(ScaleTransform.ScaleXProperty, anim);
            _cardScale.BeginAnimation(ScaleTransform.ScaleYProperty, anim.Clone());
        }

        // ---------- 右键菜单 ----------

        private MenuItem MakeItem(string header, Action action)
        {
            MenuItem item = new MenuItem();
            item.Header = header;
            item.Click += delegate
            {
                try { action(); }
                catch { }
            };
            return item;
        }

        private ContextMenu BuildContextMenu()
        {
            ContextMenu menu = new ContextMenu();

            menu.Items.Add(MakeItem("发送「" + ShortText(_config.Text, 10) + "」  (左键)", delegate
            {
                _ = TriggerManualSendAsync();
            }));

            menu.Items.Add(new Separator());

            MenuItem autoItem = new MenuItem();
            autoItem.Header = "任务结束时自动发送";
            autoItem.IsCheckable = true;
            autoItem.IsChecked = _config.AutoSend;
            autoItem.Click += delegate { ToggleAutoSend(); };
            menu.Items.Add(autoItem);

            menu.Items.Add(MakeItem("自动发送设置…", OpenSettings));

            menu.Items.Add(new Separator());

            menu.Items.Add(MakeItem("更换图片…", delegate { PickImage(null); }));
            menu.Items.Add(MakeItem("恢复默认外观", RestoreDefaultImage));

            MenuItem sizeMenu = new MenuItem();
            sizeMenu.Header = "按钮大小";
            int[] sizes = new int[] { 72, 110, 150, 200 };
            foreach (int s in sizes)
            {
                int captured = s;
                MenuItem si = new MenuItem();
                si.Header = captured + " px" + (Math.Abs(_config.Size - captured) <= 3 ? "  ✓" : "");
                si.Click += delegate { SetSize(captured); };
                sizeMenu.Items.Add(si);
            }
            menu.Items.Add(sizeMenu);

            menu.Items.Add(new Separator());

            MenuItem topItem = new MenuItem();
            topItem.Header = "置顶显示（总在最上层）";
            topItem.IsCheckable = true;
            topItem.IsChecked = _config.Mode == "topmost";
            topItem.Click += delegate { SetMode("topmost"); };
            menu.Items.Add(topItem);

            MenuItem deskItem = new MenuItem();
            deskItem.Header = "桌面模式（贴底，不遮挡窗口）";
            deskItem.IsCheckable = true;
            deskItem.IsChecked = _config.Mode == "desktop";
            deskItem.Click += delegate { SetMode("desktop"); };
            menu.Items.Add(deskItem);

            MenuItem startItem = new MenuItem();
            startItem.Header = "开机自启";
            startItem.IsCheckable = true;
            startItem.IsChecked = IsAutoStartEnabled();
            startItem.Click += delegate { ToggleAutoStart(); };
            menu.Items.Add(startItem);

            menu.Items.Add(new Separator());

            menu.Items.Add(MakeItem("移回桌面右下角", ResetPosition));
            menu.Items.Add(MakeItem("退出", ExitApp));

            return menu;
        }

        private void ToggleAutoSend()
        {
            _config.AutoSend = !_config.AutoSend;
            if (!_config.AutoSend) _sendEpoch++;
            SaveConfig();
            if (_watcher != null) _watcher.ResetForConfigChange();
            if (!_config.AutoSend) UpdateStatus(WatchStatus.Off);
            UpdateTooltip();
            ShowToast(_config.AutoSend ? "自动发送：已开启" : "自动发送：已关闭");
        }

        private void SetMode(string mode)
        {
            _config.Mode = mode == "desktop" ? "desktop" : "topmost";
            ApplyMode();
            SaveConfig();
            UpdateTooltip();
            ShowToast(_config.Mode == "topmost" ? "已切换到置顶显示" : "已切换到桌面模式");
        }

        private void SetSize(int size)
        {
            _config.Size = Math.Max(56, Math.Min(320, size));
            double cx = Left + Width / 2.0;
            double cy = Top + Height / 2.0;
            ApplyAppearance();
            Left = cx - Width / 2.0;
            Top = cy - Height / 2.0;
            SavePosition();
        }

        // ---------- 图片 ----------

        public static BitmapImage LoadBitmap(string path, int decodeWidth)
        {
            BitmapImage bmp = new BitmapImage();
            bmp.BeginInit();
            bmp.CacheOption = BitmapCacheOption.OnLoad;
            bmp.CreateOptions = BitmapCreateOptions.IgnoreImageCache;
            bmp.UriSource = new Uri(path, UriKind.Absolute);
            if (decodeWidth > 0) bmp.DecodePixelWidth = decodeWidth;
            bmp.EndInit();
            bmp.Freeze();
            return bmp;
        }

        public void PickImage(Window dialogOwner)
        {
            OpenFileDialog dlg = new OpenFileDialog();
            dlg.Title = "选择按钮图片";
            dlg.Filter = "图片文件|*.png;*.jpg;*.jpeg;*.bmp;*.gif;*.ico|所有文件|*.*";
            dlg.CheckFileExists = true;
            bool ok = dialogOwner != null ? dlg.ShowDialog(dialogOwner) == true : dlg.ShowDialog(this) == true;
            if (!ok) return;

            try
            {
                // 先验证图片能正常解码
                LoadBitmap(dlg.FileName, 512);

                Directory.CreateDirectory(AppConfig.AppDataDir);
                string ext = IOPath.GetExtension(dlg.FileName);
                if (string.IsNullOrEmpty(ext)) ext = ".png";
                ext = ext.ToLowerInvariant();
                string dest = IOPath.Combine(AppConfig.AppDataDir, "button_custom" + ext);

                try
                {
                    foreach (string old in Directory.GetFiles(AppConfig.AppDataDir, "button_custom.*"))
                    {
                        if (!string.Equals(old, dest, StringComparison.OrdinalIgnoreCase))
                        {
                            try { File.Delete(old); } catch { }
                        }
                    }
                }
                catch { }

                File.Copy(dlg.FileName, dest, true);
                _config.ImagePath = dest;
                SaveConfig();
                ApplyAppearance();
                UpdateTooltip();
                ShowToast("已更换按钮图片");
            }
            catch (Exception ex)
            {
                ShowToast("图片加载失败：" + ShortText(ex.Message, 16), 3200);
            }
        }

        public void RestoreDefaultImage()
        {
            _config.ImagePath = "";
            SaveConfig();
            ApplyAppearance();
            UpdateTooltip();
            ShowToast("已恢复默认外观");
        }

        // ---------- 状态显示 ----------

        private void OnWatcherStatus(WatchStatus status)
        {
            try
            {
                Dispatcher.BeginInvoke(new Action(delegate { UpdateStatus(status); }));
            }
            catch { }
        }

        private void UpdateStatus(WatchStatus status)
        {
            _status = status;
            Color color;
            switch (status)
            {
                case WatchStatus.Idle:
                    color = Color.FromRgb(0x22, 0xC5, 0x5E);
                    break;
                case WatchStatus.Busy:
                    color = Color.FromRgb(0xF5, 0x9E, 0x0B);
                    break;
                case WatchStatus.Sending:
                    color = Color.FromRgb(0x3B, 0x82, 0xF6);
                    break;
                case WatchStatus.NoWindow:
                    color = Color.FromRgb(0x64, 0x74, 0x8B);
                    break;
                case WatchStatus.Unavailable:
                    color = Color.FromRgb(0xEF, 0x44, 0x44);
                    break;
                case WatchStatus.Off:
                default:
                    color = Color.FromRgb(0x9C, 0xA3, 0xAF);
                    break;
            }
            _statusDot.Fill = new SolidColorBrush(color);

            if (status == WatchStatus.Busy || status == WatchStatus.Sending)
            {
                DoubleAnimation anim = new DoubleAnimation(1.0, 0.35, TimeSpan.FromMilliseconds(650));
                anim.AutoReverse = true;
                anim.RepeatBehavior = RepeatBehavior.Forever;
                _statusDot.BeginAnimation(OpacityProperty, anim);
            }
            else
            {
                _statusDot.BeginAnimation(OpacityProperty, null);
                _statusDot.Opacity = 1.0;
            }
            UpdateTooltip();
        }

        private string StatusText(WatchStatus status)
        {
            switch (status)
            {
                case WatchStatus.Idle:
                    return "自动发送：待命中（Codex 空闲）";
                case WatchStatus.Busy:
                    return "自动发送：Codex 正在执行任务";
                case WatchStatus.Sending:
                    return "正在发送…";
                case WatchStatus.NoWindow:
                    return "自动发送：未找到 Codex 窗口";
                case WatchStatus.Unavailable:
                    return "自动发送：读不到 Codex 状态（仅支持桌面版窗口）";
                case WatchStatus.Off:
                default:
                    return "自动发送：已关闭";
            }
        }

        private void UpdateTooltip()
        {
            string tip = "左键：发送「" + _config.Text + "」\n"
                       + "右键：菜单 · 拖动：移动 · 滚轮：缩放\n"
                       + StatusText(_status);
            _card.ToolTip = tip;
            _statusDot.ToolTip = StatusText(_status);
        }

        private void ShowToast(string text, int milliseconds = 1800)
        {
            if (string.IsNullOrEmpty(text)) return;
            _toastText.Text = text;
            _toast.Visibility = Visibility.Visible;
            _toastTimer.Stop();
            _toastTimer.Interval = TimeSpan.FromMilliseconds(Math.Max(800, milliseconds));
            _toastTimer.Start();
        }

        // ---------- 发送流程 ----------

        private void OnCompletionDetected(string source)
        {
            // 该事件来自后台监视线程，必须切回 UI 线程再操作界面与发送
            if (!Dispatcher.CheckAccess())
            {
                try { Dispatcher.BeginInvoke(new Action<string>(OnCompletionDetected), source); } catch { }
                return;
            }
            _ = HandleCompletionDetectedAsync();
        }

        private async System.Threading.Tasks.Task HandleCompletionDetectedAsync()
        {
            if (_sending || _autoScheduled) return;
            if (!_config.AutoSend) return;

            if (_config.MaxAutoSends > 0 && _watcher.AutoStreak >= _config.MaxAutoSends)
            {
                _config.AutoSend = false;
                SaveConfig();
                UpdateStatus(WatchStatus.Off);
                ShowToast("已连续自动发送 " + _config.MaxAutoSends + " 次，自动发送已暂停", 3600);
                return;
            }

            _autoScheduled = true;
            int epoch = _sendEpoch;
            int delay = Math.Max(300, _config.AutoSendDelayMs);
            ShowToast("检测到任务结束，" + FormatSeconds(delay) + " 秒后自动发送", 5000);
            try
            {
                await System.Threading.Tasks.Task.Delay(delay);
                if (!_config.AutoSend || _sending || epoch != _sendEpoch) return;
                await PerformSendAsync(true);
            }
            catch { }
            finally
            {
                _autoScheduled = false;
            }
        }

        public async System.Threading.Tasks.Task TriggerManualSendAsync()
        {
            if (_sending) return;
            _sendEpoch++;
            _watcher.NotifyManualSend();
            await PerformSendAsync(false);
        }

        private async System.Threading.Tasks.Task PerformSendAsync(bool isAuto)
        {
            if (_sending) return;
            _sending = true;
            _sendEpoch++;
            _watcher.NotifySendingStarted();
            ShowToast(isAuto ? "正在自动发送…" : "正在发送…", 5000);

            SendOutcome outcome = SendOutcome.Failed;
            try
            {
                outcome = await CodexAutomation.SendTextAsync(_config.Text, _config, delegate(string msg) { ShowToast(msg, 5000); });
            }
            catch
            {
                outcome = SendOutcome.Failed;
            }

            _watcher.NotifySendingEnded();
            _sending = false;

            if (outcome == SendOutcome.Success)
            {
                if (isAuto) _watcher.IncrementAutoStreak();
                ShowToast((isAuto ? "已自动发送「" : "已发送「") + ShortText(_config.Text, 10) + "」", 2200);
                PulseCard();
            }
            else
            {
                ShowToast(OutcomeMessage(outcome), 3200);
                if (outcome == SendOutcome.NoWindow || outcome == SendOutcome.LaunchFailed)
                {
                    UpdateStatus(WatchStatus.NoWindow);
                }
            }
        }

        private static string OutcomeMessage(SendOutcome outcome)
        {
            switch (outcome)
            {
                case SendOutcome.NoWindow:
                    return "未找到 Codex 窗口，请先打开 Codex";
                case SendOutcome.LaunchFailed:
                    return "启动 Codex 失败，请手动打开 Codex";
                case SendOutcome.Failed:
                    return "发送失败（窗口未激活或被占用），请重试";
                default:
                    return "";
            }
        }

        // ---------- 托盘与设置 ----------

        private void InitTray()
        {
            SD.Icon icon = null;
            try
            {
                string exe = Environment.ProcessPath;
                if (!string.IsNullOrEmpty(exe)) icon = SD.Icon.ExtractAssociatedIcon(exe);
            }
            catch { }
            if (icon == null) icon = SD.SystemIcons.Application;

            _tray = new WF.NotifyIcon();
            _tray.Icon = icon;
            _tray.Text = "Codex 继续按钮";
            _tray.Visible = true;

            WF.ContextMenuStrip menu = new WF.ContextMenuStrip();
            menu.Opening += delegate { FillTrayMenu(menu); };
            _tray.ContextMenuStrip = menu;
            _tray.DoubleClick += delegate
            {
                Dispatcher.BeginInvoke(new Action(delegate { OpenSettings(); }));
            };
        }

        private void FillTrayMenu(WF.ContextMenuStrip menu)
        {
            menu.Items.Clear();

            menu.Items.Add("发送「" + ShortText(_config.Text, 10) + "」", null, delegate
            {
                Dispatcher.BeginInvoke(new Action(delegate { _ = TriggerManualSendAsync(); }));
            });

            WF.ToolStripMenuItem autoItem = new WF.ToolStripMenuItem("任务结束时自动发送");
            autoItem.Checked = _config.AutoSend;
            autoItem.Click += delegate
            {
                Dispatcher.BeginInvoke(new Action(delegate { ToggleAutoSend(); }));
            };
            menu.Items.Add(autoItem);

            menu.Items.Add("自动发送设置…", null, delegate
            {
                Dispatcher.BeginInvoke(new Action(delegate { OpenSettings(); }));
            });
            menu.Items.Add(new WF.ToolStripSeparator());

            WF.ToolStripMenuItem topItem = new WF.ToolStripMenuItem("置顶显示");
            topItem.Checked = _config.Mode == "topmost";
            topItem.Click += delegate
            {
                Dispatcher.BeginInvoke(new Action(delegate { SetMode("topmost"); }));
            };
            menu.Items.Add(topItem);

            WF.ToolStripMenuItem deskItem = new WF.ToolStripMenuItem("桌面模式");
            deskItem.Checked = _config.Mode == "desktop";
            deskItem.Click += delegate
            {
                Dispatcher.BeginInvoke(new Action(delegate { SetMode("desktop"); }));
            };
            menu.Items.Add(deskItem);

            menu.Items.Add(new WF.ToolStripSeparator());
            menu.Items.Add("退出", null, delegate
            {
                Dispatcher.BeginInvoke(new Action(delegate { ExitApp(); }));
            });
        }

        private void OpenSettings()
        {
            if (_settingsOpen) return;
            _settingsOpen = true;
            try
            {
                SettingsWindow dlg = new SettingsWindow(this);
                dlg.ShowDialog();
            }
            catch (Exception ex)
            {
                ShowToast("打开设置失败：" + ShortText(ex.Message, 16), 3200);
            }
            finally
            {
                _settingsOpen = false;
            }
        }

        // ---------- 开机自启 ----------

        private static bool IsAutoStartEnabled()
        {
            try
            {
                using (RegistryKey key = Registry.CurrentUser.OpenSubKey(AutoStartKey, false))
                {
                    if (key == null) return false;
                    return key.GetValue(AutoStartName) != null;
                }
            }
            catch
            {
                return false;
            }
        }

        private void ToggleAutoStart()
        {
            bool enabled = IsAutoStartEnabled();
            try
            {
                using (RegistryKey key = Registry.CurrentUser.CreateSubKey(AutoStartKey))
                {
                    if (key == null) return;
                    if (enabled)
                    {
                        key.DeleteValue(AutoStartName, false);
                    }
                    else
                    {
                        string exe = Environment.ProcessPath;
                        if (!string.IsNullOrEmpty(exe)) key.SetValue(AutoStartName, "\"" + exe + "\"");
                    }
                }
                ShowToast(enabled ? "已关闭开机自启" : "已开启开机自启");
            }
            catch (Exception ex)
            {
                ShowToast("设置开机自启失败：" + ShortText(ex.Message, 12), 3200);
            }
        }

        private void ExitApp()
        {
            Close();
        }

        protected override void OnClosing(System.ComponentModel.CancelEventArgs e)
        {
            try
            {
                _config.Left = Left;
                _config.Top = Top;
                _config.Save();
            }
            catch { }
            try { if (_watcher != null) _watcher.Dispose(); } catch { }
            try
            {
                if (_tray != null)
                {
                    _tray.Visible = false;
                    _tray.Dispose();
                    _tray = null;
                }
            }
            catch { }
            base.OnClosing(e);
        }

        // ---------- 小工具 ----------

        private static string ShortText(string s, int max)
        {
            if (string.IsNullOrEmpty(s)) return "";
            s = s.Replace("\r", " ").Replace("\n", " ").Trim();
            if (s.Length <= max) return s;
            if (max <= 1) return "…";
            return s.Substring(0, max - 1) + "…";
        }

        private static string FormatSeconds(int milliseconds)
        {
            return (milliseconds / 1000.0).ToString("0.#");
        }
    }
}