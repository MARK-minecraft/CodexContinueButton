using System;
using System.IO;
using System.Text.Json;

namespace CodexContinueButton
{
    /// <summary>
    /// 保存在 %APPDATA%\CodexContinueButton\config.json 的配置。
    /// </summary>
    public class AppConfig
    {
        public string Text { get; set; } = "继续";
        public string ImagePath { get; set; } = "";
        public int Size { get; set; } = 110;
        public double? Left { get; set; } = null;
        public double? Top { get; set; } = null;

        // topmost = 置顶显示；desktop = 桌面模式（贴底，不遮挡其他窗口）
        public string Mode { get; set; } = "topmost";

        public bool AutoSend { get; set; } = true;
        public int AutoSendDelayMs { get; set; } = 3000;
        // 0 表示不限制
        public int MaxAutoSends { get; set; } = 30;

        // auto = 优先 Codex 桌面版，其次标题含 codex 的终端；desktop = 仅桌面版；terminal = 仅终端
        public string TargetMode { get; set; } = "auto";
        public bool LaunchIfMissing { get; set; } = true;

        public static string AppDataDir
        {
            get
            {
                string appData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
                return Path.Combine(appData, "CodexContinueButton");
            }
        }

        public static string ConfigPath
        {
            get { return Path.Combine(AppDataDir, "config.json"); }
        }

        public static AppConfig Load()
        {
            try
            {
                if (File.Exists(ConfigPath))
                {
                    string json = File.ReadAllText(ConfigPath);
                    var opts = new JsonSerializerOptions
                    {
                        PropertyNameCaseInsensitive = true,
                        ReadCommentHandling = JsonCommentHandling.Skip,
                        AllowTrailingCommas = true
                    };
                    AppConfig cfg = JsonSerializer.Deserialize<AppConfig>(json, opts);
                    if (cfg != null)
                    {
                        cfg.Normalize();
                        return cfg;
                    }
                }
            }
            catch
            {
                // 配置损坏时使用默认配置
            }
            return new AppConfig();
        }

        public void Save()
        {
            try
            {
                Normalize();
                Directory.CreateDirectory(AppDataDir);
                string json = JsonSerializer.Serialize(this, new JsonSerializerOptions { WriteIndented = true });
                File.WriteAllText(ConfigPath, json);
            }
            catch
            {
                // 忽略写入失败，不影响主功能
            }
        }

        public void Normalize()
        {
            if (string.IsNullOrWhiteSpace(Text)) Text = "继续";
            Text = Text.Trim();

            if (Mode != "topmost" && Mode != "desktop") Mode = "topmost";
            if (TargetMode != "auto" && TargetMode != "desktop" && TargetMode != "terminal") TargetMode = "auto";

            if (Size < 56) Size = 56;
            if (Size > 320) Size = 320;

            if (AutoSendDelayMs < 300) AutoSendDelayMs = 300;
            if (AutoSendDelayMs > 120000) AutoSendDelayMs = 120000;

            if (MaxAutoSends < 0) MaxAutoSends = 0;
            if (MaxAutoSends > 999) MaxAutoSends = 999;
        }
    }
}