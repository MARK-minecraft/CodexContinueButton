using System;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace CodexContinueButton
{
    public class SettingsWindow : Window
    {
        private readonly MainWindow _owner;

        private TextBox _textBox;
        private CheckBox _autoCheck;
        private TextBox _delayBox;
        private TextBox _maxBox;
        private ComboBox _targetBox;
        private CheckBox _launchCheck;

        private static readonly Brush LabelBrush = new SolidColorBrush(Color.FromRgb(0x1E, 0x29, 0x3B));
        private static readonly Brush HintBrush = new SolidColorBrush(Color.FromRgb(0x64, 0x74, 0x8B));
        private static readonly Brush BorderBrushSoft = new SolidColorBrush(Color.FromRgb(0xCB, 0xD5, 0xE1));

        public SettingsWindow(MainWindow owner)
        {
            _owner = owner;
            Title = "Codex 继续按钮 · 设置";
            Width = 470;
            SizeToContent = SizeToContent.Height;
            ResizeMode = ResizeMode.NoResize;
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
            Owner = owner;
            ShowInTaskbar = false;
            Background = new SolidColorBrush(Color.FromRgb(0xF4, 0xF7, 0xFB));
            FontFamily = new FontFamily("Microsoft YaHei UI, Segoe UI");
            FontSize = 13;

            BuildUi();
        }

        private void BuildUi()
        {
            Border root = new Border();
            root.Padding = new Thickness(22, 16, 22, 18);
            StackPanel panel = new StackPanel();
            root.Child = panel;

            // 发送文本
            panel.Children.Add(MakeLabel("要发送的文本"));
            _textBox = MakeTextBox(_owner.Config.Text);
            panel.Children.Add(_textBox);
            panel.Children.Add(MakeHint("点击按钮或自动发送时，会把这段文本发给 Codex，默认是“继续”。"));

            // 自动发送
            _autoCheck = new CheckBox();
            _autoCheck.Content = "任务结束时自动发送（检测到 Codex 从运行变为空闲后自动发送）";
            _autoCheck.IsChecked = _owner.Config.AutoSend;
            _autoCheck.Margin = new Thickness(0, 14, 0, 0);
            panel.Children.Add(_autoCheck);

            // 延迟
            StackPanel delayRow = new StackPanel();
            delayRow.Orientation = Orientation.Horizontal;
            delayRow.Margin = new Thickness(0, 10, 0, 0);
            TextBlock delayLabel = new TextBlock();
            delayLabel.Text = "任务结束后等待";
            delayLabel.VerticalAlignment = VerticalAlignment.Center;
            delayRow.Children.Add(delayLabel);
            _delayBox = MakeTextBox(((int)Math.Round(_owner.Config.AutoSendDelayMs / 100.0) / 10.0).ToString("0.#"));
            _delayBox.Width = 64;
            _delayBox.Margin = new Thickness(8, 0, 8, 0);
            delayRow.Children.Add(_delayBox);
            TextBlock delayUnit = new TextBlock();
            delayUnit.Text = "秒后再发送（0.2 – 120）";
            delayUnit.VerticalAlignment = VerticalAlignment.Center;
            delayRow.Children.Add(delayUnit);
            panel.Children.Add(delayRow);

            // 最大次数
            StackPanel maxRow = new StackPanel();
            maxRow.Orientation = Orientation.Horizontal;
            maxRow.Margin = new Thickness(0, 8, 0, 0);
            TextBlock maxLabel = new TextBlock();
            maxLabel.Text = "最多连续自动发送";
            maxLabel.VerticalAlignment = VerticalAlignment.Center;
            maxRow.Children.Add(maxLabel);
            _maxBox = MakeTextBox(_owner.Config.MaxAutoSends.ToString(CultureInfo.InvariantCulture));
            _maxBox.Width = 64;
            _maxBox.Margin = new Thickness(8, 0, 8, 0);
            maxRow.Children.Add(_maxBox);
            TextBlock maxUnit = new TextBlock();
            maxUnit.Text = "次（0 = 不限制，到达上限后自动关闭）";
            maxUnit.VerticalAlignment = VerticalAlignment.Center;
            maxRow.Children.Add(maxUnit);
            panel.Children.Add(maxRow);

            // 目标窗口
            panel.Children.Add(MakeLabel("发送到哪个窗口"));
            _targetBox = new ComboBox();
            _targetBox.Height = 32;
            _targetBox.Items.Add("自动（优先 Codex 桌面版，其次标题含 codex 的终端）");
            _targetBox.Items.Add("仅 Codex 桌面版窗口");
            _targetBox.Items.Add("仅终端窗口（Windows Terminal / cmd 等）");
            _targetBox.SelectedIndex = _owner.Config.TargetMode == "desktop" ? 1 : (_owner.Config.TargetMode == "terminal" ? 2 : 0);
            panel.Children.Add(_targetBox);
            panel.Children.Add(MakeHint("自动检测任务结束只支持 Codex 桌面版；终端里的 Codex 只能手动点击发送。"));

            // 启动
            _launchCheck = new CheckBox();
            _launchCheck.Content = "找不到窗口时，自动启动 Codex 桌面版并等待 20 秒";
            _launchCheck.IsChecked = _owner.Config.LaunchIfMissing;
            _launchCheck.Margin = new Thickness(0, 8, 0, 0);
            panel.Children.Add(_launchCheck);

            // 图片
            panel.Children.Add(MakeLabel("按钮图片"));
            StackPanel imageRow = new StackPanel();
            imageRow.Orientation = Orientation.Horizontal;
            Button pickBtn = MakeButton("更换图片…", false, delegate { _owner.PickImage(this); });
            Button resetBtn = MakeButton("恢复默认外观", false, delegate { _owner.RestoreDefaultImage(); });
            resetBtn.Margin = new Thickness(8, 0, 0, 0);
            imageRow.Children.Add(pickBtn);
            imageRow.Children.Add(resetBtn);
            panel.Children.Add(imageRow);
            panel.Children.Add(MakeHint("支持 PNG / JPG / BMP / GIF / ICO；也可以在主界面直接右键 → 更换图片，或滚动滚轮缩放。"));

            // 底部按钮
            StackPanel buttons = new StackPanel();
            buttons.Orientation = Orientation.Horizontal;
            buttons.HorizontalAlignment = HorizontalAlignment.Right;
            buttons.Margin = new Thickness(0, 18, 0, 0);

            Button cancelBtn = MakeButton("取消", false, delegate { Close(); });
            cancelBtn.IsCancel = true;
            Button saveBtn = MakeButton("保存", true, OnSave);
            saveBtn.IsDefault = true;
            saveBtn.Margin = new Thickness(8, 0, 0, 0);
            buttons.Children.Add(cancelBtn);
            buttons.Children.Add(saveBtn);
            panel.Children.Add(buttons);

            Content = root;
        }

        private void OnSave()
        {
            string text = (_textBox.Text ?? "").Trim();
            if (text.Length == 0) text = "继续";

            double delaySec;
            string delayText = (_delayBox.Text ?? "").Trim();
            bool delayOk = double.TryParse(delayText, NumberStyles.Float, CultureInfo.InvariantCulture, out delaySec);
            if (!delayOk) delayOk = double.TryParse(delayText, NumberStyles.Float, CultureInfo.CurrentCulture, out delaySec);
            if (!delayOk || delaySec < 0.2 || delaySec > 120)
            {
                Warn("等待时间请输入 0.2 到 120 之间的秒数，例如 3 或 2.5。");
                _delayBox.Focus();
                return;
            }

            int maxSends;
            string maxText = (_maxBox.Text ?? "").Trim();
            if (!int.TryParse(maxText, NumberStyles.Integer, CultureInfo.InvariantCulture, out maxSends) || maxSends < 0 || maxSends > 999)
            {
                Warn("最多连续自动发送次数请输入 0 到 999 的整数（0 表示不限制）。");
                _maxBox.Focus();
                return;
            }

            AppConfig cfg = _owner.Config;
            cfg.Text = text;
            cfg.AutoSend = _autoCheck.IsChecked == true;
            cfg.AutoSendDelayMs = (int)Math.Round(delaySec * 1000.0);
            cfg.MaxAutoSends = maxSends;
            cfg.TargetMode = _targetBox.SelectedIndex == 1 ? "desktop" : (_targetBox.SelectedIndex == 2 ? "terminal" : "auto");
            cfg.LaunchIfMissing = _launchCheck.IsChecked == true;

            _owner.ApplyExternalConfigChange();
            DialogResult = true;
            Close();
        }

        private void Warn(string message)
        {
            MessageBox.Show(this, message, "Codex 继续按钮", MessageBoxButton.OK, MessageBoxImage.Information);
        }

        private static TextBlock MakeLabel(string text)
        {
            TextBlock tb = new TextBlock();
            tb.Text = text;
            tb.FontWeight = FontWeights.SemiBold;
            tb.Foreground = LabelBrush;
            tb.Margin = new Thickness(0, 12, 0, 5);
            return tb;
        }

        private static TextBlock MakeHint(string text)
        {
            TextBlock tb = new TextBlock();
            tb.Text = text;
            tb.Foreground = HintBrush;
            tb.FontSize = 11.5;
            tb.TextWrapping = TextWrapping.Wrap;
            tb.Margin = new Thickness(0, 4, 0, 0);
            return tb;
        }

        private static TextBox MakeTextBox(string text)
        {
            TextBox tb = new TextBox();
            tb.Text = text ?? "";
            tb.Height = 32;
            tb.Padding = new Thickness(6, 4, 6, 4);
            tb.VerticalContentAlignment = VerticalAlignment.Center;
            tb.Background = Brushes.White;
            tb.BorderBrush = BorderBrushSoft;
            return tb;
        }

        private static Button MakeButton(string text, bool primary, Action action)
        {
            Button b = new Button();
            b.Content = text;
            b.MinWidth = 84;
            b.Height = 32;
            b.Padding = new Thickness(12, 0, 12, 0);
            if (primary)
            {
                b.Background = new SolidColorBrush(Color.FromRgb(0x25, 0x63, 0xEB));
                b.Foreground = Brushes.White;
                b.BorderBrush = new SolidColorBrush(Color.FromRgb(0x1D, 0x4E, 0xD8));
            }
            else
            {
                b.Background = Brushes.White;
                b.Foreground = LabelBrush;
                b.BorderBrush = BorderBrushSoft;
            }
            b.Click += delegate
            {
                try { action(); }
                catch { }
            };
            return b;
        }
    }
}