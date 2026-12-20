using System;
using System.Threading;
using System.Windows;

namespace CodexContinueButton
{
    public static class Program
    {
        [STAThread]
        public static void Main()
        {
            bool createdNew;
            using (Mutex mutex = new Mutex(true, "CodexContinueButton_SingleInstance_Mutex", out createdNew))
            {
                if (!createdNew)
                {
                    MessageBox.Show("Codex 继续按钮已经在运行。\n可以在桌面或右下角托盘里找到它。", "Codex 继续按钮",
                        MessageBoxButton.OK, MessageBoxImage.Information);
                    return;
                }

                Application app = new Application();
                app.ShutdownMode = ShutdownMode.OnMainWindowClose;
                app.DispatcherUnhandledException += delegate(object sender, System.Windows.Threading.DispatcherUnhandledExceptionEventArgs e)
                {
                    try
                    {
                        MessageBox.Show("发生错误：" + e.Exception.Message, "Codex 继续按钮", MessageBoxButton.OK, MessageBoxImage.Warning);
                    }
                    catch { }
                    e.Handled = true;
                };

                AppConfig config = AppConfig.Load();
                MainWindow window = new MainWindow(config);
                app.MainWindow = window;
                app.Run(window);
            }
        }
    }
}