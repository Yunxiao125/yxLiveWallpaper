using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Threading;
using Microsoft.Win32;

namespace YxLiveWallpaper
{
    public static class Program
    {
        private const string MutexName = "Global\\yxLiveWallpaper_SingleInstance_Mutex";
        private const string EventName = "Global\\yxLiveWallpaper_Activate_Event";

        [STAThread]
        public static void Main(string[] args)
        {
            bool createdNew;
            using (var mutex = new Mutex(true, MutexName, out createdNew))
            {
                if (!createdNew)
                {
                    try
                    {
                        using (var ev = EventWaitHandle.OpenExisting(EventName)) ev.Set();
                    }
                    catch { }
                    return;
                }

                using (var activateEvent = new EventWaitHandle(false, EventResetMode.AutoReset, EventName))
                {
                    try
                    {
                        var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
                        var cfg = ConfigStore.Load();
                        var wall = new WallpaperManager();
                        var lockMgr = new LockManager(wall);
                        var music = new MusicManager();
                        var mainWin = new MainWindow(cfg, wall, lockMgr, music);

                        app.DispatcherUnhandledException += (s, e) =>
                        {
                            try { Directory.CreateDirectory(ConfigStore.DirPath); File.AppendAllText(Path.Combine(ConfigStore.DirPath, "error.log"), DateTime.Now + " " + e.Exception + "\n"); } catch { }
                            e.Handled = true;
                        };

                        Task.Run(() =>
                        {
                            while (true)
                            {
                                activateEvent.WaitOne();
                                app.Dispatcher.BeginInvoke(new Action(() => mainWin.ShowPanel()));
                            }
                        });

                        bool hidden = args.Any(a => string.Equals(a, "--hidden", StringComparison.OrdinalIgnoreCase));
                        if (!hidden) mainWin.Show();

                        if (cfg.WallActive && !string.IsNullOrEmpty(cfg.File)) wall.Start(cfg);
                        if (cfg.MusicOn && cfg.Musics.Count > 0) music.Apply(cfg);
                        if (cfg.ShowWeather && WeatherHelper.IsStale(cfg)) WeatherHelper.FetchAsync(cfg);

                        var startupTrim = new DispatcherTimer { Interval = TimeSpan.FromSeconds(4.5) };
                        startupTrim.Tick += (s, e) =>
                        {
                            startupTrim.Stop();
                            Win32.TrimProcessMemory();
                        };
                        startupTrim.Start();

                        SystemEvents.DisplaySettingsChanged += (s, e) =>
                        {
                            app.Dispatcher.BeginInvoke(new Action(() =>
                            {
                                if (cfg.WallActive && !lockMgr.IsLocked) wall.Start(cfg);
                            }));
                        };
                        SystemEvents.SessionSwitch += (s, e) =>
                        {
                            if (e.Reason == SessionSwitchReason.SessionUnlock || e.Reason == SessionSwitchReason.SessionLogon)
                            {
                                app.Dispatcher.BeginInvoke(new Action(() =>
                                {
                                    if (cfg.WallActive && !lockMgr.IsLocked) wall.Start(cfg);
                                }));
                            }
                        };
                        SystemEvents.PowerModeChanged += (s, e) =>
                        {
                            if (e.Mode == PowerModes.Resume)
                            {
                                app.Dispatcher.BeginInvoke(new Action(() =>
                                {
                                    if (cfg.WallActive && !lockMgr.IsLocked) wall.Start(cfg);
                                }));
                            }
                        };

                        var idleTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(5) };
                        idleTimer.Tick += (s, e) =>
                        {
                            if (cfg.AutoLockMin <= 0 || !lockMgr.CanAutoTrigger || string.IsNullOrEmpty(cfg.EffectiveLockFile)) return;
                            if (Win32.GetIdleSeconds() >= (uint)(cfg.AutoLockMin * 60)) lockMgr.Show(cfg);
                        };
                        idleTimer.Start();

                        app.Run();
                    }
                    catch (Exception ex)
                    {
                        try { Directory.CreateDirectory(ConfigStore.DirPath); File.AppendAllText(Path.Combine(ConfigStore.DirPath, "error.log"), DateTime.Now + " FATAL " + ex + "\n"); } catch { }
                        MessageBox.Show("启动失败: " + ex.Message, "yxLiveWallpaper");
                    }
                }
            }
        }
    }
}
