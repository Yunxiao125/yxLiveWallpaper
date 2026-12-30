using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using System.Windows.Threading;
using Forms = System.Windows.Forms;

namespace YxLiveWallpaper
{
    public class MainWindow : Window
    {
        public const string AppVersion = "3.6.4";
        private readonly AppConfig _cfg;
        private readonly WallpaperManager _wall;
        private readonly LockManager _lock;
        private readonly MusicManager _music;
        private readonly Forms.NotifyIcon _tray;

        private readonly Button _tabMods = new Button();
        private readonly Button _tabLook = new Button();
        private readonly Grid _pageMods = new Grid();
        private readonly Grid _pageLook = new Grid();
        private readonly TextBlock _toast = new TextBlock();
        private readonly DispatcherTimer _toastTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(2.8) };

        private readonly TextBlock _pathText = new TextBlock();
        private readonly PreviewSlot _preview;
        private readonly ComboBox _fitBox = new ComboBox();
        private readonly CheckBox _mutedCheck = new CheckBox();
        private readonly Slider _volSlider = new Slider();
        private readonly CheckBox _autoStartCheck = new CheckBox();
        private Button _pickWallBtn;
        private readonly CheckBox _wallAutoConvCheck = new CheckBox();
        private readonly ComboBox _convertFmtBox = new ComboBox();
        private Button _convertCurBtn;
        private readonly TextBlock _convertStatText = new TextBlock();
        private readonly Slider _scrimSlider = new Slider();
        private readonly TextBlock _scrimValText = new TextBlock();
        private readonly List<Button> _scrimBtns = new List<Button>();

        private sealed class SlideshowUiControls
        {
            public Button ToggleBtn;
            public readonly ComboBox EffectBox = new ComboBox();
            public readonly List<Button> IntervalBtns = new List<Button>();
            public readonly TextBox CustomSecBox = new TextBox();
            public readonly TextBlock CountText = new TextBlock();
            public readonly WrapPanel ThumbPanel = new WrapPanel();
        }
        private readonly SlideshowUiControls _wallSlideUi = new SlideshowUiControls();
        private readonly SlideshowUiControls _lockSlideUi = new SlideshowUiControls();

        private readonly TextBlock _lockPathText = new TextBlock();
        private readonly PreviewSlot _lockPreview;
        private Button _pickLockBtn;
        private readonly CheckBox _lockAutoConvCheck = new CheckBox();
        private readonly ComboBox _lockConvertFmtBox = new ComboBox();
        private Button _lockConvertCurBtn;
        private readonly TextBlock _lockConvertStatText = new TextBlock();
        private readonly ComboBox _lockFitBox = new ComboBox();
        private readonly CheckBox _lockMutedCheck = new CheckBox();
        private readonly Slider _lockVolSlider = new Slider();
        private readonly PasswordBox _pinBox = new PasswordBox();
        private readonly CheckBox _fpCheck = new CheckBox();
        private readonly TextBlock _fpStatText = new TextBlock();
        private readonly TextBlock _lockStat = new TextBlock();
        private readonly TextBox _customMinBox = new TextBox();
        private readonly List<Button> _autoLockBtns = new List<Button>();
        private readonly CheckBox _lunarCheck = new CheckBox();
        private readonly CheckBox _weatherCheck = new CheckBox();
        private readonly TextBox _cityBox = new TextBox();
        private readonly TextBlock _weatherPreview = new TextBlock();
        private readonly ComboBox _hotkeyBox = new ComboBox();
        private readonly TextBlock _hotkeyStat = new TextBlock();
        private readonly TextBox _lockNameBox = new TextBox();
        private readonly List<Button> _lockNameSizeBtns = new List<Button>();
        private readonly TextBlock _lockNameSizeText = new TextBlock();
        private readonly List<Button> _lockNameSpeedBtns = new List<Button>();
        private readonly TextBlock _lockNameSpeedText = new TextBlock();
        private readonly List<Button> _lockNamePosBtns = new List<Button>();
        private readonly TextBlock _lockNamePosText = new TextBlock();
        private readonly SpinName3DControl _lockNamePreview = new SpinName3DControl(0.65);
        private Button _nowLockBtn;
        private Button _trayVisBtn;
        private Forms.ToolStripMenuItem _trayLockItem;

        private Point _slideDragStart;
        private int _slideDragIdx = -1;
        private bool _slideDragIsLock;

        private IntPtr _kbHook = IntPtr.Zero;
        private Win32.LowLevelKeyboardProc _kbHookProc;
        private DateTime _lastHotkeyAt = DateTime.MinValue;

        private readonly Button _musicToggleBtn = new Button();
        private readonly ComboBox _musicModeBox = new ComboBox();
        private readonly Slider _musicVolSlider = new Slider();
        private readonly TextBlock _musicNowLabel = new TextBlock();
        private readonly StackPanel _musicListPanel = new StackPanel();
        private readonly StackPanel _historyPanel = new StackPanel();

        private readonly List<Button> _themeBtns = new List<Button>();
        private readonly List<Button> _fontBtns = new List<Button>();
        private readonly List<Button> _colorPresetBtns = new List<Button>();
        private readonly List<GlowTextControl> _glowLabels = new List<GlowTextControl>();
        private readonly List<GlowTextControl> _previewGlows = new List<GlowTextControl>();
        private readonly Image _brandImg = new Image();
        private readonly Image _logoPreviewImg = new Image();
        private readonly TextBlock _logoPathText = new TextBlock();
        private readonly Border _colorSwatch = new Border();
        private readonly TextBlock _colorStatText = new TextBlock();
        private bool _isQuitting;
        private bool _syncingUi;

        public MainWindow(AppConfig cfg, WallpaperManager wall, LockManager lockMgr, MusicManager music)
        {
            _cfg = cfg;
            _wall = wall;
            _lock = lockMgr;
            _music = music;

            Title = "yxLiveWallpaper v" + AppVersion;
            Width = 920;
            Height = 760;
            MinWidth = 680;
            MinHeight = 560;
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
            SetResourceReference(BackgroundProperty, "BgBaseBrush");
            SetResourceReference(ForegroundProperty, "TextBrush");
            SetResourceReference(FontFamilyProperty, "AppFont");

            ThemeManager.Apply(Resources, _cfg.Theme, _cfg.FontKey, _cfg.CustomTextColor);
            var previewBtnTpl = MakePillTemplate(8);
            _preview = new PreviewSlot(previewBtnTpl);
            _lockPreview = new PreviewSlot(previewBtnTpl);
            _preview.PreviewStarting += () => _lockPreview.StopPreview(trimMemory: false);
            _lockPreview.PreviewStarting += () => _preview.StopPreview(trimMemory: false);

            BuildUi();
            _tray = BuildTray();
            ApplyLogo(_cfg.CustomLogoPath);
            _lock.Locking += () => StopAllPreviews(false);
            _music.TrackChanged += () => Dispatcher.BeginInvoke(new Action(SyncMusicUi));
            SyncUiFromConfig();
            _toastTimer.Tick += (s, e) => { _toastTimer.Stop(); _toast.Text = ""; };

            var hwnd = new WindowInteropHelper(this).EnsureHandle();
            var src = HwndSource.FromHwnd(hwnd);
            if (src != null) src.AddHook(WndProc);
            RegisterLockHotkey();
            EnsureDesktopShortcutOnUpdate();

            Closing += (s, e) =>
            {
                if (!_isQuitting)
                {
                    e.Cancel = true;
                    StopAllPreviews(false);
                    Hide();
                    Win32.TrimProcessMemory();
                }
            };
            StateChanged += (s, e) =>
            {
                if (WindowState == WindowState.Minimized)
                {
                    StopAllPreviews(false);
                    Win32.TrimProcessMemory();
                }
            };
            IsVisibleChanged += (s, e) =>
            {
                if (!IsVisible)
                {
                    StopAllPreviews(false);
                    Win32.TrimProcessMemory();
                }
                else
                {
                    SyncLockNamePreview();
                }
            };
        }

        private IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
        {
            if (msg == Win32.WM_HOTKEY && wParam.ToInt32() == 1)
            {
                if (!_lock.IsLocked) _lock.Show(_cfg);
                handled = true;
            }
            return IntPtr.Zero;
        }

        private void EnsureDesktopShortcutOnUpdate()
        {
            if (!string.IsNullOrEmpty(Environment.GetEnvironmentVariable("YX_DATA_DIR"))) return;
            if (_cfg.ShortcutVersion == AppVersion) return;
            try
            {
                var asm = System.Reflection.Assembly.GetEntryAssembly();
                string exePath = asm != null ? asm.Location : null;
                if (string.IsNullOrEmpty(exePath) || !File.Exists(exePath)) return;
                string desktop = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
                if (string.IsNullOrEmpty(desktop) || !Directory.Exists(desktop)) return;
                string lnkPath = System.IO.Path.Combine(desktop, "yxLiveWallpaper.lnk");
                var shellType = Type.GetTypeFromProgID("WScript.Shell");
                if (shellType == null) return;
                object shell = Activator.CreateInstance(shellType);
                object lnk = shellType.InvokeMember("CreateShortcut", System.Reflection.BindingFlags.InvokeMethod, null, shell, new object[] { lnkPath });
                var lnkType = lnk.GetType();
                lnkType.InvokeMember("TargetPath", System.Reflection.BindingFlags.SetProperty, null, lnk, new object[] { exePath });
                lnkType.InvokeMember("WorkingDirectory", System.Reflection.BindingFlags.SetProperty, null, lnk, new object[] { System.IO.Path.GetDirectoryName(exePath) });
                lnkType.InvokeMember("IconLocation", System.Reflection.BindingFlags.SetProperty, null, lnk, new object[] { exePath + ",0" });
                lnkType.InvokeMember("Description", System.Reflection.BindingFlags.SetProperty, null, lnk, new object[] { "yxLiveWallpaper v" + AppVersion });
                lnkType.InvokeMember("Save", System.Reflection.BindingFlags.InvokeMethod, null, lnk, null);
                _cfg.ShortcutVersion = AppVersion;
                ConfigStore.Save(_cfg);
            }
            catch { }
        }

        public void QuitApp()
        {
            _isQuitting = true;
            UnregisterLockHotkey();
            _tray.Visible = false;
            _tray.Dispose();
            _wall.Stop();
            _lock.Hide(_cfg, false);
            _lockNamePreview.Stop();
            _preview.Dispose();
            _lockPreview.Dispose();
            Application.Current.Shutdown();
        }

        private void UnregisterLockHotkey()
        {
            try
            {
                var hwnd = new WindowInteropHelper(this).Handle;
                if (hwnd != IntPtr.Zero) Win32.UnregisterHotKey(hwnd, 1);
            }
            catch { }
            if (_kbHook != IntPtr.Zero)
            {
                try { Win32.UnhookWindowsHookEx(_kbHook); } catch { }
                _kbHook = IntPtr.Zero;
            }
        }

        private void ParseHotkey(string name, out uint mod, out uint vk, out bool needCtrl, out bool needAlt, out bool needShift)
        {
            needCtrl = false; needAlt = false; needShift = false;
            if (name == "Ctrl+Shift+L") { mod = Win32.MOD_CONTROL | Win32.MOD_SHIFT; vk = Win32.VK_L; needCtrl = true; needShift = true; }
            else if (name == "Alt+L") { mod = Win32.MOD_ALT; vk = Win32.VK_L; needAlt = true; }
            else if (name == "F9") { mod = 0; vk = Win32.VK_F9; }
            else if (name == "F10") { mod = 0; vk = Win32.VK_F10; }
            else { mod = Win32.MOD_CONTROL | Win32.MOD_ALT; vk = Win32.VK_L; needCtrl = true; needAlt = true; }
        }

        private void RegisterLockHotkey()
        {
            UnregisterLockHotkey();
            string hk = string.IsNullOrEmpty(_cfg.LockHotkey) ? "Ctrl+Alt+L" : _cfg.LockHotkey;
            uint mod, vk; bool needCtrl, needAlt, needShift;
            ParseHotkey(hk, out mod, out vk, out needCtrl, out needAlt, out needShift);

            var hwnd = new WindowInteropHelper(this).EnsureHandle();
            bool regOk = Win32.RegisterHotKey(hwnd, 1, mod | Win32.MOD_NOREPEAT, vk);
            if (regOk)
            {
                _hotkeyStat.Text = "系统热键已就绪 (" + hk + ")";
            }
            else
            {
                _kbHookProc = (nCode, wParam, lParam) =>
                {
                    if (nCode >= 0 && (wParam == (IntPtr)Win32.WM_KEYDOWN || wParam == (IntPtr)Win32.WM_SYSKEYDOWN))
                    {
                        uint code = (uint)System.Runtime.InteropServices.Marshal.ReadInt32(lParam);
                        if (code == vk)
                        {
                            bool c = (Win32.GetAsyncKeyState(0x11) & 0x8000) != 0;
                            bool a = (Win32.GetAsyncKeyState(0x12) & 0x8000) != 0;
                            bool sh = (Win32.GetAsyncKeyState(0x10) & 0x8000) != 0;
                            if (c == needCtrl && a == needAlt && sh == needShift && !_lock.IsLocked && (DateTime.UtcNow - _lastHotkeyAt).TotalMilliseconds > 350)
                            {
                                _lastHotkeyAt = DateTime.UtcNow;
                                Dispatcher.BeginInvoke(new Action(() => _lock.Show(_cfg)));
                                return (IntPtr)1;
                            }
                        }
                    }
                    return Win32.CallNextHookEx(_kbHook, nCode, wParam, lParam);
                };
                IntPtr hMod = IntPtr.Zero;
                try { hMod = Win32.GetModuleHandle(System.Diagnostics.Process.GetCurrentProcess().MainModule.ModuleName); } catch { }
                _kbHook = Win32.SetWindowsHookEx(Win32.WH_KEYBOARD_LL, _kbHookProc, hMod, 0);
                _hotkeyStat.Text = _kbHook != IntPtr.Zero
                    ? (hk + " 被其他软件占用，已自动启用底层接管")
                    : (hk + " 注册失败，请切换下方快捷键");
            }

            if (_nowLockBtn != null) _nowLockBtn.Content = "立即动态锁屏 (" + hk + ")";
            if (_trayLockItem != null) _trayLockItem.Text = "立即动态锁屏 (" + hk + ")";
        }

        private Forms.NotifyIcon BuildTray()
        {
            var menu = new Forms.ContextMenuStrip();
            menu.Items.Add("打开控制面板", null, (s, e) => ShowPanel());
            menu.Items.Add("启动壁纸", null, (s, e) => { _cfg.WallActive = true; ConfigStore.Save(_cfg); _wall.Start(_cfg); });
            menu.Items.Add("停止壁纸", null, (s, e) => { _cfg.WallActive = false; ConfigStore.Save(_cfg); _wall.Stop(); });
            _trayLockItem = new Forms.ToolStripMenuItem("立即动态锁屏 (" + _cfg.LockHotkey + ")", null, (s, e) => _lock.Show(_cfg));
            menu.Items.Add(_trayLockItem);
            menu.Items.Add(new Forms.ToolStripSeparator());
            menu.Items.Add("音乐：上一曲", null, (s, e) => _music.PlayPrev(_cfg));
            menu.Items.Add("音乐：下一曲", null, (s, e) => _music.PlayNext(_cfg));
            menu.Items.Add(new Forms.ToolStripSeparator());
            menu.Items.Add("隐藏托盘图标", null, (s, e) => SetTrayVisible(false));
            menu.Items.Add("退出", null, (s, e) => QuitApp());

            var ni = new Forms.NotifyIcon
            {
                Text = "yxLiveWallpaper v" + AppVersion,
                Visible = !_cfg.TrayHidden,
                ContextMenuStrip = menu,
                Icon = System.Drawing.SystemIcons.Application,
            };
            ni.DoubleClick += (s, e) => ShowPanel();
            return ni;
        }

        private void SetTrayVisible(bool visible)
        {
            _cfg.TrayHidden = !visible;
            if (_tray != null) _tray.Visible = visible;
            ConfigStore.Save(_cfg);
            SyncTrayBtnUi();
            Tip(visible ? "已显示托盘图标" : "已隐藏托盘图标，双击桌面快捷方式可随时打开面板");
        }

        private void SyncTrayBtnUi()
        {
            if (_trayVisBtn == null) return;
            _trayVisBtn.Content = _cfg.TrayHidden ? "恢复托盘图标" : "隐藏托盘";
            UpdateChipVisual(_trayVisBtn, _cfg.TrayHidden);
        }

        public void ShowPanel()
        {
            if (!IsVisible) Show();
            if (WindowState == WindowState.Minimized) WindowState = WindowState.Normal;
            Activate();
            SyncLockNamePreview();
        }

        private void Tip(string text)
        {
            _toast.Text = text;
            _toastTimer.Stop();
            _toastTimer.Start();
        }

        private void BuildUi()
        {
            var outer = new DockPanel();

            // Sticky-style Top Bar
            var bar = new Border
            {
                Padding = new Thickness(20, 12, 20, 12),
                BorderThickness = new Thickness(0, 0, 0, 1),
            };
            bar.SetResourceReference(Border.BackgroundProperty, "BgBarBrush");
            bar.SetResourceReference(Border.BorderBrushProperty, "BorderBrush");
            DockPanel.SetDock(bar, Dock.Top);

            var barGrid = new Grid();
            barGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            barGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            barGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            var brand = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            _brandImg.Width = 34;
            _brandImg.Height = 34;
            _brandImg.Stretch = Stretch.UniformToFill;
            RenderOptions.SetBitmapScalingMode(_brandImg, BitmapScalingMode.HighQuality);
            brand.Children.Add(new Border
            {
                Width = 34,
                Height = 34,
                CornerRadius = new CornerRadius(8),
                ClipToBounds = true,
                Margin = new Thickness(0, 0, 10, 0),
                Child = _brandImg,
            });
            var brandTxt = new GlowTextControl("yxLiveWallpaper", 19, FontWeights.Bold, 0.78);
            brandTxt.VerticalAlignment = VerticalAlignment.Center;
            _glowLabels.Add(brandTxt);
            brand.Children.Add(brandTxt);
            var verTxt = new TextBlock
            {
                Text = "v" + AppVersion,
                FontSize = 12,
                Margin = new Thickness(8, 4, 0, 0),
                VerticalAlignment = VerticalAlignment.Center,
            };
            verTxt.SetResourceReference(TextBlock.ForegroundProperty, "MutedBrush");
            brand.Children.Add(verTxt);
            Grid.SetColumn(brand, 0);
            barGrid.Children.Add(brand);

            var tabs = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(18, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center };
            StyleTab(_tabMods, "模块", true);
            StyleTab(_tabLook, "外观", false);
            _tabMods.Click += (s, e) => SwitchPage(true);
            _tabLook.Click += (s, e) => SwitchPage(false);
            tabs.Children.Add(_tabMods);
            tabs.Children.Add(_tabLook);
            _trayVisBtn = MakeChip("隐藏托盘");
            _trayVisBtn.Padding = new Thickness(12, 5, 12, 5);
            _trayVisBtn.Margin = new Thickness(10, 0, 0, 0);
            _trayVisBtn.Click += (s, e) => SetTrayVisible(_cfg.TrayHidden);
            SyncTrayBtnUi();
            tabs.Children.Add(_trayVisBtn);
            Grid.SetColumn(tabs, 1);
            barGrid.Children.Add(tabs);

            _toast.VerticalAlignment = VerticalAlignment.Center;
            _toast.HorizontalAlignment = HorizontalAlignment.Right;
            _toast.FontSize = 13;
            _toast.SetResourceReference(TextBlock.ForegroundProperty, "AccentBrush");
            Grid.SetColumn(_toast, 2);
            barGrid.Children.Add(_toast);

            bar.Child = barGrid;
            outer.Children.Add(bar);

            // Scrollable Page Body
            var scroll = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Padding = new Thickness(20, 16, 20, 32) };
            var pageHost = new Grid { MaxWidth = 860, HorizontalAlignment = HorizontalAlignment.Stretch };
            BuildModsPage();
            BuildLookPage();
            _pageLook.Visibility = Visibility.Collapsed;
            pageHost.Children.Add(_pageMods);
            pageHost.Children.Add(_pageLook);
            scroll.Content = pageHost;
            outer.Children.Add(scroll);

            Content = outer;
        }

        private void StopAllPreviews(bool trim)
        {
            _preview.StopPreview(false);
            _lockPreview.StopPreview(false);
            _lockNamePreview.Stop();
            if (trim) Win32.TrimProcessMemory();
        }

        private void SwitchPage(bool showMods)
        {
            if (!showMods) StopAllPreviews(true);
            else SyncLockNamePreview();
            _pageMods.Visibility = showMods ? Visibility.Visible : Visibility.Collapsed;
            _pageLook.Visibility = showMods ? Visibility.Collapsed : Visibility.Visible;
            UpdateTabVisual(_tabMods, showMods);
            UpdateTabVisual(_tabLook, !showMods);
        }

        private void StyleTab(Button b, string text, bool active)
        {
            b.Content = text;
            b.Padding = new Thickness(18, 7, 18, 7);
            b.Margin = new Thickness(0, 0, 6, 0);
            b.FontSize = 14;
            b.Cursor = System.Windows.Input.Cursors.Hand;
            b.Template = MakePillTemplate(18);
            UpdateTabVisual(b, active);
        }

        private void UpdateTabVisual(Button b, bool active)
        {
            if (active)
            {
                b.SetResourceReference(Button.BackgroundProperty, "BtnBgBrush");
                b.SetResourceReference(Button.BorderBrushProperty, "BorderStrongBrush");
                b.SetResourceReference(Button.ForegroundProperty, "TextStrongBrush");
                b.FontWeight = FontWeights.SemiBold;
            }
            else
            {
                b.Background = Brushes.Transparent;
                b.BorderBrush = Brushes.Transparent;
                b.SetResourceReference(Button.ForegroundProperty, "MutedBrush");
                b.FontWeight = FontWeights.Normal;
            }
        }

        private void BuildModsPage()
        {
            ApplyControlStyles();
            var stack = new StackPanel();

            // 1. Desktop Wallpaper card (separate media + preview + controls)
            var wallPanel = new StackPanel();
            var wallTopBtns = new WrapPanel();
            _pickWallBtn = MakeBtn("选择壁纸 MP4 / 图片…", true);
            _pickWallBtn.Click += (s, e) => PickWallpaperMedia();
            var applyBtn = MakeBtn("应用为桌面壁纸", true);
            applyBtn.Click += (s, e) => ApplyWallpaper();
            _wallSlideUi.ToggleBtn = MakeBtn("🎞️ 壁纸放映", false);
            _wallSlideUi.ToggleBtn.Click += (s, e) => ToggleSlideshow(false);
            var stopBtn = MakeBtn("停止壁纸", false);
            stopBtn.Click += (s, e) => { _cfg.WallActive = false; ConfigStore.Save(_cfg); _wall.Stop(); Tip("已停止桌面壁纸"); };
            wallTopBtns.Children.Add(_pickWallBtn);
            wallTopBtns.Children.Add(applyBtn);
            wallTopBtns.Children.Add(_wallSlideUi.ToggleBtn);
            wallTopBtns.Children.Add(stopBtn);
            wallPanel.Children.Add(wallTopBtns);

            _pathText.FontSize = 12;
            _pathText.Margin = new Thickness(0, 6, 0, 8);
            _pathText.TextWrapping = TextWrapping.Wrap;
            _pathText.SetResourceReference(TextBlock.ForegroundProperty, "MutedBrush");
            wallPanel.Children.Add(_pathText);

            var prevBox = new Border
            {
                Height = 280,
                CornerRadius = new CornerRadius(10),
                BorderThickness = new Thickness(1),
                ClipToBounds = true,
                Child = _preview,
            };
            prevBox.SetResourceReference(Border.BorderBrushProperty, "BorderBrush");
            wallPanel.Children.Add(prevBox);

            var playRow = new WrapPanel { Margin = new Thickness(0, 12, 0, 0), VerticalAlignment = VerticalAlignment.Center };
            playRow.Children.Add(MakeLabel("壁纸填充 "));
            _fitBox.Width = 116;
            _fitBox.Items.Add(new ComboBoxItem { Content = "铺满裁剪", Tag = "cover" });
            _fitBox.Items.Add(new ComboBoxItem { Content = "完整显示", Tag = "contain" });
            _fitBox.Items.Add(new ComboBoxItem { Content = "拉伸", Tag = "fill" });
            _fitBox.Margin = new Thickness(0, 0, 16, 0);
            _fitBox.SelectionChanged += (s, e) =>
            {
                if (_syncingUi) return;
                _cfg.Fit = GetSelectedFit(_fitBox);
            };
            playRow.Children.Add(_fitBox);

            _mutedCheck.Content = "壁纸静音";
            _mutedCheck.VerticalAlignment = VerticalAlignment.Center;
            _mutedCheck.Margin = new Thickness(0, 0, 16, 0);
            playRow.Children.Add(_mutedCheck);

            playRow.Children.Add(MakeLabel("音量 "));
            _volSlider.Minimum = 0; _volSlider.Maximum = 1; _volSlider.Width = 120;
            _volSlider.VerticalAlignment = VerticalAlignment.Center;
            _volSlider.Margin = new Thickness(0, 0, 18, 0);
            playRow.Children.Add(_volSlider);

            _autoStartCheck.Content = "开机自启";
            _autoStartCheck.VerticalAlignment = VerticalAlignment.Center;
            _autoStartCheck.Checked += (s, e) => { if (!_syncingUi) { _cfg.Autostart = true; ConfigStore.Save(_cfg); ConfigStore.SetAutostart(true); } };
            _autoStartCheck.Unchecked += (s, e) => { if (!_syncingUi) { _cfg.Autostart = false; ConfigStore.Save(_cfg); ConfigStore.SetAutostart(false); } };
            playRow.Children.Add(_autoStartCheck);
            wallPanel.Children.Add(playRow);

            // Convert to original-quality WebM / HD GIF / WebP -> <exe目录>\wallpapers (directly on pick or manual)
            var convRow = new WrapPanel { Margin = new Thickness(0, 12, 0, 0), VerticalAlignment = VerticalAlignment.Center };
            _wallAutoConvCheck.Content = "选择视频后自动转码设为壁纸";
            _wallAutoConvCheck.VerticalAlignment = VerticalAlignment.Center;
            _wallAutoConvCheck.Margin = new Thickness(0, 0, 12, 0);
            _wallAutoConvCheck.Checked += (s, e) => { if (!_syncingUi) { _cfg.WallAutoConvert = true; ConfigStore.Save(_cfg); } };
            _wallAutoConvCheck.Unchecked += (s, e) => { if (!_syncingUi) { _cfg.WallAutoConvert = false; ConfigStore.Save(_cfg); } };
            convRow.Children.Add(_wallAutoConvCheck);

            convRow.Children.Add(MakeLabel("目标格式 "));
            InitConvertFormatBox(_convertFmtBox, fmt => { _cfg.VideoConvertFormat = fmt; ConfigStore.Save(_cfg); });
            convRow.Children.Add(_convertFmtBox);

            _convertCurBtn = MakeBtn("立即转码当前壁纸", false);
            _convertCurBtn.Click += (s, e) => ConvertCurrentMedia("wallpaper");
            convRow.Children.Add(_convertCurBtn);

            var openWpDirBtn = MakeBtn("📂 打开 wallpapers", false);
            openWpDirBtn.Click += (s, e) => OpenWallpapersFolder();
            convRow.Children.Add(openWpDirBtn);
            wallPanel.Children.Add(convRow);

            _convertStatText.FontSize = 12;
            _convertStatText.Margin = new Thickness(0, 4, 0, 0);
            _convertStatText.TextWrapping = TextWrapping.Wrap;
            _convertStatText.SetResourceReference(TextBlock.ForegroundProperty, "MutedBrush");
            wallPanel.Children.Add(_convertStatText);

            // Mask opacity (遮罩浓度, default 0%)
            var scrimRow = new WrapPanel { Margin = new Thickness(0, 10, 0, 0), VerticalAlignment = VerticalAlignment.Center };
            scrimRow.Children.Add(MakeLabel("遮罩浓度（越低壁纸越清晰） "));
            int[] scrimPresets = { 0, 20, 42, 65 };
            foreach (int sp in scrimPresets)
            {
                string label = sp == 0 ? "无遮罩 0%" : (sp + "%");
                var sb = MakeChip(label);
                int pct = sp;
                sb.Tag = pct;
                sb.Click += (s, e) => SetWallScrim(pct / 100.0, true);
                _scrimBtns.Add(sb);
                scrimRow.Children.Add(sb);
            }
            _scrimSlider.Minimum = 0; _scrimSlider.Maximum = 90; _scrimSlider.TickFrequency = 2; _scrimSlider.IsSnapToTickEnabled = true;
            _scrimSlider.Width = 135; _scrimSlider.VerticalAlignment = VerticalAlignment.Center;
            _scrimSlider.Margin = new Thickness(4, 0, 8, 0);
            _scrimSlider.ValueChanged += (s, e) =>
            {
                if (_syncingUi) return;
                SetWallScrim(_scrimSlider.Value / 100.0, false);
            };
            _scrimSlider.LostMouseCapture += (s, e) => { ConfigStore.Save(_cfg); };
            scrimRow.Children.Add(_scrimSlider);
            _scrimValText.FontSize = 12.5;
            _scrimValText.FontWeight = FontWeights.SemiBold;
            _scrimValText.VerticalAlignment = VerticalAlignment.Center;
            _scrimValText.SetResourceReference(TextBlock.ForegroundProperty, "AccentBrush");
            scrimRow.Children.Add(_scrimValText);
            wallPanel.Children.Add(scrimRow);

            wallPanel.Children.Add(BuildSlideshowSubPanel(false));

            wallPanel.Children.Add(MakeHint("勾选“选择视频后自动转码设为壁纸”可自动转存至同级 wallpapers 目录；点「🎞️ 壁纸放映」可上传多张图片按间隔与切入特效轮播；遮罩默认 0%。"));
            stack.Children.Add(MakeCard("桌面壁纸（独立媒体）", wallPanel));

            // 2. Dynamic Lock Screen card (separate media + preview + controls)
            var lockPanel = new StackPanel();
            var lockMediaBtns = new WrapPanel();
            _pickLockBtn = MakeBtn("选择锁屏 MP4 / 图片…", true);
            _pickLockBtn.Click += (s, e) => PickLockMedia();
            var copyWallBtn = MakeBtn("使用与壁纸相同媒体", false);
            copyWallBtn.Click += (s, e) => CopyWallpaperToLock();
            _lockSlideUi.ToggleBtn = MakeBtn("🎞️ 锁屏放映", false);
            _lockSlideUi.ToggleBtn.Click += (s, e) => ToggleSlideshow(true);
            lockMediaBtns.Children.Add(_pickLockBtn);
            lockMediaBtns.Children.Add(copyWallBtn);
            lockMediaBtns.Children.Add(_lockSlideUi.ToggleBtn);
            lockPanel.Children.Add(lockMediaBtns);

            lockPanel.Children.Add(BuildSlideshowSubPanel(true));

            var lockConvRow = new WrapPanel { Margin = new Thickness(0, 8, 0, 0), VerticalAlignment = VerticalAlignment.Center };
            _lockAutoConvCheck.Content = "选择视频后自动转码设为锁屏";
            _lockAutoConvCheck.VerticalAlignment = VerticalAlignment.Center;
            _lockAutoConvCheck.Margin = new Thickness(0, 0, 12, 0);
            _lockAutoConvCheck.Checked += (s, e) => { if (!_syncingUi) { _cfg.LockAutoConvert = true; ConfigStore.Save(_cfg); } };
            _lockAutoConvCheck.Unchecked += (s, e) => { if (!_syncingUi) { _cfg.LockAutoConvert = false; ConfigStore.Save(_cfg); } };
            lockConvRow.Children.Add(_lockAutoConvCheck);

            lockConvRow.Children.Add(MakeLabel("目标格式 "));
            InitConvertFormatBox(_lockConvertFmtBox, fmt => { _cfg.LockConvertFormat = fmt; ConfigStore.Save(_cfg); });
            lockConvRow.Children.Add(_lockConvertFmtBox);

            _lockConvertCurBtn = MakeBtn("立即转码当前锁屏", false);
            _lockConvertCurBtn.Click += (s, e) => ConvertCurrentMedia("lock");
            lockConvRow.Children.Add(_lockConvertCurBtn);

            var openLockWpDirBtn = MakeBtn("📂 打开 wallpapers", false);
            openLockWpDirBtn.Click += (s, e) => OpenWallpapersFolder();
            lockConvRow.Children.Add(openLockWpDirBtn);
            lockPanel.Children.Add(lockConvRow);

            _lockConvertStatText.FontSize = 12;
            _lockConvertStatText.Margin = new Thickness(0, 4, 0, 0);
            _lockConvertStatText.TextWrapping = TextWrapping.Wrap;
            _lockConvertStatText.SetResourceReference(TextBlock.ForegroundProperty, "MutedBrush");
            lockPanel.Children.Add(_lockConvertStatText);

            _lockPathText.FontSize = 12;
            _lockPathText.Margin = new Thickness(0, 6, 0, 8);
            _lockPathText.TextWrapping = TextWrapping.Wrap;
            _lockPathText.SetResourceReference(TextBlock.ForegroundProperty, "MutedBrush");
            lockPanel.Children.Add(_lockPathText);

            var lockPrevBox = new Border
            {
                Height = 220,
                CornerRadius = new CornerRadius(10),
                BorderThickness = new Thickness(1),
                ClipToBounds = true,
                Child = _lockPreview,
            };
            lockPrevBox.SetResourceReference(Border.BorderBrushProperty, "BorderBrush");
            lockPanel.Children.Add(lockPrevBox);

            var lockPlayRow = new WrapPanel { Margin = new Thickness(0, 12, 0, 8), VerticalAlignment = VerticalAlignment.Center };
            lockPlayRow.Children.Add(MakeLabel("锁屏填充 "));
            _lockFitBox.Width = 116;
            _lockFitBox.Items.Add(new ComboBoxItem { Content = "铺满裁剪", Tag = "cover" });
            _lockFitBox.Items.Add(new ComboBoxItem { Content = "完整显示", Tag = "contain" });
            _lockFitBox.Items.Add(new ComboBoxItem { Content = "拉伸", Tag = "fill" });
            _lockFitBox.Margin = new Thickness(0, 0, 16, 0);
            _lockFitBox.SelectionChanged += (s, e) =>
            {
                if (_syncingUi) return;
                _cfg.LockFit = GetSelectedFit(_lockFitBox);
            };
            lockPlayRow.Children.Add(_lockFitBox);

            _lockMutedCheck.Content = "锁屏静音";
            _lockMutedCheck.VerticalAlignment = VerticalAlignment.Center;
            _lockMutedCheck.Margin = new Thickness(0, 0, 16, 0);
            lockPlayRow.Children.Add(_lockMutedCheck);

            lockPlayRow.Children.Add(MakeLabel("锁屏音量 "));
            _lockVolSlider.Minimum = 0; _lockVolSlider.Maximum = 1; _lockVolSlider.Width = 120;
            _lockVolSlider.VerticalAlignment = VerticalAlignment.Center;
            lockPlayRow.Children.Add(_lockVolSlider);
            lockPanel.Children.Add(lockPlayRow);

            var pinRow = new WrapPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 4, 0, 0) };
            pinRow.Children.Add(MakeLabel("解锁 PIN（留空=任意键解锁，输对直接解锁） "));
            _pinBox.Width = 150;
            _pinBox.MaxLength = 16;
            _pinBox.SetResourceReference(PasswordBox.CaretBrushProperty, "AccentBrush");
            _pinBox.Padding = new Thickness(8, 5, 8, 5);
            _pinBox.Margin = new Thickness(0, 0, 14, 0);
            _pinBox.SetResourceReference(PasswordBox.BackgroundProperty, "Surface2Brush");
            _pinBox.SetResourceReference(PasswordBox.ForegroundProperty, "TextStrongBrush");
            _pinBox.SetResourceReference(PasswordBox.BorderBrushProperty, "BorderBrush");
            pinRow.Children.Add(_pinBox);
            _lockStat.FontSize = 13;
            _lockStat.SetResourceReference(TextBlock.ForegroundProperty, "AccentBrush");
            pinRow.Children.Add(_lockStat);
            lockPanel.Children.Add(pinRow);

            var fpRow = new WrapPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 8, 0, 4) };
            _fpCheck.Content = "启用指纹解锁";
            _fpCheck.Margin = new Thickness(0, 0, 10, 0);
            _fpCheck.Checked += (s, e) => { if (!_syncingUi) { _cfg.UseFingerprint = true; ConfigStore.Save(_cfg); RefreshFingerprintStatusAsync(); } };
            _fpCheck.Unchecked += (s, e) => { if (!_syncingUi) { _cfg.UseFingerprint = false; ConfigStore.Save(_cfg); } };
            fpRow.Children.Add(_fpCheck);
            var fpProbeBtn = MakeBtn("检测指纹", false);
            fpProbeBtn.Padding = new Thickness(10, 3, 10, 3);
            fpProbeBtn.FontSize = 12;
            fpProbeBtn.Margin = new Thickness(0, 0, 10, 0);
            fpProbeBtn.Click += (s, e) => RefreshFingerprintStatusAsync();
            fpRow.Children.Add(fpProbeBtn);
            _fpStatText.FontSize = 12.5;
            _fpStatText.VerticalAlignment = VerticalAlignment.Center;
            _fpStatText.SetResourceReference(TextBlock.ForegroundProperty, "MutedBrush");
            _fpStatText.Text = "正在检测指纹设备…";
            fpRow.Children.Add(_fpStatText);
            lockPanel.Children.Add(fpRow);
            RefreshFingerprintStatusAsync();

            lockPanel.Children.Add(MakeHint("自动跳转动态锁屏时间（无操作后自动进入；选“永久不跳”则仅手动触发）："));
            var timeRow = new WrapPanel { Margin = new Thickness(0, 8, 0, 0), VerticalAlignment = VerticalAlignment.Center };
            int[] presets = { 0, 1, 5, 15, 30, 60 };
            foreach (int m in presets)
            {
                var btn = MakeChip(m == 0 ? "永久不跳" : (m + " 分钟"));
                btn.Tag = m;
                btn.Click += (s, e) => SetAutoLockMinutes(m);
                _autoLockBtns.Add(btn);
                timeRow.Children.Add(btn);
            }
            timeRow.Children.Add(MakeLabel(" 自定义 "));
            _customMinBox.Width = 58;
            _customMinBox.SetResourceReference(TextBox.CaretBrushProperty, "AccentBrush");
            _customMinBox.Padding = new Thickness(6, 5, 6, 5);
            _customMinBox.SetResourceReference(TextBox.BackgroundProperty, "Surface2Brush");
            _customMinBox.SetResourceReference(TextBox.ForegroundProperty, "TextStrongBrush");
            _customMinBox.SetResourceReference(TextBox.BorderBrushProperty, "BorderBrush");
            _customMinBox.LostFocus += (s, e) => ApplyCustomMinutes();
            _customMinBox.KeyDown += (s, e) => { if (e.Key == System.Windows.Input.Key.Enter) ApplyCustomMinutes(); };
            timeRow.Children.Add(_customMinBox);
            timeRow.Children.Add(MakeLabel(" 分钟"));
            lockPanel.Children.Add(timeRow);

            var extraRow = new WrapPanel { Margin = new Thickness(0, 10, 0, 0), VerticalAlignment = VerticalAlignment.Center };
            _lunarCheck.Content = "显示农历日期";
            _lunarCheck.Margin = new Thickness(0, 0, 16, 0);
            _lunarCheck.Checked += (s, e) => { if (!_syncingUi) { _cfg.ShowLunar = true; ConfigStore.Save(_cfg); } };
            _lunarCheck.Unchecked += (s, e) => { if (!_syncingUi) { _cfg.ShowLunar = false; ConfigStore.Save(_cfg); } };
            extraRow.Children.Add(_lunarCheck);

            _weatherCheck.Content = "显示天气温度";
            _weatherCheck.Margin = new Thickness(0, 0, 14, 0);
            _weatherCheck.Checked += (s, e) => { if (!_syncingUi) { _cfg.ShowWeather = true; ConfigStore.Save(_cfg); RefreshWeatherNow(); } };
            _weatherCheck.Unchecked += (s, e) => { if (!_syncingUi) { _cfg.ShowWeather = false; ConfigStore.Save(_cfg); } };
            extraRow.Children.Add(_weatherCheck);

            extraRow.Children.Add(MakeLabel("城市 "));
            _cityBox.Width = 100;
            _cityBox.SetResourceReference(TextBox.CaretBrushProperty, "AccentBrush");
            _cityBox.Padding = new Thickness(6, 4, 6, 4);
            _cityBox.Margin = new Thickness(0, 0, 8, 0);
            _cityBox.ToolTip = "如 北京、Shanghai；留空自动按 IP 定位";
            _cityBox.SetResourceReference(TextBox.BackgroundProperty, "Surface2Brush");
            _cityBox.SetResourceReference(TextBox.ForegroundProperty, "TextStrongBrush");
            _cityBox.SetResourceReference(TextBox.BorderBrushProperty, "BorderBrush");
            _cityBox.KeyDown += (s, e) => { if (e.Key == System.Windows.Input.Key.Enter) { _cfg.WeatherCity = (_cityBox.Text ?? "").Trim(); ConfigStore.Save(_cfg); RefreshWeatherNow(); } };
            extraRow.Children.Add(_cityBox);

            var refWeatherBtn = MakeBtn("刷新天气", false);
            refWeatherBtn.Padding = new Thickness(10, 4, 10, 4);
            refWeatherBtn.Click += (s, e) => { _cfg.WeatherCity = (_cityBox.Text ?? "").Trim(); ConfigStore.Save(_cfg); RefreshWeatherNow(); };
            extraRow.Children.Add(refWeatherBtn);

            _weatherPreview.FontSize = 12.5;
            _weatherPreview.VerticalAlignment = VerticalAlignment.Center;
            _weatherPreview.SetResourceReference(TextBlock.ForegroundProperty, "MutedBrush");
            extraRow.Children.Add(_weatherPreview);
            lockPanel.Children.Add(extraRow);

            var hkRow = new WrapPanel { Margin = new Thickness(0, 8, 0, 0), VerticalAlignment = VerticalAlignment.Center };
            hkRow.Children.Add(MakeLabel("锁屏快捷键 "));
            _hotkeyBox.Width = 136;
            foreach (var k in new[] { "Ctrl+Alt+L", "Ctrl+Shift+L", "Alt+L", "F9", "F10" }) _hotkeyBox.Items.Add(k);
            _hotkeyBox.Margin = new Thickness(0, 0, 12, 0);
            _hotkeyBox.SelectionChanged += (s, e) =>
            {
                if (_syncingUi || _hotkeyBox.SelectedItem == null) return;
                _cfg.LockHotkey = (string)_hotkeyBox.SelectedItem;
                ConfigStore.Save(_cfg);
                RegisterLockHotkey();
                Tip("锁屏快捷键已切换为 " + _cfg.LockHotkey);
            };
            hkRow.Children.Add(_hotkeyBox);
            _hotkeyStat.FontSize = 12.5;
            _hotkeyStat.SetResourceReference(TextBlock.ForegroundProperty, "AccentBrush");
            hkRow.Children.Add(_hotkeyStat);
            lockPanel.Children.Add(hkRow);

            lockPanel.Children.Add(BuildLockName3DPanel());

            var lockActions = new WrapPanel { Margin = new Thickness(0, 12, 0, 0) };
            var setLockBtn = MakeBtn("设为动态锁屏", true);
            setLockBtn.Click += (s, e) => SaveLockConfig(true);
            _nowLockBtn = MakeBtn("立即动态锁屏 (Ctrl+Alt+L)", true);
            _nowLockBtn.Click += (s, e) => { SaveLockConfig(false); if (!_lock.Show(_cfg)) Tip("请先选择锁屏或壁纸媒体"); };
            var sysLockBtn = MakeBtn("同时设为系统锁屏图 (需管理员)", false);
            sysLockBtn.Click += (s, e) => SetSystemLock();
            var resetSysBtn = MakeBtn("恢复默认锁屏", false);
            resetSysBtn.Click += (s, e) => { string msg; SystemLockHelper.ResetStaticLock(out msg); MessageBox.Show(msg, "yxLiveWallpaper"); };
            lockActions.Children.Add(setLockBtn);
            lockActions.Children.Add(_nowLockBtn);
            lockActions.Children.Add(sysLockBtn);
            lockActions.Children.Add(resetSysBtn);
            lockPanel.Children.Add(lockActions);
            lockPanel.Children.Add(MakeHint("动态锁屏文字颜色与字体跟随“外观”主题，与桌面壁纸独立生效。"));
            stack.Children.Add(MakeCard("动态锁屏（独立媒体）", lockPanel));

            // 3. Background Music card
            var musicPanel = new StackPanel();
            var musicTop = new WrapPanel { VerticalAlignment = VerticalAlignment.Center };
            var addMusicBtn = MakeBtn("上传音乐…", true);
            addMusicBtn.Click += (s, e) => PickMusic();
            var addMusicDirBtn = MakeBtn("上传文件夹…", true);
            addMusicDirBtn.Click += (s, e) => PickMusicFolder();
            var prevMusicBtn = MakeBtn("上一曲", false);
            prevMusicBtn.Click += (s, e) => _music.PlayPrev(_cfg);
            _musicToggleBtn.Content = "播放";
            StyleBtn(_musicToggleBtn, false);
            _musicToggleBtn.Click += (s, e) => { _cfg.MusicOn = !_cfg.MusicOn; ConfigStore.Save(_cfg); _music.Apply(_cfg); SyncMusicUi(); };
            var nextMusicBtn = MakeBtn("下一曲", false);
            nextMusicBtn.Click += (s, e) => _music.PlayNext(_cfg);
            var clearMusicBtn = MakeBtn("清空列表", false);
            clearMusicBtn.Click += (s, e) => { _cfg.Musics.Clear(); _cfg.MusicOn = false; ConfigStore.Save(_cfg); _music.Apply(_cfg); SyncMusicUi(); Tip("已清空播放列表"); };
            musicTop.Children.Add(addMusicBtn);
            musicTop.Children.Add(addMusicDirBtn);
            musicTop.Children.Add(prevMusicBtn);
            musicTop.Children.Add(_musicToggleBtn);
            musicTop.Children.Add(nextMusicBtn);
            musicTop.Children.Add(clearMusicBtn);
            musicTop.Children.Add(MakeLabel("模式 "));
            _musicModeBox.Width = 104;
            _musicModeBox.Items.Add(new ComboBoxItem { Content = "列表循环", Tag = "list" });
            _musicModeBox.Items.Add(new ComboBoxItem { Content = "单曲循环", Tag = "single" });
            _musicModeBox.Items.Add(new ComboBoxItem { Content = "随机播放", Tag = "shuffle" });
            _musicModeBox.Margin = new Thickness(0, 0, 14, 0);
            _musicModeBox.SelectionChanged += (s, e) =>
            {
                if (_syncingUi) return;
                _cfg.MusicMode = GetSelectedFit(_musicModeBox, "list");
                ConfigStore.Save(_cfg);
                _music.Apply(_cfg);
            };
            musicTop.Children.Add(_musicModeBox);
            musicTop.Children.Add(MakeLabel("音量 "));
            _musicVolSlider.Minimum = 0; _musicVolSlider.Maximum = 1; _musicVolSlider.Width = 110;
            _musicVolSlider.VerticalAlignment = VerticalAlignment.Center;
            _musicVolSlider.ValueChanged += (s, e) => { if (!_syncingUi) { _cfg.MusicVolume = _musicVolSlider.Value; ConfigStore.Save(_cfg); _music.Apply(_cfg); } };
            musicTop.Children.Add(_musicVolSlider);
            musicPanel.Children.Add(musicTop);

            _musicNowLabel.FontSize = 13;
            _musicNowLabel.Margin = new Thickness(0, 8, 0, 4);
            _musicNowLabel.SetResourceReference(TextBlock.ForegroundProperty, "AccentBrush");
            musicPanel.Children.Add(_musicNowLabel);

            var musicScroll = new ScrollViewer { MaxHeight = 200, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Margin = new Thickness(0, 4, 0, 0) };
            musicScroll.Content = _musicListPanel;
            musicPanel.Children.Add(musicScroll);
            musicPanel.Children.Add(MakeHint("支持 mp3 / wav / m4a / wma / aac / flac / ogg；上传文件夹会递归扫描全部音频，双击或点击歌名可直接切换。"));
            stack.Children.Add(MakeCard("背景音乐（循环）", musicPanel));

            // 4. History card
            var histWrap = new StackPanel();
            histWrap.Children.Add(_historyPanel);
            var clearHistBtn = MakeBtn("清空历史", false);
            clearHistBtn.Margin = new Thickness(0, 10, 0, 0);
            clearHistBtn.Click += (s, e) => { _cfg.History.Clear(); ConfigStore.Save(_cfg); SyncHistoryUi(); Tip("已清空历史"); };
            histWrap.Children.Add(clearHistBtn);
            stack.Children.Add(MakeCard("设置历史", histWrap));

            _pageMods.Children.Add(stack);
        }

        private void BuildLookPage()
        {
            var lookStack = new StackPanel();

            // 1. 3 visual theme + font glow cards (matching user reference)
            var themeGrid = new Grid();
            themeGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            themeGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(12) });
            themeGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            themeGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(12) });
            themeGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            int colIdx = 0;
            foreach (var kv in ThemeManager.Palettes)
            {
                var pal = kv.Value;
                var cardInner = new StackPanel();

                var boxBg = new RadialGradientBrush(pal.CardCenter, pal.BgBase);
                boxBg.Freeze();
                var glowBox = new Border
                {
                    Height = 82,
                    CornerRadius = new CornerRadius(9),
                    Background = boxBg,
                    BorderThickness = new Thickness(1),
                    BorderBrush = new SolidColorBrush(pal.Border),
                    Padding = new Thickness(8),
                };
                var glowStack = new StackPanel { VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Center };
                var mainDemo = new GlowTextControl("能力越大，责任越大。", 18, FontWeights.Bold, 0.95);
                mainDemo.Tag = kv.Key;
                mainDemo.SetThemeAndFont(kv.Key, _cfg.FontKey);
                _previewGlows.Add(mainDemo);
                var subDemo = new GlowTextControl("12:00 · 农历 · 天气 -2°C", 11, FontWeights.SemiBold, 0.65);
                subDemo.Tag = kv.Key;
                subDemo.SetThemeAndFont(kv.Key, _cfg.FontKey);
                subDemo.Margin = new Thickness(0, 4, 0, 0);
                _previewGlows.Add(subDemo);
                glowStack.Children.Add(mainDemo);
                glowStack.Children.Add(subDemo);
                glowBox.Child = glowStack;
                cardInner.Children.Add(glowBox);

                var lbl = new TextBlock
                {
                    Text = pal.Name,
                    FontSize = 13,
                    FontWeight = FontWeights.SemiBold,
                    HorizontalAlignment = HorizontalAlignment.Center,
                    Margin = new Thickness(0, 8, 0, 0),
                };
                lbl.Foreground = new SolidColorBrush(pal.TitleCore);
                cardInner.Children.Add(lbl);

                var btn = new Button
                {
                    Content = cardInner,
                    Padding = new Thickness(8),
                    Cursor = System.Windows.Input.Cursors.Hand,
                    Tag = kv.Key,
                    Template = MakePillTemplate(12),
                };
                btn.Click += (s, e) =>
                {
                    _cfg.Theme = (string)((Button)s).Tag;
                    _cfg.CustomTextColor = "";
                    ConfigStore.Save(_cfg);
                    ThemeManager.Apply(Resources, _cfg.Theme, _cfg.FontKey, _cfg.CustomTextColor);
                    SyncAppearanceChips();
                };
                _themeBtns.Add(btn);
                Grid.SetColumn(btn, colIdx);
                themeGrid.Children.Add(btn);
                colIdx += 2;
            }
            lookStack.Children.Add(MakeCard("应用与动态锁屏字体配色", themeGrid));

            // 2. Font & Logo row
            var fontWrap = new WrapPanel();
            var fontNames = new[] { new[] { "brush", "狂舞毛笔" }, new[] { "magic", "魔法宋" }, new[] { "xiaowei", "小魏体" }, new[] { "song", "宋体" } };
            foreach (var pair in fontNames)
            {
                var btn = MakeChip(pair[1]);
                btn.Tag = pair[0];
                btn.Click += (s, e) =>
                {
                    _cfg.FontKey = (string)((Button)s).Tag;
                    ConfigStore.Save(_cfg);
                    ThemeManager.Apply(Resources, _cfg.Theme, _cfg.FontKey, _cfg.CustomTextColor);
                    SyncAppearanceChips();
                };
                _fontBtns.Add(btn);
                fontWrap.Children.Add(btn);
            }
            lookStack.Children.Add(MakeCard("应用界面字体", fontWrap));

            // 2.5 Global custom font color card
            var colorPanel = new StackPanel();
            var colorRow = new WrapPanel { VerticalAlignment = VerticalAlignment.Center };
            _colorSwatch.Width = 24;
            _colorSwatch.Height = 24;
            _colorSwatch.CornerRadius = new CornerRadius(6);
            _colorSwatch.BorderThickness = new Thickness(1);
            _colorSwatch.Margin = new Thickness(0, 0, 10, 0);
            _colorSwatch.SetResourceReference(Border.BorderBrushProperty, "BorderStrongBrush");
            colorRow.Children.Add(_colorSwatch);

            foreach (var kv in ThemeManager.Palettes)
            {
                var pItem = kv.Value;
                var sp = new StackPanel { Orientation = Orientation.Horizontal };
                sp.Children.Add(new Ellipse
                {
                    Width = 11,
                    Height = 11,
                    Fill = new SolidColorBrush(pItem.GlowCore),
                    Stroke = new SolidColorBrush(pItem.GlowStroke),
                    StrokeThickness = 1.6,
                    Margin = new Thickness(0, 0, 6, 0),
                    VerticalAlignment = VerticalAlignment.Center,
                });
                sp.Children.Add(new TextBlock { Text = pItem.Name, VerticalAlignment = VerticalAlignment.Center });
                var pb = MakeChip(sp);
                string presetKey = kv.Key;
                pb.Tag = presetKey;
                pb.Click += (s, e) => SetCustomTextColor(presetKey);
                _colorPresetBtns.Add(pb);
                colorRow.Children.Add(pb);
            }

            var pickColorBtn = MakeBtn("选择全部字体颜色…", true);
            pickColorBtn.Click += (s, e) => PickCustomTextColor();
            var resetColorBtn = MakeBtn("恢复跟随主题", false);
            resetColorBtn.Click += (s, e) => SetCustomTextColor("");
            colorRow.Children.Add(pickColorBtn);
            colorRow.Children.Add(resetColorBtn);

            var quickRow = new WrapPanel { Margin = new Thickness(0, 6, 0, 0), VerticalAlignment = VerticalAlignment.Center };
            quickRow.Children.Add(MakeLabel("自定义纯色描边："));
            var quickColors = new[]
            {
                new[] { "纯白", "#FFFFFF" },
                new[] { "羊皮纸金", "#F4E4B0" },
                new[] { "冰蓝", "#7CE8FF" },
                new[] { "樱花粉", "#FFB7D5" },
                new[] { "翡翠绿", "#7EF2B5" },
                new[] { "赤焰橙", "#FFAE70" },
            };
            foreach (var qc in quickColors)
            {
                var dot = new StackPanel { Orientation = Orientation.Horizontal };
                dot.Children.Add(new Ellipse
                {
                    Width = 11,
                    Height = 11,
                    Fill = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#08090B")),
                    Stroke = new SolidColorBrush((Color)ColorConverter.ConvertFromString(qc[1])),
                    StrokeThickness = 1.5,
                    Margin = new Thickness(0, 0, 5, 0),
                    VerticalAlignment = VerticalAlignment.Center,
                });
                dot.Children.Add(new TextBlock { Text = qc[0], VerticalAlignment = VerticalAlignment.Center });
                var qb = MakeChip(dot);
                string hex = qc[1];
                qb.Tag = hex;
                qb.Click += (s, e) => SetCustomTextColor(hex);
                _colorPresetBtns.Add(qb);
                quickRow.Children.Add(qb);
            }
            colorPanel.Children.Add(colorRow);
            colorPanel.Children.Add(quickRow);
            _colorStatText.FontSize = 12.5;
            _colorStatText.Margin = new Thickness(0, 8, 0, 0);
            _colorStatText.SetResourceReference(TextBlock.ForegroundProperty, "MutedBrush");
            colorPanel.Children.Add(_colorStatText);
            colorPanel.Children.Add(MakeHint("可独立切换三种主题字效或任意自定义黑芯发光字体颜色，同步应用于界面与动态锁屏。"));
            lookStack.Children.Add(MakeCard("全局字体颜色（应用 + 动态锁屏）", colorPanel));

            // Logo / ICO customization card
            var logoPanel = new StackPanel();
            var logoRow = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            _logoPreviewImg.Width = 48;
            _logoPreviewImg.Height = 48;
            _logoPreviewImg.Stretch = Stretch.UniformToFill;
            RenderOptions.SetBitmapScalingMode(_logoPreviewImg, BitmapScalingMode.HighQuality);
            var previewBox = new Border
            {
                Width = 48,
                Height = 48,
                CornerRadius = new CornerRadius(10),
                BorderThickness = new Thickness(1),
                ClipToBounds = true,
                Margin = new Thickness(0, 0, 14, 0),
                Child = _logoPreviewImg,
            };
            previewBox.SetResourceReference(Border.BorderBrushProperty, "BorderBrush");
            logoRow.Children.Add(previewBox);

            var logoBtns = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            var logoBtnBar = new WrapPanel();
            var pickLogoBtn = MakeBtn("更换 Logo / ICO…", true);
            pickLogoBtn.Click += (s, e) => PickLogo();
            var resetLogoBtn = MakeBtn("恢复默认 Logo", false);
            resetLogoBtn.Click += (s, e) => ResetLogo();
            logoBtnBar.Children.Add(pickLogoBtn);
            logoBtnBar.Children.Add(resetLogoBtn);
            logoBtns.Children.Add(logoBtnBar);
            _logoPathText.FontSize = 12;
            _logoPathText.Margin = new Thickness(0, 4, 0, 0);
            _logoPathText.SetResourceReference(TextBlock.ForegroundProperty, "MutedBrush");
            logoBtns.Children.Add(_logoPathText);
            logoRow.Children.Add(logoBtns);
            logoPanel.Children.Add(logoRow);
            logoPanel.Children.Add(MakeHint("支持 .ico / .png / .jpg / .bmp；更换后同步更新左上角图标、窗口任务栏与托盘图标。"));
            lookStack.Children.Add(MakeCard("应用 Logo / 图标", logoPanel));

            _pageLook.Children.Add(lookStack);
        }

        private void PickCustomTextColor()
        {
            using (var dlg = new Forms.ColorDialog { FullOpen = true })
            {
                Color cur;
                if (ThemeManager.TryParseColor(_cfg.CustomTextColor, out cur))
                    dlg.Color = System.Drawing.Color.FromArgb(cur.R, cur.G, cur.B);
                else
                {
                    var pal = ThemeManager.GetPalette(_cfg.Theme);
                    dlg.Color = System.Drawing.Color.FromArgb(pal.TitleCore.R, pal.TitleCore.G, pal.TitleCore.B);
                }
                if (dlg.ShowDialog() != Forms.DialogResult.OK) return;
                string hex = string.Format("#{0:X2}{1:X2}{2:X2}", dlg.Color.R, dlg.Color.G, dlg.Color.B);
                SetCustomTextColor(hex);
            }
        }

        private void SetCustomTextColor(string hex)
        {
            _cfg.CustomTextColor = hex ?? "";
            ConfigStore.Save(_cfg);
            ThemeManager.Apply(Resources, _cfg.Theme, _cfg.FontKey, _cfg.CustomTextColor);
            SyncAppearanceChips();
            Tip(string.IsNullOrEmpty(_cfg.CustomTextColor) ? "已恢复全部字体颜色跟随主题" : ("已设置全局字体颜色 " + _cfg.CustomTextColor));
        }

        private void PickLogo()
        {
            var dlg = new Microsoft.Win32.OpenFileDialog
            {
                Filter = "图标与图片|*.ico;*.png;*.jpg;*.jpeg;*.bmp|所有文件|*.*"
            };
            if (dlg.ShowDialog() != true) return;
            try
            {
                Directory.CreateDirectory(ConfigStore.DirPath);
                string ext = System.IO.Path.GetExtension(dlg.FileName).ToLowerInvariant();
                string dst = System.IO.Path.Combine(ConfigStore.DirPath, "custom_logo" + ext);
                File.Copy(dlg.FileName, dst, true);
                _cfg.CustomLogoPath = dst;
                ConfigStore.Save(_cfg);
                ApplyLogo(dst);
                Tip("已更换应用 Logo");
            }
            catch { Tip("更换 Logo 失败"); }
        }

        private void ResetLogo()
        {
            _cfg.CustomLogoPath = "";
            ConfigStore.Save(_cfg);
            ApplyLogo("");
            Tip("已恢复默认 Logo");
        }

        private void ApplyLogo(string customPath)
        {
            BitmapSource best = null;
            bool usedCustom = !string.IsNullOrEmpty(customPath) && File.Exists(customPath);
            if (usedCustom)
            {
                try
                {
                    using (var fs = File.OpenRead(customPath))
                    {
                        var dec = BitmapDecoder.Create(fs, BitmapCreateOptions.PreservePixelFormat, BitmapCacheOption.OnLoad);
                        best = dec.Frames.OrderByDescending(f => f.PixelWidth * f.PixelHeight).FirstOrDefault();
                        if (best != null) best.Freeze();
                    }
                }
                catch { best = null; usedCustom = false; }
            }
            if (best == null)
            {
                using (var ls = System.Reflection.Assembly.GetExecutingAssembly().GetManifestResourceStream("logo.png"))
                {
                    if (ls != null)
                    {
                        best = BitmapFrame.Create(ls, BitmapCreateOptions.None, BitmapCacheOption.OnLoad);
                        best.Freeze();
                    }
                }
            }
            if (best != null)
            {
                Icon = best;
                _brandImg.Source = best;
                _logoPreviewImg.Source = best;
            }
            _logoPathText.Text = usedCustom ? ("当前自定义：" + System.IO.Path.GetFileName(customPath)) : "当前：默认 Logo";

            // Update Tray icon
            try
            {
                System.Drawing.Icon nextTray = null;
                if (usedCustom)
                {
                    string ext = System.IO.Path.GetExtension(customPath).ToLowerInvariant();
                    if (ext == ".ico") nextTray = new System.Drawing.Icon(customPath, 48, 48);
                    else
                    {
                        using (var bmp = new System.Drawing.Bitmap(customPath))
                        using (var scaled = new System.Drawing.Bitmap(bmp, 48, 48))
                        {
                            IntPtr hIcon = scaled.GetHicon();
                            try { nextTray = (System.Drawing.Icon)System.Drawing.Icon.FromHandle(hIcon).Clone(); }
                            finally { Win32.DestroyIcon(hIcon); }
                        }
                    }
                }
                else
                {
                    using (var isr = System.Reflection.Assembly.GetExecutingAssembly().GetManifestResourceStream("icon.ico"))
                    {
                        if (isr != null) nextTray = new System.Drawing.Icon(isr);
                    }
                }
                if (nextTray != null && _tray != null)
                {
                    var old = _tray.Icon;
                    _tray.Icon = nextTray;
                    if (old != null && old != System.Drawing.SystemIcons.Application) old.Dispose();
                }
            }
            catch { }
        }

        private void PickWallpaperMedia()
        {
            var dlg = new Microsoft.Win32.OpenFileDialog
            {
                Filter = "视频与图片|*.mp4;*.webm;*.mkv;*.mov;*.m4v;*.avi;*.wmv;*.flv;*.ts;*.png;*.jpg;*.jpeg;*.bmp;*.gif;*.webp|所有文件|*.*"
            };
            if (dlg.ShowDialog() != true) return;
            string mediaType = MediaKinds.Detect(dlg.FileName);
            if (mediaType == "video" && _cfg.WallAutoConvert != false)
            {
                RunVideoConvert(dlg.FileName, "wallpaper");
                return;
            }
            _cfg.File = dlg.FileName;
            _cfg.MediaType = mediaType;
            _cfg.WallSlideshowOn = false;
            CollectInputs();
            _cfg.WallActive = true;
            RecordHistory("wallpaper", _cfg.File, _cfg.MediaType, _cfg.Fit, _cfg.Muted, _cfg.Volume, _cfg.Autostart);
            ConfigStore.Save(_cfg);
            _wall.Start(_cfg);
            SyncUiFromConfig();
            _preview.StartPreview();
            Tip("已选择并应用壁纸媒体");
        }

        private void PickLockMedia()
        {
            var dlg = new Microsoft.Win32.OpenFileDialog
            {
                Filter = "视频与图片|*.mp4;*.webm;*.mkv;*.mov;*.m4v;*.avi;*.wmv;*.flv;*.ts;*.png;*.jpg;*.jpeg;*.bmp;*.gif;*.webp|所有文件|*.*"
            };
            if (dlg.ShowDialog() != true) return;
            string mediaType = MediaKinds.Detect(dlg.FileName);
            if (mediaType == "video" && _cfg.LockAutoConvert != false)
            {
                RunVideoConvert(dlg.FileName, "lock");
                return;
            }
            _cfg.LockFile = dlg.FileName;
            _cfg.LockMediaType = mediaType;
            _cfg.LockSlideshowOn = false;
            CollectInputs();
            RecordHistory("lock", _cfg.LockFile, _cfg.EffectiveLockMediaType, _cfg.EffectiveLockFit, _cfg.LockMuted, _cfg.LockVolume, _cfg.Autostart);
            ConfigStore.Save(_cfg);
            SyncUiFromConfig();
            _lockPreview.StartPreview();
            Tip("已选择锁屏媒体并记入历史");
        }

        private void CopyWallpaperToLock()
        {
            if (_cfg.WallSlideshowOn && _cfg.GetValidWallSlides().Count > 0)
            {
                SyncWallSlidesToLock();
                return;
            }
            if (string.IsNullOrEmpty(_cfg.File)) { Tip("请先选择壁纸媒体"); return; }
            _cfg.LockFile = _cfg.File;
            _cfg.LockMediaType = _cfg.MediaType;
            _cfg.LockSlideshowOn = false;
            _cfg.LockFit = _cfg.Fit;
            _cfg.LockMuted = _cfg.Muted;
            _cfg.LockVolume = _cfg.Volume;
            RecordHistory("lock", _cfg.LockFile, _cfg.EffectiveLockMediaType, _cfg.EffectiveLockFit, _cfg.LockMuted, _cfg.LockVolume, _cfg.Autostart);
            ConfigStore.Save(_cfg);
            SyncUiFromConfig();
            Tip("锁屏已同步为当前壁纸媒体");
        }

        private static readonly HashSet<string> AudioExts = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
            { ".mp3", ".wav", ".m4a", ".wma", ".aac", ".flac", ".ogg", ".opus" };

        private void PickMusic()
        {
            var dlg = new Microsoft.Win32.OpenFileDialog
            {
                Multiselect = true,
                Filter = "音频文件|*.mp3;*.wav;*.m4a;*.wma;*.aac;*.flac;*.ogg;*.opus|所有文件|*.*"
            };
            if (dlg.ShowDialog() != true) return;
            int added = 0;
            foreach (var f in dlg.FileNames)
            {
                if (!_cfg.Musics.Contains(f)) { _cfg.Musics.Add(f); added++; }
            }
            ConfigStore.Save(_cfg);
            _music.Apply(_cfg);
            SyncMusicUi();
            if (added > 0) Tip("已添加 " + added + " 首音乐");
        }

        private void PickMusicFolder()
        {
            using (var dlg = new Forms.FolderBrowserDialog { Description = "选择包含音乐的文件夹（会自动扫描子文件夹）" })
            {
                if (dlg.ShowDialog() != Forms.DialogResult.OK || string.IsNullOrEmpty(dlg.SelectedPath)) return;
                int added = 0;
                try
                {
                    var files = Directory.GetFiles(dlg.SelectedPath, "*.*", SearchOption.AllDirectories)
                        .Where(f => AudioExts.Contains(System.IO.Path.GetExtension(f)))
                        .OrderBy(f => f, StringComparer.OrdinalIgnoreCase);
                    foreach (var f in files)
                    {
                        if (!_cfg.Musics.Contains(f)) { _cfg.Musics.Add(f); added++; }
                    }
                }
                catch { }
                ConfigStore.Save(_cfg);
                _music.Apply(_cfg);
                SyncMusicUi();
                Tip(added > 0 ? ("已从文件夹添加 " + added + " 首音乐") : "该文件夹内未找到新音频文件");
            }
        }

        private string GetSelectedFit(ComboBox box, string fallback = "cover")
        {
            var item = box.SelectedItem as ComboBoxItem;
            return item != null ? (string)item.Tag : fallback;
        }

        private void CollectInputs()
        {
            _cfg.Fit = GetSelectedFit(_fitBox);
            _cfg.Muted = _mutedCheck.IsChecked == true;
            _cfg.Volume = _volSlider.Value;
            _cfg.Autostart = _autoStartCheck.IsChecked == true;

            _cfg.LockFit = GetSelectedFit(_lockFitBox);
            _cfg.LockMuted = _lockMutedCheck.IsChecked == true;
            _cfg.LockVolume = _lockVolSlider.Value;
            _cfg.Pin = (_pinBox.Password ?? "").Trim();
            _cfg.UseFingerprint = _fpCheck.IsChecked == true;
            _cfg.ShowLunar = _lunarCheck.IsChecked == true;
            _cfg.ShowWeather = _weatherCheck.IsChecked == true;
            _cfg.WeatherCity = (_cityBox.Text ?? "").Trim();
            _cfg.LockNameText = (_lockNameBox.Text ?? "").Trim();
        }

        private void RefreshWeatherNow()
        {
            _weatherPreview.Text = "获取中…";
            WeatherHelper.FetchAsync(_cfg).ContinueWith(t =>
            {
                Dispatcher.BeginInvoke(new Action(() =>
                {
                    _weatherPreview.Text = string.IsNullOrEmpty(t.Result) ? "天气获取失败" : t.Result;
                }));
            });
        }

        private void ApplyWallpaper()
        {
            if (!_cfg.EffectiveWallHasMedia) { Tip("请先选择壁纸媒体或添加放映图片"); return; }
            StopAllPreviews(true);
            CollectInputs();
            _cfg.WallActive = true;
            if (!_cfg.WallSlideshowOn && !string.IsNullOrEmpty(_cfg.File) && File.Exists(_cfg.File))
                RecordHistory("wallpaper", _cfg.File, _cfg.MediaType, _cfg.Fit, _cfg.Muted, _cfg.Volume, _cfg.Autostart);
            ConfigStore.Save(_cfg);
            ConfigStore.SetAutostart(_cfg.Autostart);
            _wall.Start(_cfg);
            SyncUiFromConfig();
            Tip(_cfg.WallSlideshowOn ? ("已应用壁纸放映（共 " + _cfg.GetValidWallSlides().Count + " 张）") : "已应用为桌面壁纸");
        }

        private void SaveLockConfig(bool showToast)
        {
            if (!_cfg.EffectiveLockHasMedia) { Tip("请先选择锁屏媒体或添加锁屏放映图片"); return; }
            StopAllPreviews(true);
            CollectInputs();
            string lockFile = _cfg.EffectiveLockFile;
            if (!_cfg.LockSlideshowOn && !string.IsNullOrEmpty(lockFile) && File.Exists(lockFile))
                RecordHistory("lock", lockFile, _cfg.EffectiveLockMediaType, _cfg.EffectiveLockFit, _cfg.LockMuted, _cfg.LockVolume, _cfg.Autostart);
            SyncUiFromConfig();
            ConfigStore.Save(_cfg);
            if (showToast)
            {
                string modePrefix = _cfg.LockSlideshowOn ? "已设为锁屏放映" : "已设为动态锁屏";
                Tip(_cfg.AutoLockMin > 0 ? (modePrefix + "（" + _cfg.AutoLockMin + " 分钟自动跳转）") : (modePrefix + "（永久不自动跳转）"));
            }
        }

        private void SetAutoLockMinutes(int min)
        {
            _cfg.AutoLockMin = Math.Max(0, min);
            ConfigStore.Save(_cfg);
            SyncLockTimeUi();
            Tip(_cfg.AutoLockMin > 0 ? ("已设为 " + _cfg.AutoLockMin + " 分钟自动锁屏") : "已设为永久不自动跳转");
        }

        private void ApplyCustomMinutes()
        {
            int m;
            if (int.TryParse((_customMinBox.Text ?? "").Trim(), out m) && m >= 0) SetAutoLockMinutes(Math.Min(1440, m));
            else SyncLockTimeUi();
        }

        private void SetSystemLock()
        {
            string target = _cfg.EffectiveLockFile;
            string mediaType = _cfg.EffectiveLockMediaType;
            if (string.IsNullOrEmpty(target) || !File.Exists(target)) { Tip("请先选择有效的锁屏或壁纸媒体"); return; }
            if (mediaType == "video" || MediaKinds.IsGif(target))
            {
                var slot = !string.IsNullOrEmpty(_cfg.LockFile) ? _lockPreview : _preview;
                target = System.IO.Path.Combine(ConfigStore.DirPath, "lock-frame.png");
                Directory.CreateDirectory(ConfigStore.DirPath);
                if (!slot.CaptureToPng(target)) { Tip("无法截取当前画面"); return; }
            }
            string msg;
            SystemLockHelper.SetStaticLockImage(target, out msg);
            MessageBox.Show(msg, "yxLiveWallpaper");
        }

        private void RecordHistory(string target, string file, string mediaType, string fit, bool muted, double volume, bool autostart)
        {
            var top = _cfg.History.FirstOrDefault();
            if (top != null && (top.Target ?? "wallpaper") == target
                && string.Equals(top.File, file, StringComparison.OrdinalIgnoreCase)
                && top.Fit == fit && top.Muted == muted && Math.Abs(top.Volume - volume) < 0.01)
            {
                ConfigStore.DeduplicateHistory(_cfg.History);
                return;
            }

            string key = ConfigStore.HistoryKey(file);
            if (!string.IsNullOrEmpty(key))
            {
                _cfg.History.RemoveAll(h => string.Equals(ConfigStore.HistoryKey(h.File), key, StringComparison.OrdinalIgnoreCase));
            }

            _cfg.History.Insert(0, new HistoryItem
            {
                Time = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds(),
                Target = target,
                File = file,
                MediaType = mediaType,
                Fit = fit,
                Muted = muted,
                Volume = volume,
                Autostart = autostart,
            });
            if (_cfg.History.Count > 50) _cfg.History.RemoveRange(50, _cfg.History.Count - 50);
        }

        private void SelectFitItem(ComboBox box, string fit)
        {
            foreach (ComboBoxItem it in box.Items)
            {
                if ((string)it.Tag == fit) { box.SelectedItem = it; return; }
            }
            if (box.Items.Count > 0) box.SelectedIndex = 0;
        }

        private void SyncUiFromConfig()
        {
            _syncingUi = true;
            var wallSlides = _cfg.GetValidWallSlides();
            var lockSlides = _cfg.GetValidLockSlides();

            if (_cfg.WallSlideshowOn && wallSlides.Count > 0)
            {
                int wi = ((_wall.CurrentSlideIndex % wallSlides.Count) + wallSlides.Count) % wallSlides.Count;
                _pathText.Text = string.Format("🎞️ 当前模式：壁纸放映（共 {0} 张 · 每 {1} 秒 · {2}）",
                    wallSlides.Count, _cfg.WallSlideIntervalSec, GetEffectDisplayName(_cfg.WallSlideEffect));
                _preview.SetSource(wallSlides[wi], "image");
            }
            else
            {
                _pathText.Text = string.IsNullOrEmpty(_cfg.File) ? "未选择" : _cfg.File;
                _preview.SetSource(_cfg.File, _cfg.MediaType);
            }
            SelectFitItem(_fitBox, _cfg.Fit);
            _mutedCheck.IsChecked = _cfg.Muted;
            _volSlider.Value = _cfg.Volume;
            _autoStartCheck.IsChecked = _cfg.Autostart;
            _wallAutoConvCheck.IsChecked = _cfg.WallAutoConvert != false;
            SelectFitItem(_convertFmtBox, string.IsNullOrEmpty(_cfg.VideoConvertFormat) ? "webm" : _cfg.VideoConvertFormat);
            _lockAutoConvCheck.IsChecked = _cfg.LockAutoConvert != false;
            SelectFitItem(_lockConvertFmtBox, string.IsNullOrEmpty(_cfg.LockConvertFormat) ? "webm" : _cfg.LockConvertFormat);
            SyncScrimUi();

            if (_cfg.LockSlideshowOn && lockSlides.Count > 0)
            {
                _lockPathText.Text = string.Format("🎞️ 当前模式：锁屏放映（共 {0} 张 · 每 {1} 秒 · {2}）",
                    lockSlides.Count, _cfg.LockSlideIntervalSec, GetEffectDisplayName(_cfg.LockSlideEffect));
                _lockPreview.SetSource(lockSlides[0], "image");
            }
            else
            {
                string effLock = _cfg.EffectiveLockFile;
                _lockPathText.Text = string.IsNullOrEmpty(_cfg.LockFile)
                    ? (string.IsNullOrEmpty(_cfg.File) ? "未选择（默认跟随桌面壁纸）" : ("当前跟随壁纸：" + _cfg.File))
                    : ("独立锁屏：" + _cfg.LockFile);
                _lockPreview.SetSource(effLock, _cfg.EffectiveLockMediaType);
            }
            SelectFitItem(_lockFitBox, _cfg.EffectiveLockFit);
            _lockMutedCheck.IsChecked = _cfg.LockMuted;
            _lockVolSlider.Value = _cfg.LockVolume;

            _pinBox.Password = _cfg.Pin ?? "";
            _fpCheck.IsChecked = _cfg.UseFingerprint != false;
            _lunarCheck.IsChecked = _cfg.ShowLunar;
            _weatherCheck.IsChecked = _cfg.ShowWeather;
            _cityBox.Text = _cfg.WeatherCity ?? "";
            _weatherPreview.Text = string.IsNullOrEmpty(_cfg.WeatherText) ? "未获取" : _cfg.WeatherText;
            _hotkeyBox.SelectedItem = string.IsNullOrEmpty(_cfg.LockHotkey) ? "Ctrl+Alt+L" : _cfg.LockHotkey;
            SyncSlideshowUi(false);
            SyncSlideshowUi(true);
            SyncLockNameUi();
            SyncLockTimeUi();
            SyncMusicUi();
            SyncHistoryUi();
            SyncAppearanceChips();
            SyncTrayBtnUi();
            _syncingUi = false;
        }

        private void SyncScrimUi()
        {
            bool prev = _syncingUi;
            _syncingUi = true;
            int pct = (int)Math.Round(Math.Max(0.0, Math.Min(0.90, _cfg.WallScrim)) * 100.0);
            _scrimSlider.Value = pct;
            _scrimValText.Text = pct + "%";
            foreach (var b in _scrimBtns) UpdateChipVisual(b, (int)b.Tag == pct);
            _syncingUi = prev;
        }

        private void SetWallScrim(double scrim, bool saveNow)
        {
            _cfg.WallScrim = Math.Max(0.0, Math.Min(0.90, scrim));
            _wall.SetScrim(_cfg.WallScrim);
            SyncScrimUi();
            if (saveNow) ConfigStore.Save(_cfg);
        }

        private void OpenWallpapersFolder()
        {
            try
            {
                string dir = ConfigStore.ConvertedWallpapersDir;
                Directory.CreateDirectory(dir);
                System.Diagnostics.Process.Start("explorer.exe", dir);
            }
            catch { Tip("无法打开 wallpapers 目录"); }
        }

        private void InitConvertFormatBox(ComboBox box, Action<string> onChanged)
        {
            box.Width = 114;
            box.Items.Add(new ComboBoxItem { Content = "原画 WebM", Tag = "webm" });
            box.Items.Add(new ComboBoxItem { Content = "高清 GIF", Tag = "gif" });
            box.Items.Add(new ComboBoxItem { Content = "超清 WebP", Tag = "webp" });
            box.Margin = new Thickness(0, 0, 10, 0);
            box.SelectionChanged += (s, e) =>
            {
                if (_syncingUi) return;
                onChanged(GetSelectedFit(box, "webm"));
            };
        }

        private void ConvertCurrentMedia(string target)
        {
            bool isLock = target == "lock";
            string src = isLock ? _cfg.EffectiveLockFile : _cfg.File;
            string mt = isLock ? _cfg.EffectiveLockMediaType : _cfg.MediaType;
            if (string.IsNullOrEmpty(src) || !File.Exists(src) || mt != "video")
            {
                Tip(isLock ? "当前锁屏媒体不是有效的本地视频" : "当前壁纸不是有效的本地视频文件");
                return;
            }
            RunVideoConvert(src, target);
        }

        private void RunVideoConvert(string srcPath, string target)
        {
            bool isLock = target == "lock";
            ComboBox fmtBox = isLock ? _lockConvertFmtBox : _convertFmtBox;
            TextBlock statText = isLock ? _lockConvertStatText : _convertStatText;
            string fmt = GetSelectedFit(fmtBox, "webm");
            if (isLock) _cfg.LockConvertFormat = fmt;
            else _cfg.VideoConvertFormat = fmt;
            ConfigStore.Save(_cfg);

            _pickWallBtn.IsEnabled = false;
            _convertCurBtn.IsEnabled = false;
            _pickLockBtn.IsEnabled = false;
            _lockConvertCurBtn.IsEnabled = false;
            statText.Text = "正在定位 ffmpeg 并准备转码…";

            VideoConverter.ConvertAsync(srcPath, fmt, ConfigStore.ConvertedWallpapersDir, msg =>
            {
                Dispatcher.BeginInvoke(new Action(() => statText.Text = msg));
            }).ContinueWith(t =>
            {
                Dispatcher.BeginInvoke(new Action(() =>
                {
                    _pickWallBtn.IsEnabled = true;
                    _convertCurBtn.IsEnabled = true;
                    _pickLockBtn.IsEnabled = true;
                    _lockConvertCurBtn.IsEnabled = true;
                    if (t.IsFaulted)
                    {
                        var ex = t.Exception != null ? t.Exception.GetBaseException() : null;
                        string err = ex != null ? ex.Message : "转码失败";
                        statText.Text = "转码失败：" + err;
                        Tip("转码失败：" + err);
                        return;
                    }

                    var res = t.Result;
                    CollectInputs();
                    string outType = MediaKinds.Detect(res.OutputPath);
                    if (isLock)
                    {
                        _cfg.LockFile = res.OutputPath;
                        _cfg.LockMediaType = outType;
                        _cfg.LockSlideshowOn = false;
                        RecordHistory("lock", _cfg.LockFile, _cfg.EffectiveLockMediaType, _cfg.EffectiveLockFit, _cfg.LockMuted, _cfg.LockVolume, _cfg.Autostart);
                        ConfigStore.Save(_cfg);
                        SyncUiFromConfig();
                        _lockPreview.StartPreview();
                    }
                    else
                    {
                        _cfg.File = res.OutputPath;
                        _cfg.MediaType = outType;
                        _cfg.WallSlideshowOn = false;
                        _cfg.WallActive = true;
                        RecordHistory("wallpaper", _cfg.File, _cfg.MediaType, _cfg.Fit, _cfg.Muted, _cfg.Volume, _cfg.Autostart);
                        ConfigStore.Save(_cfg);
                        _wall.Start(_cfg);
                        SyncUiFromConfig();
                        _preview.StartPreview();
                    }
                    string info = string.Format("已保存 {0}（{1:F2} MB）至 {2}", res.FileName, res.SizeBytes / 1048576.0, res.OutputPath);
                    statText.Text = info;
                    Tip((isLock ? "已转码并设为动态锁屏：" : "已转码并设为桌面壁纸：") + res.FileName);
                }));
            });
        }

        private static string GetEffectDisplayName(string key)
        {
            string norm = TransitionKinds.Normalize(key);
            foreach (var opt in TransitionKinds.Options)
            {
                if (opt[0] == norm) return opt[1];
            }
            return "淡入淡出";
        }

        private Border BuildSlideshowSubPanel(bool isLock)
        {
            var ui = isLock ? _lockSlideUi : _wallSlideUi;
            var box = new Border
            {
                CornerRadius = new CornerRadius(10),
                BorderThickness = new Thickness(1),
                Padding = new Thickness(12, 10, 12, 10),
                Margin = new Thickness(0, 10, 0, 2),
            };
            box.SetResourceReference(Border.BackgroundProperty, "Surface2Brush");
            box.SetResourceReference(Border.BorderBrushProperty, "BorderBrush");

            var sp = new StackPanel();
            var topRow = new WrapPanel { VerticalAlignment = VerticalAlignment.Center };
            var hdr = new TextBlock
            {
                Text = isLock ? "🎞️ 锁屏放映" : "🎞️ 壁纸放映",
                FontWeight = FontWeights.SemiBold,
                FontSize = 13,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0, 0, 10, 0),
            };
            hdr.SetResourceReference(TextBlock.ForegroundProperty, "TextStrongBrush");
            topRow.Children.Add(hdr);

            var addImgsBtn = MakeBtn("🖼 上传放映图片（多选）…", true);
            addImgsBtn.Padding = new Thickness(11, 5, 11, 5);
            addImgsBtn.FontSize = 12.5;
            addImgsBtn.Click += (s, e) => PickSlideshowImages(isLock);
            topRow.Children.Add(addImgsBtn);

            var addDirBtn = MakeBtn("📁 上传文件夹…", false);
            addDirBtn.Padding = new Thickness(11, 5, 11, 5);
            addDirBtn.FontSize = 12.5;
            addDirBtn.Click += (s, e) => PickSlideshowFolder(isLock);
            topRow.Children.Add(addDirBtn);

            if (isLock)
            {
                var syncBtn = MakeBtn("同步桌面放映图片", false);
                syncBtn.Padding = new Thickness(11, 5, 11, 5);
                syncBtn.FontSize = 12.5;
                syncBtn.Click += (s, e) => SyncWallSlidesToLock();
                topRow.Children.Add(syncBtn);
            }
            else
            {
                var nextBtn = MakeBtn("⏭ 立即下一张", false);
                nextBtn.Padding = new Thickness(11, 5, 11, 5);
                nextBtn.FontSize = 12.5;
                nextBtn.Click += (s, e) =>
                {
                    if (_cfg.GetValidWallSlides().Count == 0) { Tip("请先上传放映图片"); return; }
                    if (!_cfg.WallSlideshowOn || !_cfg.WallActive || !_wall.IsRunning)
                    {
                        _cfg.WallSlideshowOn = true;
                        _cfg.WallActive = true;
                        ConfigStore.Save(_cfg);
                        _wall.Start(_cfg);
                    }
                    _wall.NextSlide(_cfg);
                    SyncUiFromConfig();
                };
                topRow.Children.Add(nextBtn);
            }

            var clearBtn = MakeBtn("清空图片", false);
            clearBtn.Padding = new Thickness(11, 5, 11, 5);
            clearBtn.FontSize = 12.5;
            clearBtn.Click += (s, e) => ClearSlideshowImages(isLock);
            topRow.Children.Add(clearBtn);

            ui.CountText.FontSize = 12;
            ui.CountText.VerticalAlignment = VerticalAlignment.Center;
            ui.CountText.SetResourceReference(TextBlock.ForegroundProperty, "AccentBrush");
            topRow.Children.Add(ui.CountText);
            sp.Children.Add(topRow);

            // Interval & transition row
            var optRow = new WrapPanel { Margin = new Thickness(0, 8, 0, 0), VerticalAlignment = VerticalAlignment.Center };
            optRow.Children.Add(MakeLabel("切换间隔 "));
            int[] intPresets = { 5, 10, 15, 30, 60, 300 };
            foreach (int sec in intPresets)
            {
                string label = sec >= 60 ? ((sec / 60) + "分钟") : (sec + "秒");
                var ib = MakeChip(label);
                ib.Padding = new Thickness(9, 4, 9, 4);
                ib.FontSize = 12;
                ib.Tag = sec;
                int sVal = sec;
                ib.Click += (s, e) => SetSlideshowInterval(isLock, sVal);
                ui.IntervalBtns.Add(ib);
                optRow.Children.Add(ib);
            }
            optRow.Children.Add(MakeLabel("自定义 "));
            ui.CustomSecBox.Width = 50;
            ui.CustomSecBox.Padding = new Thickness(5, 3, 5, 3);
            ui.CustomSecBox.SetResourceReference(TextBox.CaretBrushProperty, "AccentBrush");
            ui.CustomSecBox.SetResourceReference(TextBox.BackgroundProperty, "SurfaceBrush");
            ui.CustomSecBox.SetResourceReference(TextBox.ForegroundProperty, "TextStrongBrush");
            ui.CustomSecBox.SetResourceReference(TextBox.BorderBrushProperty, "BorderBrush");
            ui.CustomSecBox.LostFocus += (s, e) => ApplyCustomSlideInterval(isLock);
            ui.CustomSecBox.KeyDown += (s, e) => { if (e.Key == System.Windows.Input.Key.Enter) ApplyCustomSlideInterval(isLock); };
            optRow.Children.Add(ui.CustomSecBox);
            var secUnit = MakeLabel("秒   切入效果 ");
            secUnit.Margin = new Thickness(4, 0, 6, 0);
            optRow.Children.Add(secUnit);

            ui.EffectBox.Width = 112;
            foreach (var opt in TransitionKinds.Options)
            {
                ui.EffectBox.Items.Add(new ComboBoxItem { Content = opt[1], Tag = opt[0] });
            }
            ui.EffectBox.SelectionChanged += (s, e) =>
            {
                if (_syncingUi) return;
                string eff = GetSelectedFit(ui.EffectBox, "fade");
                if (isLock) _cfg.LockSlideEffect = eff;
                else _cfg.WallSlideEffect = eff;
                ConfigStore.Save(_cfg);
                SyncUiFromConfig();
                Tip((isLock ? "锁屏" : "壁纸") + "切换效果已设为：" + GetEffectDisplayName(eff));
            };
            optRow.Children.Add(ui.EffectBox);
            sp.Children.Add(optRow);

            var thumbScroll = new ScrollViewer
            {
                MaxHeight = 140,
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                Margin = new Thickness(0, 8, 0, 0),
            };
            thumbScroll.Content = ui.ThumbPanel;
            sp.Children.Add(thumbScroll);

            box.Child = sp;
            return box;
        }

        private void ToggleSlideshow(bool isLock)
        {
            var slides = isLock ? _cfg.GetValidLockSlides() : _cfg.GetValidWallSlides();
            bool curOn = isLock ? _cfg.LockSlideshowOn : _cfg.WallSlideshowOn;
            if (!curOn && slides.Count == 0)
            {
                PickSlideshowImages(isLock);
                return;
            }
            bool nextOn = !curOn;
            if (isLock)
            {
                _cfg.LockSlideshowOn = nextOn;
                ConfigStore.Save(_cfg);
                SyncUiFromConfig();
                Tip(nextOn ? ("已开启锁屏放映（共 " + slides.Count + " 张）") : "已切回单媒体动态锁屏");
            }
            else
            {
                _cfg.WallSlideshowOn = nextOn;
                if (nextOn) _cfg.WallActive = true;
                ConfigStore.Save(_cfg);
                if (_cfg.WallActive) _wall.Start(_cfg);
                SyncUiFromConfig();
                Tip(nextOn ? ("已开启壁纸放映（共 " + slides.Count + " 张）") : "已切回单媒体桌面壁纸");
            }
        }

        private static readonly HashSet<string> ImageSlideExts = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
            { ".png", ".jpg", ".jpeg", ".bmp", ".webp", ".gif" };

        private int AddSlideshowFiles(bool isLock, IEnumerable<string> files)
        {
            var targetList = isLock ? _cfg.LockSlides : _cfg.WallSlides;
            int added = 0;
            foreach (var f in files)
            {
                if (string.IsNullOrEmpty(f) || !File.Exists(f)) continue;
                if (!targetList.Any(x => string.Equals(x, f, StringComparison.OrdinalIgnoreCase)))
                {
                    targetList.Add(f);
                    added++;
                }
            }
            if (targetList.Count == 0) return 0;

            if (isLock)
            {
                _cfg.LockSlideshowOn = true;
                ConfigStore.Save(_cfg);
                SyncUiFromConfig();
            }
            else
            {
                _cfg.WallSlideshowOn = true;
                _cfg.WallActive = true;
                ConfigStore.Save(_cfg);
                _wall.Start(_cfg);
                SyncUiFromConfig();
            }
            return added;
        }

        private void PickSlideshowImages(bool isLock)
        {
            var dlg = new Microsoft.Win32.OpenFileDialog
            {
                Multiselect = true,
                Title = isLock ? "选择锁屏放映图片（可按住 Ctrl/Shift 多选 10 张左右）" : "选择壁纸放映图片（可按住 Ctrl/Shift 多选 10 张左右）",
                Filter = "图片文件|*.png;*.jpg;*.jpeg;*.bmp;*.webp;*.gif|所有文件|*.*"
            };
            if (dlg.ShowDialog() != true) return;
            int added = AddSlideshowFiles(isLock, dlg.FileNames);
            if ((isLock ? _cfg.LockSlides.Count : _cfg.WallSlides.Count) == 0) return;
            if (isLock) Tip(string.Format("已加入 {0} 张，当前锁屏放映共 {1} 张图片", added, _cfg.GetValidLockSlides().Count));
            else Tip(string.Format("已加入 {0} 张，壁纸放映已启动（共 {1} 张）", added, _cfg.GetValidWallSlides().Count));
        }

        public int ImportSlideshowFolder(bool isLock, string folderPath)
        {
            if (string.IsNullOrEmpty(folderPath) || !Directory.Exists(folderPath)) return 0;
            try
            {
                var files = Directory.GetFiles(folderPath, "*.*", SearchOption.AllDirectories)
                    .Where(f => ImageSlideExts.Contains(System.IO.Path.GetExtension(f)))
                    .OrderBy(f => f, StringComparer.OrdinalIgnoreCase)
                    .ToList();
                if (files.Count == 0) return 0;
                return AddSlideshowFiles(isLock, files);
            }
            catch
            {
                return 0;
            }
        }

        private void PickSlideshowFolder(bool isLock)
        {
            using (var dlg = new Forms.FolderBrowserDialog { Description = isLock ? "选择锁屏放映图片文件夹（会自动扫描子文件夹）" : "选择壁纸放映图片文件夹（会自动扫描子文件夹）" })
            {
                if (dlg.ShowDialog() != Forms.DialogResult.OK || string.IsNullOrEmpty(dlg.SelectedPath)) return;
                int added = ImportSlideshowFolder(isLock, dlg.SelectedPath);
                if (added > 0)
                {
                    int total = isLock ? _cfg.GetValidLockSlides().Count : _cfg.GetValidWallSlides().Count;
                    Tip(string.Format("已从文件夹导入 {0} 张图片，{1}共 {2} 张", added, isLock ? "锁屏放映" : "壁纸放映", total));
                }
                else
                {
                    Tip("该文件夹内未找到新的图片文件（支持 png/jpg/jpeg/bmp/webp/gif）");
                }
            }
        }

        public void ReorderSlide(bool isLock, int fromIndex, int toIndex)
        {
            var list = isLock ? _cfg.LockSlides : _cfg.WallSlides;
            if (fromIndex < 0 || fromIndex >= list.Count || toIndex < 0 || toIndex >= list.Count || fromIndex == toIndex) return;
            string moved = list[fromIndex];
            list.RemoveAt(fromIndex);
            list.Insert(toIndex, moved);
            ConfigStore.Save(_cfg);
            if (!isLock && _cfg.WallActive && _cfg.WallSlideshowOn) _wall.Start(_cfg);
            SyncUiFromConfig();
        }

        private void SyncWallSlidesToLock()
        {
            var wallSlides = _cfg.GetValidWallSlides();
            if (wallSlides.Count == 0) { Tip("请先在桌面壁纸上传放映图片"); return; }
            _cfg.LockSlides.Clear();
            _cfg.LockSlides.AddRange(wallSlides);
            _cfg.LockSlideIntervalSec = _cfg.WallSlideIntervalSec;
            _cfg.LockSlideEffect = _cfg.WallSlideEffect;
            _cfg.LockSlideshowOn = true;
            ConfigStore.Save(_cfg);
            SyncUiFromConfig();
            Tip("已同步桌面放映列表至锁屏（共 " + wallSlides.Count + " 张）");
        }

        private void ClearSlideshowImages(bool isLock)
        {
            if (isLock)
            {
                _cfg.LockSlides.Clear();
                _cfg.LockSlideshowOn = false;
                ConfigStore.Save(_cfg);
                SyncUiFromConfig();
                Tip("已清空锁屏放映图片");
            }
            else
            {
                _cfg.WallSlides.Clear();
                _cfg.WallSlideshowOn = false;
                ConfigStore.Save(_cfg);
                if (_cfg.WallActive) _wall.Start(_cfg);
                SyncUiFromConfig();
                Tip("已清空壁纸放映图片");
            }
        }

        private void SetSlideshowInterval(bool isLock, int seconds)
        {
            int sec = Math.Max(2, Math.Min(86400, seconds));
            if (isLock)
            {
                _cfg.LockSlideIntervalSec = sec;
                ConfigStore.Save(_cfg);
            }
            else
            {
                _cfg.WallSlideIntervalSec = sec;
                ConfigStore.Save(_cfg);
                if (_cfg.WallActive && _cfg.WallSlideshowOn) _wall.Start(_cfg);
            }
            SyncUiFromConfig();
            Tip((isLock ? "锁屏" : "壁纸") + "放映间隔已设为 " + sec + " 秒");
        }

        private void ApplyCustomSlideInterval(bool isLock)
        {
            var ui = isLock ? _lockSlideUi : _wallSlideUi;
            int s;
            if (int.TryParse((ui.CustomSecBox.Text ?? "").Trim(), out s) && s >= 2)
                SetSlideshowInterval(isLock, s);
            else
                SyncSlideshowUi(isLock);
        }

        private void SyncSlideshowUi(bool isLock)
        {
            bool prev = _syncingUi;
            _syncingUi = true;
            var ui = isLock ? _lockSlideUi : _wallSlideUi;
            bool isOn = isLock ? _cfg.LockSlideshowOn : _cfg.WallSlideshowOn;
            var rawList = isLock ? _cfg.LockSlides : _cfg.WallSlides;
            int interval = isLock ? _cfg.LockSlideIntervalSec : _cfg.WallSlideIntervalSec;
            string effect = isLock ? _cfg.LockSlideEffect : _cfg.WallSlideEffect;

            ui.ToggleBtn.Content = isLock
                ? (isOn ? "🎞️ 锁屏放映：开启中" : "🎞️ 锁屏放映")
                : (isOn ? "🎞️ 壁纸放映：开启中" : "🎞️ 壁纸放映");
            UpdateChipVisual(ui.ToggleBtn, isOn);

            foreach (var b in ui.IntervalBtns) UpdateChipVisual(b, (int)b.Tag == interval);
            ui.CustomSecBox.Text = interval.ToString();
            SelectFitItem(ui.EffectBox, TransitionKinds.Normalize(effect));

            int validCnt = isLock ? _cfg.GetValidLockSlides().Count : _cfg.GetValidWallSlides().Count;
            ui.CountText.Text = validCnt > 0 ? ("共 " + validCnt + " 张（点击预览 / 拖动可调整顺序）") : "未上传（支持多选 10 张左右或直接上传文件夹）";

            ui.ThumbPanel.Children.Clear();
            if (rawList.Count == 0)
            {
                var hint = MakeHint("暂无放映图片，点击「上传放映图片」或「上传文件夹」即可开启多图轮播，支持拖动调整播放顺序。");
                hint.Margin = new Thickness(2, 0, 0, 0);
                ui.ThumbPanel.Children.Add(hint);
                _syncingUi = prev;
                return;
            }

            for (int i = 0; i < rawList.Count; i++)
            {
                int idx = i;
                string f = rawList[i];
                bool exists = !string.IsNullOrEmpty(f) && File.Exists(f);
                var tile = new Grid
                {
                    Width = 88,
                    Height = 52,
                    Margin = new Thickness(0, 0, 8, 6),
                    ToolTip = f + "\n提示：点击可预览，按住拖动可调整顺序",
                    Cursor = System.Windows.Input.Cursors.Hand,
                    AllowDrop = true,
                };
                var bd = new Border
                {
                    CornerRadius = new CornerRadius(6),
                    BorderThickness = new Thickness(1),
                    Background = Brushes.Black,
                    ClipToBounds = true,
                };
                bd.SetResourceReference(Border.BorderBrushProperty, "BorderBrush");
                if (exists)
                {
                    var img = new Image { Stretch = Stretch.UniformToFill };
                    bd.Child = img;
                    Task.Run(() => Win32.GetThumbnail(f, 176, 104)).ContinueWith(t =>
                    {
                        if (t.Result != null) Dispatcher.BeginInvoke(new Action(() => img.Source = t.Result));
                    });
                }
                else
                {
                    var miss = new TextBlock { Text = "丢失", FontSize = 11, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
                    miss.SetResourceReference(TextBlock.ForegroundProperty, "DimBrush");
                    bd.Child = miss;
                }
                tile.Children.Add(bd);

                tile.PreviewMouseLeftButtonDown += (s, e) =>
                {
                    var srcDep = e.OriginalSource as DependencyObject;
                    while (srcDep != null && srcDep != tile)
                    {
                        if (srcDep is Button) { _slideDragIdx = -1; return; }
                        srcDep = VisualTreeHelper.GetParent(srcDep);
                    }
                    _slideDragStart = e.GetPosition(null);
                    _slideDragIdx = idx;
                    _slideDragIsLock = isLock;
                };
                tile.MouseMove += (s, e) =>
                {
                    if (e.LeftButton != System.Windows.Input.MouseButtonState.Pressed) return;
                    if (_slideDragIdx != idx || _slideDragIsLock != isLock) return;
                    Point pos = e.GetPosition(null);
                    if (Math.Abs(pos.X - _slideDragStart.X) < 6 && Math.Abs(pos.Y - _slideDragStart.Y) < 6) return;
                    _slideDragIdx = -1;
                    DragDrop.DoDragDrop(tile, new DataObject("YxSlideDrag", new int[] { isLock ? 1 : 0, idx }), DragDropEffects.Move);
                };
                tile.MouseLeftButtonUp += (s, e) =>
                {
                    if (_slideDragIdx != idx || _slideDragIsLock != isLock) return;
                    _slideDragIdx = -1;
                    if (!exists) return;
                    if (isLock) _lockPreview.SetSource(f, "image");
                    else
                    {
                        _preview.SetSource(f, "image");
                        if (_cfg.WallSlideshowOn && _cfg.WallActive) _wall.JumpToSlide(idx, _cfg);
                    }
                };
                tile.DragOver += (s, e) =>
                {
                    var d = e.Data.GetData("YxSlideDrag") as int[];
                    if (d != null && d.Length == 2 && d[0] == (isLock ? 1 : 0) && d[1] != idx)
                    {
                        e.Effects = DragDropEffects.Move;
                        bd.SetResourceReference(Border.BorderBrushProperty, "AccentBrush");
                        bd.BorderThickness = new Thickness(2);
                    }
                    else
                    {
                        e.Effects = DragDropEffects.None;
                    }
                    e.Handled = true;
                };
                tile.DragLeave += (s, e) =>
                {
                    bd.SetResourceReference(Border.BorderBrushProperty, "BorderBrush");
                    bd.BorderThickness = new Thickness(1);
                };
                tile.Drop += (s, e) =>
                {
                    bd.SetResourceReference(Border.BorderBrushProperty, "BorderBrush");
                    bd.BorderThickness = new Thickness(1);
                    var d = e.Data.GetData("YxSlideDrag") as int[];
                    if (d != null && d.Length == 2 && d[0] == (isLock ? 1 : 0) && d[1] != idx)
                    {
                        ReorderSlide(isLock, d[1], idx);
                        Tip(string.Format("已将第 {0} 张移至第 {1} 张", d[1] + 1, idx + 1));
                    }
                    e.Handled = true;
                };

                var badge = new Border
                {
                    Background = new SolidColorBrush(Color.FromArgb(165, 0, 0, 0)),
                    CornerRadius = new CornerRadius(4),
                    Padding = new Thickness(4, 0, 4, 0),
                    HorizontalAlignment = HorizontalAlignment.Left,
                    VerticalAlignment = VerticalAlignment.Bottom,
                    Margin = new Thickness(3),
                    IsHitTestVisible = false,
                    Child = new TextBlock { Text = (i + 1).ToString(), FontSize = 10, Foreground = Brushes.White },
                };
                tile.Children.Add(badge);

                var rm = new Button
                {
                    Content = "×",
                    Width = 18,
                    Height = 18,
                    FontSize = 11,
                    Padding = new Thickness(0),
                    HorizontalAlignment = HorizontalAlignment.Right,
                    VerticalAlignment = VerticalAlignment.Top,
                    Margin = new Thickness(2),
                    Background = new SolidColorBrush(Color.FromArgb(185, 20, 24, 32)),
                    Foreground = Brushes.White,
                    BorderBrush = new SolidColorBrush(Color.FromArgb(120, 255, 255, 255)),
                    Template = MakePillTemplate(9),
                    Cursor = System.Windows.Input.Cursors.Hand,
                };
                rm.Click += (s, e) =>
                {
                    e.Handled = true;
                    rawList.RemoveAt(idx);
                    if (rawList.Count == 0)
                    {
                        if (isLock) _cfg.LockSlideshowOn = false;
                        else _cfg.WallSlideshowOn = false;
                    }
                    ConfigStore.Save(_cfg);
                    if (!isLock && _cfg.WallActive) _wall.Start(_cfg);
                    SyncUiFromConfig();
                };
                tile.Children.Add(rm);
                ui.ThumbPanel.Children.Add(tile);
            }
            _syncingUi = prev;
        }

        private Border BuildLockName3DPanel()
        {
            var box = new Border
            {
                CornerRadius = new CornerRadius(10),
                BorderThickness = new Thickness(1),
                Padding = new Thickness(12, 10, 12, 10),
                Margin = new Thickness(0, 10, 0, 2),
            };
            box.SetResourceReference(Border.BackgroundProperty, "Surface2Brush");
            box.SetResourceReference(Border.BorderBrushProperty, "BorderBrush");

            var sp = new StackPanel();
            var nameRow = new WrapPanel { VerticalAlignment = VerticalAlignment.Center };
            nameRow.Children.Add(MakeLabel("锁屏 3D 旋转名字（居中正上方） "));
            _lockNameBox.Width = 220;
            _lockNameBox.Padding = new Thickness(7, 4, 7, 4);
            _lockNameBox.Margin = new Thickness(0, 0, 8, 0);
            _lockNameBox.ToolTip = "输入要在动态锁屏上 3D 旋转显示的名字、拼音或一句话，留空则不显示";
            _lockNameBox.SetResourceReference(TextBox.BackgroundProperty, "BgBaseBrush");
            _lockNameBox.SetResourceReference(TextBox.ForegroundProperty, "TextStrongBrush");
            _lockNameBox.SetResourceReference(TextBox.BorderBrushProperty, "BorderBrush");
            _lockNameBox.SetResourceReference(TextBox.CaretBrushProperty, "AccentBrush");
            _lockNameBox.KeyDown += (s, e) =>
            {
                if (e.Key == System.Windows.Input.Key.Enter) ApplyLockNameText((_lockNameBox.Text ?? "").Trim());
            };
            nameRow.Children.Add(_lockNameBox);

            var applyNameBtn = MakeBtn("应用 3D 名字", true);
            applyNameBtn.Padding = new Thickness(11, 5, 11, 5);
            applyNameBtn.FontSize = 12.5;
            applyNameBtn.Click += (s, e) => ApplyLockNameText((_lockNameBox.Text ?? "").Trim());
            nameRow.Children.Add(applyNameBtn);

            var clearNameBtn = MakeBtn("清空", false);
            clearNameBtn.Padding = new Thickness(10, 5, 10, 5);
            clearNameBtn.FontSize = 12.5;
            clearNameBtn.Click += (s, e) => ApplyLockNameText("");
            nameRow.Children.Add(clearNameBtn);
            sp.Children.Add(nameRow);

            var sizeRow = new WrapPanel { Margin = new Thickness(0, 8, 0, 0), VerticalAlignment = VerticalAlignment.Center };
            sizeRow.Children.Add(MakeLabel("3D 字体大小 "));
            var sizePresets = new object[]
            {
                new object[] { 36.0, "小 36" },
                new object[] { 56.0, "中 56" },
                new object[] { 76.0, "大 76" },
                new object[] { 96.0, "超大 96" },
            };
            foreach (object[] pr in sizePresets)
            {
                double szVal = (double)pr[0];
                var b = MakeChip((string)pr[1]);
                b.Tag = szVal;
                b.Padding = new Thickness(9, 4, 9, 4);
                b.Margin = new Thickness(0, 0, 6, 4);
                b.Click += (s, e) => SetLockNameFontSize(szVal);
                _lockNameSizeBtns.Add(b);
                sizeRow.Children.Add(b);
            }
            var sizeDownBtn = MakeBtn("A-", false);
            sizeDownBtn.Padding = new Thickness(9, 4, 9, 4);
            sizeDownBtn.FontSize = 12;
            sizeDownBtn.Click += (s, e) => SetLockNameFontSize(_cfg.LockNameFontSize - 4.0);
            var sizeUpBtn = MakeBtn("A+", false);
            sizeUpBtn.Padding = new Thickness(9, 4, 9, 4);
            sizeUpBtn.FontSize = 12;
            sizeUpBtn.Click += (s, e) => SetLockNameFontSize(_cfg.LockNameFontSize + 4.0);
            _lockNameSizeText.FontSize = 12.5;
            _lockNameSizeText.VerticalAlignment = VerticalAlignment.Center;
            _lockNameSizeText.Margin = new Thickness(4, 0, 0, 0);
            _lockNameSizeText.SetResourceReference(TextBlock.ForegroundProperty, "AccentBrush");
            sizeRow.Children.Add(sizeDownBtn);
            sizeRow.Children.Add(sizeUpBtn);
            sizeRow.Children.Add(_lockNameSizeText);
            sp.Children.Add(sizeRow);

            var speedRow = new WrapPanel { Margin = new Thickness(0, 6, 0, 0), VerticalAlignment = VerticalAlignment.Center };
            speedRow.Children.Add(MakeLabel("3D 旋转速度 "));
            var speedPresets = new object[]
            {
                new object[] { 0.0, "静止 0x" },
                new object[] { 0.5, "慢速 0.5x" },
                new object[] { 1.0, "标准 1x" },
                new object[] { 1.8, "快速 1.8x" },
                new object[] { 3.0, "疾速 3x" },
            };
            foreach (object[] spOpt in speedPresets)
            {
                double spVal = (double)spOpt[0];
                var b = MakeChip((string)spOpt[1]);
                b.Tag = spVal;
                b.Padding = new Thickness(9, 4, 9, 4);
                b.Margin = new Thickness(0, 0, 6, 4);
                b.Click += (s, e) => SetLockNameSpinSpeed(spVal);
                _lockNameSpeedBtns.Add(b);
                speedRow.Children.Add(b);
            }
            var slowBtn = MakeBtn("减速", false);
            slowBtn.Padding = new Thickness(9, 4, 9, 4);
            slowBtn.FontSize = 12;
            slowBtn.Click += (s, e) => SetLockNameSpinSpeed(Math.Round(_cfg.LockNameSpinSpeed - 0.2, 1));
            var fastBtn = MakeBtn("加速", false);
            fastBtn.Padding = new Thickness(9, 4, 9, 4);
            fastBtn.FontSize = 12;
            fastBtn.Click += (s, e) => SetLockNameSpinSpeed(Math.Round(_cfg.LockNameSpinSpeed + 0.2, 1));
            _lockNameSpeedText.FontSize = 12.5;
            _lockNameSpeedText.VerticalAlignment = VerticalAlignment.Center;
            _lockNameSpeedText.Margin = new Thickness(4, 0, 0, 0);
            _lockNameSpeedText.SetResourceReference(TextBlock.ForegroundProperty, "AccentBrush");
            speedRow.Children.Add(slowBtn);
            speedRow.Children.Add(fastBtn);
            speedRow.Children.Add(_lockNameSpeedText);
            sp.Children.Add(speedRow);

            var posRow = new WrapPanel { Margin = new Thickness(0, 6, 0, 0), VerticalAlignment = VerticalAlignment.Center };
            posRow.Children.Add(MakeLabel("3D 显示位置 "));
            var posPresets = new object[]
            {
                new object[] { 0.0, 0.0, "顶部居中" },
                new object[] { 0.0, -24.0, "极靠上" },
                new object[] { 0.0, 90.0, "偏上" },
                new object[] { -360.0, 0.0, "左上角" },
                new object[] { 360.0, 0.0, "右上角" },
                new object[] { 0.0, 580.0, "中下方" },
            };
            foreach (object[] pp in posPresets)
            {
                double px = (double)pp[0];
                double py = (double)pp[1];
                var b = MakeChip((string)pp[2]);
                b.Tag = new double[] { px, py };
                b.Padding = new Thickness(9, 4, 9, 4);
                b.Margin = new Thickness(0, 0, 6, 4);
                b.Click += (s, e) => SetLockNameOffset(px, py);
                _lockNamePosBtns.Add(b);
                posRow.Children.Add(b);
            }
            var leftBtn = MakeBtn("←", false);
            leftBtn.Padding = new Thickness(8, 4, 8, 4);
            leftBtn.FontSize = 12;
            leftBtn.ToolTip = "向左移动 30 px";
            leftBtn.Click += (s, e) => SetLockNameOffset(_cfg.LockNameOffsetX - 30.0, _cfg.LockNameOffsetY);
            var rightBtn = MakeBtn("→", false);
            rightBtn.Padding = new Thickness(8, 4, 8, 4);
            rightBtn.FontSize = 12;
            rightBtn.ToolTip = "向右移动 30 px";
            rightBtn.Click += (s, e) => SetLockNameOffset(_cfg.LockNameOffsetX + 30.0, _cfg.LockNameOffsetY);
            var upBtn = MakeBtn("↑", false);
            upBtn.Padding = new Thickness(8, 4, 8, 4);
            upBtn.FontSize = 12;
            upBtn.ToolTip = "向上移动 20 px";
            upBtn.Click += (s, e) => SetLockNameOffset(_cfg.LockNameOffsetX, _cfg.LockNameOffsetY - 20.0);
            var downBtn = MakeBtn("↓", false);
            downBtn.Padding = new Thickness(8, 4, 8, 4);
            downBtn.FontSize = 12;
            downBtn.ToolTip = "向下移动 20 px";
            downBtn.Click += (s, e) => SetLockNameOffset(_cfg.LockNameOffsetX, _cfg.LockNameOffsetY + 20.0);
            var resetPosBtn = MakeBtn("归位", false);
            resetPosBtn.Padding = new Thickness(9, 4, 9, 4);
            resetPosBtn.FontSize = 12;
            resetPosBtn.Click += (s, e) => SetLockNameOffset(0.0, 0.0);
            _lockNamePosText.FontSize = 12;
            _lockNamePosText.VerticalAlignment = VerticalAlignment.Center;
            _lockNamePosText.Margin = new Thickness(4, 0, 0, 0);
            _lockNamePosText.SetResourceReference(TextBlock.ForegroundProperty, "AccentBrush");
            posRow.Children.Add(leftBtn);
            posRow.Children.Add(rightBtn);
            posRow.Children.Add(upBtn);
            posRow.Children.Add(downBtn);
            posRow.Children.Add(resetPosBtn);
            posRow.Children.Add(_lockNamePosText);
            sp.Children.Add(posRow);

            var pvBox = new Border
            {
                Height = 98,
                Margin = new Thickness(0, 8, 0, 0),
                CornerRadius = new CornerRadius(8),
                BorderThickness = new Thickness(1),
                Background = new SolidColorBrush(Color.FromRgb(10, 14, 22)),
                ClipToBounds = true,
            };
            pvBox.SetResourceReference(Border.BorderBrushProperty, "BorderBrush");
            var pvGrid = new Grid();
            var pvTag = new TextBlock
            {
                Text = "实时 3D 效果预览",
                FontSize = 11,
                Margin = new Thickness(10, 6, 0, 0),
                HorizontalAlignment = HorizontalAlignment.Left,
                VerticalAlignment = VerticalAlignment.Top,
                IsHitTestVisible = false,
            };
            pvTag.SetResourceReference(TextBlock.ForegroundProperty, "DimBrush");
            _lockNamePreview.HorizontalAlignment = HorizontalAlignment.Center;
            _lockNamePreview.VerticalAlignment = VerticalAlignment.Center;
            _lockNamePreview.Margin = new Thickness(14, 14, 14, 6);
            pvGrid.SizeChanged += (s, e) =>
            {
                _lockNamePreview.MaxWidth = Math.Max(120.0, e.NewSize.Width - 28.0);
                _lockNamePreview.MaxHeight = Math.Max(56.0, e.NewSize.Height - 20.0);
            };
            pvGrid.Children.Add(_lockNamePreview);
            pvGrid.Children.Add(pvTag);
            pvBox.Child = pvGrid;
            sp.Children.Add(pvBox);

            box.Child = sp;
            return box;
        }

        private void ApplyLockNameText(string name)
        {
            _cfg.LockNameText = (name ?? "").Trim();
            ConfigStore.Save(_cfg);
            SyncLockNameUi();
            Tip(string.IsNullOrEmpty(_cfg.LockNameText) ? "已清空锁屏 3D 旋转名字" : ("已设置锁屏 3D 名字：" + _cfg.LockNameText));
        }

        private void SetLockNameFontSize(double size)
        {
            _cfg.LockNameFontSize = Math.Max(18.0, Math.Min(140.0, Math.Round(size)));
            ConfigStore.Save(_cfg);
            SyncLockNameUi();
            Tip("3D 名字字体大小已设为 " + ((int)_cfg.LockNameFontSize) + " px");
        }

        private void SetLockNameSpinSpeed(double speed)
        {
            _cfg.LockNameSpinSpeed = Math.Max(0.0, Math.Min(5.0, Math.Round(speed, 1)));
            ConfigStore.Save(_cfg);
            SyncLockNameUi();
            Tip(_cfg.LockNameSpinSpeed <= 0.01 ? "3D 名字旋转已设为静止" : ("3D 旋转速度已设为 " + _cfg.LockNameSpinSpeed.ToString("0.0") + "x"));
        }

        private void SetLockNameOffset(double offsetX, double offsetY)
        {
            _cfg.LockNameOffsetX = Math.Max(-900.0, Math.Min(900.0, Math.Round(offsetX)));
            _cfg.LockNameOffsetY = Math.Max(-34.0, Math.Min(900.0, Math.Round(offsetY)));
            ConfigStore.Save(_cfg);
            SyncLockNameUi();
            Tip(string.Format("3D 名字位置已调整为 X:{0:0}, Y:{1:0}", _cfg.LockNameOffsetX, _cfg.LockNameOffsetY));
        }

        private void SyncLockNamePreview()
        {
            if (_lockNamePreview == null) return;
            if (!IsVisible || WindowState == WindowState.Minimized || _pageMods.Visibility != Visibility.Visible)
            {
                _lockNamePreview.Stop();
                return;
            }
            string previewText = string.IsNullOrWhiteSpace(_cfg.LockNameText) ? "" : _cfg.LockNameText;
            _lockNamePreview.Configure(previewText, _cfg.LockNameFontSize, _cfg.LockNameSpinSpeed, _cfg.Theme, _cfg.FontKey, _cfg.CustomTextColor);
        }

        private void SyncLockNameUi()
        {
            bool prev = _syncingUi;
            _syncingUi = true;
            _lockNameBox.Text = _cfg.LockNameText ?? "";
            double sz = Math.Max(18.0, Math.Min(140.0, _cfg.LockNameFontSize));
            double spd = Math.Max(0.0, Math.Min(5.0, _cfg.LockNameSpinSpeed));
            foreach (var b in _lockNameSizeBtns) UpdateChipVisual(b, Math.Abs((double)b.Tag - sz) < 0.5);
            foreach (var b in _lockNameSpeedBtns) UpdateChipVisual(b, Math.Abs((double)b.Tag - spd) < 0.05);
            double ox = Math.Max(-900.0, Math.Min(900.0, _cfg.LockNameOffsetX));
            double oy = Math.Max(-34.0, Math.Min(900.0, _cfg.LockNameOffsetY));
            foreach (var b in _lockNamePosBtns)
            {
                var pt = b.Tag as double[];
                bool match = pt != null && Math.Abs(pt[0] - ox) < 1.0 && Math.Abs(pt[1] - oy) < 1.0;
                UpdateChipVisual(b, match);
            }
            _lockNameSizeText.Text = string.Format("{0:0} px", sz);
            _lockNameSpeedText.Text = spd <= 0.01 ? "静止" : string.Format("{0:0.0}x", spd);
            _lockNamePosText.Text = string.Format("偏移 X:{0:0}, Y:{1:0}", ox, oy);
            SyncLockNamePreview();
            _syncingUi = prev;
        }

        private void RefreshFingerprintStatusAsync()
        {
            Task.Run(() => FingerprintHelper.ProbeStatus()).ContinueWith(t =>
            {
                if (t.IsFaulted || t.Result == null) return;
                var st = t.Result;
                Dispatcher.BeginInvoke(new Action(() =>
                {
                    _fpStatText.Text = st.Summary ?? "";
                    _fpStatText.SetResourceReference(TextBlock.ForegroundProperty, st.Available ? "AccentBrush" : "MutedBrush");
                }));
            });
        }

        private void SyncLockTimeUi()
        {
            foreach (var b in _autoLockBtns)
            {
                UpdateChipVisual(b, (int)b.Tag == _cfg.AutoLockMin);
            }
            _customMinBox.Text = _cfg.AutoLockMin > 0 ? _cfg.AutoLockMin.ToString() : "";
            _lockStat.Text = _cfg.AutoLockMin > 0 ? ("当前：无操作 " + _cfg.AutoLockMin + " 分钟后自动进入动态锁屏") : "当前：永久不自动跳转";
        }

        private void SyncAppearanceChips()
        {
            foreach (var b in _themeBtns) UpdateChipVisual(b, (string)b.Tag == _cfg.Theme);
            foreach (var b in _fontBtns) UpdateChipVisual(b, (string)b.Tag == _cfg.FontKey);
            foreach (var b in _colorPresetBtns) UpdateChipVisual(b, string.Equals((string)b.Tag, _cfg.CustomTextColor, StringComparison.OrdinalIgnoreCase));
            foreach (var g in _glowLabels) g.SetThemeAndFont(_cfg.Theme, _cfg.FontKey, _cfg.CustomTextColor);
            foreach (var g in _previewGlows) g.SetThemeAndFont((string)g.Tag, _cfg.FontKey);
            SyncLockNamePreview();

            ThemeManager.Palette fp;
            Color custom;
            if (!string.IsNullOrEmpty(_cfg.CustomTextColor) && ThemeManager.Palettes.TryGetValue(_cfg.CustomTextColor, out fp))
            {
                _colorSwatch.Background = new SolidColorBrush(fp.GlowCore);
                _colorSwatch.BorderBrush = new SolidColorBrush(fp.GlowStroke);
                _colorStatText.Text = "当前独立字体样式：" + fp.Name;
            }
            else if (ThemeManager.TryParseColor(_cfg.CustomTextColor, out custom))
            {
                _colorSwatch.Background = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#08090B"));
                _colorSwatch.BorderBrush = new SolidColorBrush(custom);
                _colorStatText.Text = "当前自定义全部字体颜色（黑芯 + " + _cfg.CustomTextColor + " 描边晕光）";
            }
            else
            {
                var pal = ThemeManager.GetPalette(_cfg.Theme);
                _colorSwatch.Background = new SolidColorBrush(pal.GlowCore);
                _colorSwatch.BorderBrush = new SolidColorBrush(pal.GlowStroke);
                _colorStatText.Text = "当前：跟随主题配色（" + pal.Name + "）";
            }
        }

        private void SyncMusicUi()
        {
            bool prevSync = _syncingUi;
            _syncingUi = true;
            _musicToggleBtn.Content = _cfg.MusicOn ? "暂停" : "播放";
            SelectFitItem(_musicModeBox, string.IsNullOrEmpty(_cfg.MusicMode) ? "list" : _cfg.MusicMode);
            _musicVolSlider.Value = _cfg.MusicVolume;
            _syncingUi = prevSync;

            string cur = _music.CurrentTrack;
            if (_cfg.Musics.Count == 0)
            {
                _musicNowLabel.Text = "暂无歌曲";
            }
            else if (!string.IsNullOrEmpty(cur))
            {
                _musicNowLabel.Text = (_cfg.MusicOn ? "正在播放：" : "当前曲目（已暂停）：")
                    + System.IO.Path.GetFileName(cur) + "  (" + (_music.CurrentIndex + 1) + " / " + _cfg.Musics.Count + ")";
            }
            else
            {
                _musicNowLabel.Text = "共 " + _cfg.Musics.Count + " 首曲目";
            }

            _musicListPanel.Children.Clear();
            for (int i = 0; i < _cfg.Musics.Count; i++)
            {
                int idx = i;
                bool isCur = !string.IsNullOrEmpty(cur) && string.Equals(_cfg.Musics[i], cur, StringComparison.OrdinalIgnoreCase);

                var rowWrap = new Border
                {
                    CornerRadius = new CornerRadius(6),
                    Padding = new Thickness(8, 4, 4, 4),
                    Margin = new Thickness(0, 2, 0, 2),
                };
                if (isCur) rowWrap.SetResourceReference(Border.BackgroundProperty, "SurfaceHoverBrush");

                var row = new DockPanel();
                var rm = MakeBtn("移除", false);
                rm.Padding = new Thickness(10, 3, 10, 3);
                rm.Margin = new Thickness(8, 0, 0, 0);
                rm.Click += (s, e) => { _cfg.Musics.RemoveAt(idx); ConfigStore.Save(_cfg); _music.Apply(_cfg); SyncMusicUi(); };
                DockPanel.SetDock(rm, Dock.Right);
                row.Children.Add(rm);

                var lbl = new TextBlock
                {
                    Text = (isCur ? "▶ " : ((idx + 1) + ". ")) + System.IO.Path.GetFileName(_cfg.Musics[i]),
                    VerticalAlignment = VerticalAlignment.Center,
                    TextTrimming = TextTrimming.CharacterEllipsis,
                    Cursor = System.Windows.Input.Cursors.Hand,
                    FontWeight = isCur ? FontWeights.SemiBold : FontWeights.Normal,
                };
                lbl.SetResourceReference(TextBlock.ForegroundProperty, isCur ? "AccentBrush" : "TextBrush");
                lbl.MouseLeftButtonDown += (s, e) => _music.PlayAt(idx, _cfg);
                row.Children.Add(lbl);

                rowWrap.Child = row;
                _musicListPanel.Children.Add(rowWrap);
            }
        }

        private void SyncHistoryUi()
        {
            _historyPanel.Children.Clear();
            if (_cfg.History.Count == 0)
            {
                _historyPanel.Children.Add(MakeHint("暂无记录。点击“应用为桌面壁纸”后会记录在这里。"));
                return;
            }
            foreach (var item in _cfg.History)
            {
                var h = item;
                bool exists = !string.IsNullOrEmpty(h.File) && File.Exists(h.File);

                var rowBorder = new Border { BorderThickness = new Thickness(0, 0, 0, 1), Padding = new Thickness(0, 8, 0, 8) };
                rowBorder.SetResourceReference(Border.BorderBrushProperty, "BorderBrush");
                var row = new Grid();
                row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(114) });
                row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

                var thumbBorder = new Border
                {
                    Width = 104,
                    Height = 60,
                    CornerRadius = new CornerRadius(7),
                    Background = Brushes.Black,
                    BorderThickness = new Thickness(1),
                    ClipToBounds = true,
                };
                thumbBorder.SetResourceReference(Border.BorderBrushProperty, "BorderBrush");
                if (!exists)
                {
                    var miss = new TextBlock { Text = "文件丢失", FontSize = 12, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
                    miss.SetResourceReference(TextBlock.ForegroundProperty, "DimBrush");
                    thumbBorder.Child = miss;
                }
                else
                {
                    var img = new Image { Stretch = Stretch.UniformToFill };
                    thumbBorder.Child = img;
                    Task.Run(() => Win32.GetThumbnail(h.File, 208, 120)).ContinueWith(t =>
                    {
                        if (t.Result != null) Dispatcher.BeginInvoke(new Action(() => img.Source = t.Result));
                    });
                }
                Grid.SetColumn(thumbBorder, 0);
                row.Children.Add(thumbBorder);

                bool isLockItem = h.Target == "lock";
                var meta = new StackPanel { Margin = new Thickness(10, 0, 10, 0), VerticalAlignment = VerticalAlignment.Center };
                var titleRow = new StackPanel { Orientation = Orientation.Horizontal };
                var tagBorder = new Border
                {
                    CornerRadius = new CornerRadius(5),
                    BorderThickness = new Thickness(1),
                    Padding = new Thickness(6, 1, 6, 1),
                    Margin = new Thickness(0, 0, 8, 0),
                    VerticalAlignment = VerticalAlignment.Center,
                };
                tagBorder.SetResourceReference(Border.BackgroundProperty, "Surface2Brush");
                tagBorder.SetResourceReference(Border.BorderBrushProperty, "BorderBrush");
                var tagTxt = new TextBlock { Text = isLockItem ? "动态锁屏" : "桌面壁纸", FontSize = 11 };
                tagTxt.SetResourceReference(TextBlock.ForegroundProperty, "AccentBrush");
                tagBorder.Child = tagTxt;
                titleRow.Children.Add(tagBorder);

                var title = new TextBlock { Text = System.IO.Path.GetFileName(h.File ?? ""), FontWeight = FontWeights.SemiBold, TextTrimming = TextTrimming.CharacterEllipsis, VerticalAlignment = VerticalAlignment.Center };
                title.SetResourceReference(TextBlock.ForegroundProperty, "TextStrongBrush");
                titleRow.Children.Add(title);

                var dt = DateTimeOffset.FromUnixTimeMilliseconds(h.Time).LocalDateTime.ToString("yyyy/M/d HH:mm:ss");
                var desc = dt + " · " + (h.MediaType == "video" ? "视频" : "图片") + " · " + h.Fit + (h.MediaType == "video" ? (h.Muted ? " · 静音" : " · 音量" + h.Volume.ToString("0.0")) : "");
                var sub = new TextBlock { Text = desc, FontSize = 12, Margin = new Thickness(0, 3, 0, 0) };
                sub.SetResourceReference(TextBlock.ForegroundProperty, "MutedBrush");
                meta.Children.Add(titleRow);
                meta.Children.Add(sub);
                Grid.SetColumn(meta, 1);
                row.Children.Add(meta);

                var btns = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
                var restoreWall = MakeBtn("恢复为壁纸", !isLockItem);
                restoreWall.IsEnabled = exists;
                restoreWall.Click += (s, e) =>
                {
                    _cfg.File = h.File;
                    _cfg.MediaType = MediaKinds.Detect(h.File);
                    _cfg.WallSlideshowOn = false;
                    _cfg.Fit = h.Fit;
                    _cfg.Muted = h.Muted;
                    _cfg.Volume = h.Volume;
                    _cfg.Autostart = h.Autostart;
                    _cfg.WallActive = true;
                    ConfigStore.Save(_cfg);
                    ConfigStore.SetAutostart(_cfg.Autostart);
                    _wall.Start(_cfg);
                    SyncUiFromConfig();
                    Tip("已恢复并应用为桌面壁纸");
                };
                var restoreLock = MakeBtn("恢复为锁屏", isLockItem);
                restoreLock.IsEnabled = exists;
                restoreLock.Click += (s, e) =>
                {
                    _cfg.LockFile = h.File;
                    _cfg.LockMediaType = MediaKinds.Detect(h.File);
                    _cfg.LockSlideshowOn = false;
                    _cfg.LockFit = h.Fit;
                    _cfg.LockMuted = h.Muted;
                    _cfg.LockVolume = h.Volume;
                    ConfigStore.Save(_cfg);
                    SyncUiFromConfig();
                    Tip("已恢复并应用为动态锁屏媒体");
                };
                var del = MakeBtn("删除", false);
                del.Click += (s, e) => { _cfg.History.Remove(h); ConfigStore.Save(_cfg); SyncHistoryUi(); };
                btns.Children.Add(restoreWall);
                btns.Children.Add(restoreLock);
                btns.Children.Add(del);
                Grid.SetColumn(btns, 2);
                row.Children.Add(btns);

                rowBorder.Child = row;
                _historyPanel.Children.Add(rowBorder);
            }
        }

        private Border MakeCard(string title, UIElement body)
        {
            var card = new Border
            {
                CornerRadius = new CornerRadius(14),
                BorderThickness = new Thickness(1),
                Padding = new Thickness(16, 14, 16, 14),
                Margin = new Thickness(0, 0, 0, 14),
            };
            card.SetResourceReference(Border.BackgroundProperty, "SurfaceBrush");
            card.SetResourceReference(Border.BorderBrushProperty, "BorderBrush");

            var sp = new StackPanel();
            var h2 = new GlowTextControl(title, 16, FontWeights.Bold, 0.72);
            h2.HorizontalAlignment = HorizontalAlignment.Left;
            h2.Margin = new Thickness(0, 0, 0, 10);
            _glowLabels.Add(h2);
            sp.Children.Add(h2);
            sp.Children.Add(body);
            card.Child = sp;
            return card;
        }

        private Button MakeBtn(string text, bool primary)
        {
            var b = new Button { Content = text };
            StyleBtn(b, primary);
            return b;
        }

        private void StyleBtn(Button b, bool primary)
        {
            b.Padding = new Thickness(14, 7, 14, 7);
            b.Margin = new Thickness(0, 3, 8, 3);
            b.FontSize = 13.5;
            b.Cursor = System.Windows.Input.Cursors.Hand;
            b.Template = MakePillTemplate(9);
            b.SetResourceReference(Button.BackgroundProperty, "BtnBgBrush");
            b.SetResourceReference(Button.ForegroundProperty, "TextStrongBrush");
            b.SetResourceReference(Button.BorderBrushProperty, primary ? "BorderStrongBrush" : "BorderBrush");
            if (primary) b.FontWeight = FontWeights.SemiBold;
        }

        private Button MakeChip(object content)
        {
            var b = new Button
            {
                Content = content,
                Padding = new Thickness(12, 6, 12, 6),
                Margin = new Thickness(0, 3, 8, 3),
                FontSize = 13,
                Cursor = System.Windows.Input.Cursors.Hand,
                Template = MakePillTemplate(9),
            };
            UpdateChipVisual(b, false);
            return b;
        }

        private void UpdateChipVisual(Button b, bool on)
        {
            b.SetResourceReference(Button.BackgroundProperty, on ? "SurfaceHoverBrush" : "Surface2Brush");
            b.SetResourceReference(Button.BorderBrushProperty, on ? "BorderStrongBrush" : "BorderBrush");
            b.SetResourceReference(Button.ForegroundProperty, on ? "TextStrongBrush" : "TextBrush");
            b.FontWeight = on ? FontWeights.SemiBold : FontWeights.Normal;
        }

        private TextBlock MakeLabel(string text)
        {
            var t = new TextBlock { Text = text, VerticalAlignment = VerticalAlignment.Center };
            t.SetResourceReference(TextBlock.ForegroundProperty, "TextBrush");
            return t;
        }

        private TextBlock MakeHint(string text)
        {
            var t = new TextBlock { Text = text, FontSize = 12.5, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 8, 0, 0) };
            t.SetResourceReference(TextBlock.ForegroundProperty, "DimBrush");
            return t;
        }

        private ControlTemplate MakePillTemplate(double radius)
        {
            var tpl = new ControlTemplate(typeof(Button));
            var bd = new FrameworkElementFactory(typeof(Border));
            bd.SetValue(Border.CornerRadiusProperty, new CornerRadius(radius));
            bd.SetValue(Border.BorderThicknessProperty, new Thickness(1));
            bd.SetValue(Border.PaddingProperty, new TemplateBindingExtension(Button.PaddingProperty));
            bd.SetValue(Border.BackgroundProperty, new TemplateBindingExtension(Button.BackgroundProperty));
            bd.SetValue(Border.BorderBrushProperty, new TemplateBindingExtension(Button.BorderBrushProperty));

            var cp = new FrameworkElementFactory(typeof(ContentPresenter));
            cp.SetValue(ContentPresenter.HorizontalAlignmentProperty, HorizontalAlignment.Center);
            cp.SetValue(ContentPresenter.VerticalAlignmentProperty, VerticalAlignment.Center);
            bd.AppendChild(cp);
            tpl.VisualTree = bd;
            return tpl;
        }

        private void ApplyControlStyles()
        {
            const string comboXaml =
                "<Style xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml' TargetType='ComboBox'>" +
                "<Setter Property='Foreground' Value='{DynamicResource TextStrongBrush}'/>" +
                "<Setter Property='Background' Value='{DynamicResource Surface2Brush}'/>" +
                "<Setter Property='BorderBrush' Value='{DynamicResource BorderBrush}'/>" +
                "<Setter Property='MinHeight' Value='28'/>" +
                "<Setter Property='Cursor' Value='Hand'/>" +
                "<Setter Property='Template'><Setter.Value><ControlTemplate TargetType='ComboBox'><Grid>" +
                "<ToggleButton IsChecked='{Binding IsDropDownOpen, Mode=TwoWay, RelativeSource={RelativeSource TemplatedParent}}' Focusable='False' ClickMode='Press' Foreground='{TemplateBinding Foreground}' Background='{TemplateBinding Background}' BorderBrush='{TemplateBinding BorderBrush}'>" +
                "<ToggleButton.Template><ControlTemplate TargetType='ToggleButton'>" +
                "<Border Background='{TemplateBinding Background}' BorderBrush='{TemplateBinding BorderBrush}' BorderThickness='1' CornerRadius='7' Padding='10,5,10,5' TextElement.Foreground='{DynamicResource TextStrongBrush}'>" +
                "<Grid><Grid.ColumnDefinitions><ColumnDefinition Width='*'/><ColumnDefinition Width='Auto'/></Grid.ColumnDefinitions>" +
                "<ContentPresenter Grid.Column='0' Content='{Binding SelectionBoxItem, RelativeSource={RelativeSource AncestorType=ComboBox}}' ContentTemplate='{Binding SelectionBoxItemTemplate, RelativeSource={RelativeSource AncestorType=ComboBox}}' TextElement.Foreground='{DynamicResource TextStrongBrush}' VerticalAlignment='Center' HorizontalAlignment='Left'/>" +
                "<TextBlock Grid.Column='1' Text='▾' Margin='8,0,0,0' Foreground='{DynamicResource AccentBrush}' VerticalAlignment='Center'/></Grid></Border>" +
                "</ControlTemplate></ToggleButton.Template></ToggleButton>" +
                "<Popup IsOpen='{TemplateBinding IsDropDownOpen}' Placement='Bottom' AllowsTransparency='True' Focusable='False' PopupAnimation='Fade'>" +
                "<Border Background='{DynamicResource Surface2Brush}' BorderBrush='{DynamicResource BorderStrongBrush}' BorderThickness='1' CornerRadius='7' Margin='0,2,0,0' MinWidth='{TemplateBinding ActualWidth}'>" +
                "<ScrollViewer MaxHeight='220'><ItemsPresenter/></ScrollViewer></Border></Popup>" +
                "</Grid></ControlTemplate></Setter.Value></Setter></Style>";

            const string itemXaml =
                "<Style xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml' TargetType='ComboBoxItem'>" +
                "<Setter Property='Foreground' Value='{DynamicResource TextBrush}'/>" +
                "<Setter Property='Background' Value='Transparent'/>" +
                "<Setter Property='Padding' Value='10,7,10,7'/>" +
                "<Setter Property='Cursor' Value='Hand'/>" +
                "<Setter Property='Template'><Setter.Value><ControlTemplate TargetType='ComboBoxItem'>" +
                "<Border x:Name='Bd' Background='{TemplateBinding Background}' Padding='{TemplateBinding Padding}' TextElement.Foreground='{TemplateBinding Foreground}'><ContentPresenter/></Border>" +
                "<ControlTemplate.Triggers><Trigger Property='IsHighlighted' Value='True'>" +
                "<Setter TargetName='Bd' Property='Background' Value='{DynamicResource SurfaceHoverBrush}'/>" +
                "<Setter Property='Foreground' Value='{DynamicResource TextStrongBrush}'/>" +
                "</Trigger></ControlTemplate.Triggers></ControlTemplate></Setter.Value></Setter></Style>";

            const string checkXaml =
                "<Style xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml' TargetType='CheckBox'>" +
                "<Setter Property='Foreground' Value='{DynamicResource TextBrush}'/>" +
                "<Setter Property='Cursor' Value='Hand'/>" +
                "<Setter Property='Template'><Setter.Value><ControlTemplate TargetType='CheckBox'>" +
                "<StackPanel Orientation='Horizontal' VerticalAlignment='Center'>" +
                "<Border Width='16' Height='16' CornerRadius='4' BorderThickness='1' Background='{DynamicResource Surface2Brush}' BorderBrush='{DynamicResource BorderStrongBrush}' Margin='0,0,7,0' VerticalAlignment='Center'>" +
                "<TextBlock x:Name='Mark' Text='✓' FontSize='11' FontWeight='Bold' Foreground='{DynamicResource AccentBrush}' HorizontalAlignment='Center' VerticalAlignment='Center' Visibility='Collapsed'/></Border>" +
                "<ContentPresenter VerticalAlignment='Center'/></StackPanel>" +
                "<ControlTemplate.Triggers><Trigger Property='IsChecked' Value='True'><Setter TargetName='Mark' Property='Visibility' Value='Visible'/></Trigger></ControlTemplate.Triggers>" +
                "</ControlTemplate></Setter.Value></Setter></Style>";

            Resources[typeof(ComboBox)] = (Style)System.Windows.Markup.XamlReader.Parse(comboXaml);
            Resources[typeof(ComboBoxItem)] = (Style)System.Windows.Markup.XamlReader.Parse(itemXaml);
            Resources[typeof(CheckBox)] = (Style)System.Windows.Markup.XamlReader.Parse(checkXaml);
        }
    }
}
