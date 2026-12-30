using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Forms = System.Windows.Forms;

namespace YxLiveWallpaper
{
    public sealed class ScrimOverlayForm : Forms.Form
    {
        protected override bool ShowWithoutActivation { get { return true; } }

        protected override Forms.CreateParams CreateParams
        {
            get
            {
                var cp = base.CreateParams;
                cp.ExStyle |= Win32.WS_EX_TOOLWINDOW | Win32.WS_EX_NOACTIVATE | Win32.WS_EX_TRANSPARENT | Win32.WS_EX_LAYERED;
                return cp;
            }
        }

        public ScrimOverlayForm()
        {
            FormBorderStyle = Forms.FormBorderStyle.None;
            ShowInTaskbar = false;
            BackColor = System.Drawing.Color.Black;
            StartPosition = Forms.FormStartPosition.Manual;
            Location = new System.Drawing.Point(-32000, -32000);
            Size = new System.Drawing.Size(1, 1);
        }
    }

    public class WallpaperForm : Forms.Form
    {
        public readonly System.Drawing.Rectangle PhysBounds;
        private readonly Forms.Panel _videoHost = new Forms.Panel { Dock = Forms.DockStyle.Fill, BackColor = System.Drawing.Color.Black, Visible = false };
        private readonly MpvPlayer _mpv = new MpvPlayer();
        private ScrimOverlayForm _scrimForm;
        private double _scrimOpacity;
        private System.Drawing.Image _img;
        private Forms.Timer _gifTimer;
        private PreFittedSlide _curSlide;
        private PreFittedSlide _prevSlide;
        private Forms.Timer _transTimer;
        private DateTime _transStart;
        private double _transProgress = 1.0;
        private string _transEffect = "fade";
        private int _slideEpoch;
        private string _curFile = "";
        private string _curMediaType = "";
        private string _curImgFile = "";
        private string _fit = "cover";

        public string CurrentFile { get { return _curFile; } }
        public string CurrentMediaType { get { return _curMediaType; } }
        public bool IsVideoReady { get { return _curSlide != null || !MediaKinds.UsesMpv(_curFile, _curMediaType) || _mpv.IsFrameReady(); } }
        public void SetPaused(bool paused) { _mpv.SetPause(paused); }

        protected override bool ShowWithoutActivation { get { return true; } }

        protected override Forms.CreateParams CreateParams
        {
            get
            {
                var cp = base.CreateParams;
                cp.ExStyle |= Win32.WS_EX_TOOLWINDOW | Win32.WS_EX_NOACTIVATE;
                return cp;
            }
        }

        public WallpaperForm(System.Drawing.Rectangle physBounds)
        {
            PhysBounds = physBounds;
            FormBorderStyle = Forms.FormBorderStyle.None;
            ShowInTaskbar = false;
            BackColor = System.Drawing.Color.Black;
            StartPosition = Forms.FormStartPosition.Manual;
            Location = new System.Drawing.Point(-32000, -32000);
            Size = new System.Drawing.Size(1, 1);
            SetStyle(Forms.ControlStyles.AllPaintingInWmPaint | Forms.ControlStyles.UserPaint | Forms.ControlStyles.OptimizedDoubleBuffer, true);
            Controls.Add(_videoHost);
        }

        public bool ShowAndAttach()
        {
            // Must call Form.Show() BEFORE AttachToWorkerW; otherwise SetVisibleCore
            // detaches the TopLevel form back into WinForms's hidden ParkingWindow.
            if (!Visible) Show();
            bool ok = Win32.AttachToWorkerW(Handle, PhysBounds);
            if (ok) UpdateScrimLayer();
            return ok;
        }

        public void SetScrim(double scrim)
        {
            _scrimOpacity = Math.Max(0.0, Math.Min(0.90, scrim));
            UpdateScrimLayer();
        }

        private void UpdateScrimLayer()
        {
            byte alpha = (byte)Math.Round(_scrimOpacity * 255.0);
            if (alpha <= 1)
            {
                if (_scrimForm != null && !_scrimForm.IsDisposed) _scrimForm.Visible = false;
                return;
            }
            if (!IsHandleCreated) return;
            if (_scrimForm == null || _scrimForm.IsDisposed)
            {
                _scrimForm = new ScrimOverlayForm();
                _scrimForm.Show();
                int st = Win32.GetWindowLong(_scrimForm.Handle, Win32.GWL_STYLE);
                Win32.SetWindowLong(_scrimForm.Handle, Win32.GWL_STYLE, (st & ~Win32.WS_POPUP) | Win32.WS_CHILD);
                int ex = Win32.GetWindowLong(_scrimForm.Handle, Win32.GWL_EXSTYLE);
                Win32.SetWindowLong(_scrimForm.Handle, Win32.GWL_EXSTYLE, (ex & ~Win32.WS_EX_APPWINDOW) | Win32.WS_EX_TOOLWINDOW | Win32.WS_EX_NOACTIVATE | Win32.WS_EX_TRANSPARENT | Win32.WS_EX_LAYERED);
                Win32.SetParent(_scrimForm.Handle, Handle);
            }
            Win32.SetLayeredWindowAttributes(_scrimForm.Handle, 0, alpha, Win32.LWA_ALPHA);
            Win32.SetWindowPos(_scrimForm.Handle, IntPtr.Zero, 0, 0, PhysBounds.Width, PhysBounds.Height,
                Win32.SWP_NOACTIVATE | Win32.SWP_FRAMECHANGED | Win32.SWP_SHOWWINDOW);
        }

        public void ApplyMedia(string file, string mediaType, string fit, bool muted, double volume)
        {
            _slideEpoch++;
            ClearSlides();
            _curFile = file ?? "";
            _curMediaType = mediaType ?? "";
            _fit = string.IsNullOrEmpty(fit) ? "cover" : fit;
            if (MediaKinds.UsesMpv(file, mediaType))
            {
                ClearImage();
                _videoHost.Visible = true;
                _mpv.Start(_videoHost.Handle, file, _fit, muted, volume);
                UpdateScrimLayer();
                return;
            }

            _videoHost.Visible = false;

            if (!string.Equals(_curImgFile, file, StringComparison.OrdinalIgnoreCase) || _img == null)
            {
                System.Drawing.Image nextImg = null;
                Forms.Timer nextTimer = null;
                try
                {
                    byte[] bytes = File.ReadAllBytes(file);
                    var ms = new MemoryStream(bytes);
                    nextImg = System.Drawing.Image.FromStream(ms);
                    if (System.Drawing.ImageAnimator.CanAnimate(nextImg))
                    {
                        System.Drawing.ImageAnimator.Animate(nextImg, (s, e) => { });
                        nextTimer = new Forms.Timer { Interval = 33 };
                        nextTimer.Tick += (s, e) => { try { System.Drawing.ImageAnimator.UpdateFrames(_img); Invalidate(); } catch { } };
                        nextTimer.Start();
                    }
                }
                catch { if (nextImg != null) nextImg.Dispose(); nextImg = null; }
                ClearImage();
                _img = nextImg;
                _gifTimer = nextTimer;
                _curImgFile = _img != null ? file : "";
            }
            Invalidate();
            Update();
            _mpv.Stop();
            UpdateScrimLayer();
        }

        public void ApplySlide(string file, string fit, string effect, bool animate)
        {
            if (string.IsNullOrEmpty(file) || !File.Exists(file)) return;
            _fit = string.IsNullOrEmpty(fit) ? "cover" : fit;
            _videoHost.Visible = false;
            ClearImage();

            int epoch = ++_slideEpoch;
            int w = Math.Max(1, PhysBounds.Width);
            int h = Math.Max(1, PhysBounds.Height);
            string resolved = TransitionKinds.Resolve(effect);

            if (!animate || _curSlide == null)
            {
                var next = PreFittedSlide.Create(file, _fit, w, h);
                if (next == null) return;
                StopTransTimer();
                if (_prevSlide != null) { _prevSlide.Dispose(); _prevSlide = null; }
                if (_curSlide != null) { _curSlide.Dispose(); }
                _curSlide = next;
                _curFile = file;
                _curMediaType = "image";
                _transProgress = 1.0;
                Invalidate();
                Update();
                _mpv.Stop();
                UpdateScrimLayer();
                return;
            }

            if (string.Equals(_curFile, file, StringComparison.OrdinalIgnoreCase) && string.Equals(_curSlide.Fit, _fit, StringComparison.OrdinalIgnoreCase))
            {
                return;
            }

            string fCopy = file;
            string fitCopy = _fit;
            Task.Run(() => PreFittedSlide.Create(fCopy, fitCopy, w, h)).ContinueWith(t =>
            {
                var next = t.Result;
                if (next == null) return;
                if (IsDisposed || epoch != _slideEpoch) { next.Dispose(); return; }
                try
                {
                    BeginInvoke(new Action(() =>
                    {
                        if (IsDisposed || epoch != _slideEpoch) { next.Dispose(); return; }
                        StopTransTimer();
                        if (_prevSlide != null) { _prevSlide.Dispose(); _prevSlide = null; }
                        _prevSlide = _curSlide;
                        _curSlide = next;
                        _curFile = fCopy;
                        _curMediaType = "image";
                        _transEffect = resolved;
                        _transProgress = 0.0;
                        _transStart = DateTime.UtcNow;

                        _transTimer = new Forms.Timer { Interval = 16 };
                        _transTimer.Tick += (ts, te) =>
                        {
                            if (IsDisposed) { StopTransTimer(); return; }
                            double p = (DateTime.UtcNow - _transStart).TotalMilliseconds / 720.0;
                            if (p >= 1.0)
                            {
                                _transProgress = 1.0;
                                StopTransTimer();
                                if (_prevSlide != null) { _prevSlide.Dispose(); _prevSlide = null; }
                                Invalidate();
                                Update();
                                return;
                            }
                            _transProgress = p;
                            Invalidate();
                            Update();
                        };
                        _transTimer.Start();
                        Invalidate();
                        Update();
                        _mpv.Stop();
                        UpdateScrimLayer();
                    }));
                }
                catch { next.Dispose(); }
            });
        }

        private void StopTransTimer()
        {
            if (_transTimer != null)
            {
                _transTimer.Stop();
                _transTimer.Dispose();
                _transTimer = null;
            }
        }

        private void ClearSlides()
        {
            StopTransTimer();
            if (_prevSlide != null) { _prevSlide.Dispose(); _prevSlide = null; }
            if (_curSlide != null) { _curSlide.Dispose(); _curSlide = null; }
            _transProgress = 1.0;
        }

        protected override void OnPaintBackground(Forms.PaintEventArgs e)
        {
            if (_curSlide != null || (_img == null && _mpv.IsAlive)) return;
            base.OnPaintBackground(e);
        }

        protected override void OnPaint(Forms.PaintEventArgs e)
        {
            if (_curSlide != null)
            {
                SlideGdiRenderer.PaintTransition(e.Graphics, ClientSize.Width, ClientSize.Height, _prevSlide, _curSlide, _transEffect, _transProgress);
                return;
            }
            if (_img == null)
            {
                if (!_mpv.IsAlive) e.Graphics.Clear(System.Drawing.Color.Black);
                return;
            }
            e.Graphics.Clear(System.Drawing.Color.Black);
            e.Graphics.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic;
            int cw = ClientSize.Width, ch = ClientSize.Height;
            int iw = Math.Max(1, _img.Width), ih = Math.Max(1, _img.Height);
            if (_fit == "fill")
            {
                e.Graphics.DrawImage(_img, 0, 0, cw, ch);
                return;
            }
            double scale = (_fit == "contain")
                ? Math.Min((double)cw / iw, (double)ch / ih)
                : Math.Max((double)cw / iw, (double)ch / ih);
            float dw = (float)(iw * scale), dh = (float)(ih * scale);
            e.Graphics.DrawImage(_img, (cw - dw) / 2f, (ch - dh) / 2f, dw, dh);
        }

        private void ClearImage()
        {
            if (_gifTimer != null) { _gifTimer.Stop(); _gifTimer.Dispose(); _gifTimer = null; }
            if (_img != null)
            {
                try { System.Drawing.ImageAnimator.StopAnimate(_img, (s, e) => { }); } catch { }
                _img.Dispose();
                _img = null;
            }
            _curImgFile = "";
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                _slideEpoch++;
                ClearSlides();
                ClearImage();
                if (_scrimForm != null && !_scrimForm.IsDisposed)
                {
                    try { _scrimForm.Close(); _scrimForm.Dispose(); } catch { }
                    _scrimForm = null;
                }
            }
            base.Dispose(disposing);
            if (disposing) _mpv.Dispose();
        }
    }

    public class WallpaperManager
    {
        private readonly List<WallpaperForm> _wins = new List<WallpaperForm>();
        private readonly List<WallpaperForm> _retiringWins = new List<WallpaperForm>();
        private DispatcherTimer _swapTimer;
        private DispatcherTimer _slideTimer;
        private AppConfig _slideCfg;
        private int _slideIndex;

        public event Action<string> SlideChanged;

        public bool IsRunning { get { return _wins.Count > 0; } }
        public int CurrentSlideIndex { get { return _slideIndex; } }

        public bool AreVideosReady()
        {
            if (_wins.Count == 0) return true;
            foreach (var w in _wins)
            {
                if (!w.IsDisposed && !w.IsVideoReady) return false;
            }
            return true;
        }

        public void Start(AppConfig cfg)
        {
            StopSlideTimer();
            if (cfg.WallSlideshowOn)
            {
                var slides = cfg.GetValidWallSlides();
                if (slides.Count == 0)
                {
                    Stop();
                    return;
                }
                _slideCfg = cfg;
                _slideIndex = ((_slideIndex % slides.Count) + slides.Count) % slides.Count;
                ShowSlideFile(slides[_slideIndex], cfg, animate: _wins.Count > 0);
                if (slides.Count > 1)
                {
                    int sec = Math.Max(2, cfg.WallSlideIntervalSec);
                    _slideTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(sec) };
                    _slideTimer.Tick += (s, e) => NextSlide(cfg);
                    _slideTimer.Start();
                }
                return;
            }

            if (string.IsNullOrEmpty(cfg.File) || !File.Exists(cfg.File))
            {
                Stop();
                return;
            }

            var screens = Forms.Screen.AllScreens;
            bool sameSource = _wins.Count == screens.Length;
            if (sameSource)
            {
                for (int i = 0; i < screens.Length; i++)
                {
                    var w = _wins[i];
                    if (w.IsDisposed
                        || !string.Equals(w.CurrentFile, cfg.File, StringComparison.OrdinalIgnoreCase)
                        || !string.Equals(w.CurrentMediaType, cfg.MediaType, StringComparison.OrdinalIgnoreCase)
                        || !w.ShowAndAttach())
                    {
                        sameSource = false;
                        break;
                    }
                }
            }
            if (sameSource)
            {
                foreach (var w in _wins)
                {
                    w.SetScrim(cfg.WallScrim);
                    w.ApplyMedia(cfg.File, cfg.MediaType, cfg.Fit, cfg.Muted, cfg.Volume);
                }
                return;
            }

            // Keep existing wallpaper visible in front inside WorkerW while new wallpaper renders behind it
            FlushRetiring();
            if (_wins.Count > 0)
            {
                foreach (var ow in _wins)
                {
                    if (!ow.IsDisposed) ow.SetPaused(true);
                    _retiringWins.Add(ow);
                }
                _wins.Clear();
            }

            for (int i = 0; i < screens.Length; i++)
            {
                var scr = screens[i];
                var w = new WallpaperForm(scr.Bounds);
                _wins.Add(w);
                w.SetScrim(cfg.WallScrim);
                w.ShowAndAttach();
                if (_retiringWins.Count > 0)
                {
                    var coverWin = _retiringWins[Math.Min(i, _retiringWins.Count - 1)];
                    if (!coverWin.IsDisposed && coverWin.IsHandleCreated)
                    {
                        Win32.SetWindowPos(w.Handle, coverWin.Handle, 0, 0, 0, 0,
                            Win32.SWP_NOACTIVATE | Win32.SWP_SHOWWINDOW | Win32.SWP_NOMOVE | Win32.SWP_NOSIZE);
                    }
                }
                w.ApplyMedia(cfg.File, cfg.MediaType, cfg.Fit, cfg.Muted, cfg.Volume);
            }

            if (_retiringWins.Count > 0)
            {
                if (!MediaKinds.UsesMpv(cfg.File, cfg.MediaType))
                {
                    FlushRetiring();
                    Win32.TrimProcessMemory();
                }
                else
                {
                    var started = DateTime.UtcNow;
                    _swapTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(40) };
                    _swapTimer.Tick += (s, e) =>
                    {
                        if (AreVideosReady() || (DateTime.UtcNow - started).TotalMilliseconds >= 900)
                        {
                            FlushRetiring();
                            Win32.TrimProcessMemory();
                        }
                    };
                    _swapTimer.Start();
                }
            }
        }

        public void NextSlide(AppConfig cfg)
        {
            if (cfg == null || !cfg.WallSlideshowOn) return;
            var slides = cfg.GetValidWallSlides();
            if (slides.Count == 0) return;
            _slideIndex = (_slideIndex + 1) % slides.Count;
            ShowSlideFile(slides[_slideIndex], cfg, animate: true);
            RestartSlideTimer(cfg, slides.Count);
        }

        public void JumpToSlide(int index, AppConfig cfg)
        {
            if (cfg == null) return;
            var slides = cfg.GetValidWallSlides();
            if (slides.Count == 0) return;
            _slideIndex = ((index % slides.Count) + slides.Count) % slides.Count;
            if (cfg.WallActive && cfg.WallSlideshowOn)
            {
                ShowSlideFile(slides[_slideIndex], cfg, animate: _wins.Count > 0);
                RestartSlideTimer(cfg, slides.Count);
            }
        }

        private void RestartSlideTimer(AppConfig cfg, int count)
        {
            StopSlideTimer();
            if (count <= 1 || !cfg.WallSlideshowOn) return;
            _slideCfg = cfg;
            _slideTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(Math.Max(2, cfg.WallSlideIntervalSec)) };
            _slideTimer.Tick += (s, e) => NextSlide(cfg);
            _slideTimer.Start();
        }

        private void StopSlideTimer()
        {
            if (_slideTimer != null)
            {
                _slideTimer.Stop();
                _slideTimer = null;
            }
        }

        private void ShowSlideFile(string slideFile, AppConfig cfg, bool animate)
        {
            var screens = Forms.Screen.AllScreens;
            bool canReuse = _wins.Count == screens.Length;
            if (canReuse)
            {
                for (int i = 0; i < screens.Length; i++)
                {
                    if (_wins[i].IsDisposed || !_wins[i].ShowAndAttach()) { canReuse = false; break; }
                }
            }
            if (!canReuse)
            {
                FlushRetiring();
                foreach (var w in _wins) { try { w.Close(); w.Dispose(); } catch { } }
                _wins.Clear();
                foreach (var scr in screens)
                {
                    var w = new WallpaperForm(scr.Bounds);
                    _wins.Add(w);
                    w.SetScrim(cfg.WallScrim);
                    w.ShowAndAttach();
                    w.ApplySlide(slideFile, cfg.Fit, cfg.WallSlideEffect, animate: false);
                }
            }
            else
            {
                foreach (var w in _wins)
                {
                    w.SetScrim(cfg.WallScrim);
                    w.ApplySlide(slideFile, cfg.Fit, cfg.WallSlideEffect, animate: animate);
                }
            }
            if (SlideChanged != null) SlideChanged(slideFile);
        }

        public void SetScrim(double scrim)
        {
            foreach (var w in _wins)
            {
                if (!w.IsDisposed) w.SetScrim(scrim);
            }
        }

        private void FlushRetiring()
        {
            if (_swapTimer != null)
            {
                _swapTimer.Stop();
                _swapTimer = null;
            }
            foreach (var w in _retiringWins)
            {
                try { w.Close(); w.Dispose(); } catch { }
            }
            _retiringWins.Clear();
        }

        public void SuspendForLock()
        {
            Stop();
            Win32.TrimProcessMemory();
        }

        public void ResumeAfterLock(AppConfig cfg)
        {
            if (!cfg.WallActive || !cfg.EffectiveWallHasMedia) return;
            Start(cfg);
        }

        public void Stop()
        {
            StopSlideTimer();
            FlushRetiring();
            foreach (var w in _wins)
            {
                try { w.Close(); w.Dispose(); } catch { }
            }
            _wins.Clear();
        }
    }

    public class LockBgForm : Forms.Form
    {
        private readonly MpvPlayer _mpv = new MpvPlayer();
        private readonly System.Drawing.Rectangle _physBounds;

        public bool IsVideoReady { get { return _mpv.IsFrameReady(); } }
        public void SetPaused(bool paused) { _mpv.SetPause(paused); }

        public LockBgForm(System.Drawing.Rectangle physBounds, AppConfig cfg)
        {
            _physBounds = physBounds;
            FormBorderStyle = Forms.FormBorderStyle.None;
            ShowInTaskbar = false;
            TopMost = true;
            BackColor = System.Drawing.Color.Black;
            Opacity = 0.01;
            StartPosition = Forms.FormStartPosition.Manual;
            Bounds = physBounds;
            Shown += (s, e) =>
            {
                Win32.SetWindowPos(Handle, new IntPtr(-1), _physBounds.X, _physBounds.Y, _physBounds.Width, _physBounds.Height, Win32.SWP_NOACTIVATE | 0x0040);
                _mpv.Start(Handle, cfg.EffectiveLockFile, cfg.EffectiveLockFit, cfg.LockMuted, cfg.LockVolume);
            };
        }

        protected override bool ShowWithoutActivation
        {
            get { return true; }
        }

        protected override void Dispose(bool disposing)
        {
            // Destroy native HWND BEFORE killing mpv so the black Form never flashes on screen.
            base.Dispose(disposing);
            if (disposing) _mpv.Dispose();
        }
    }

    public class LockScreenWindow : Window
    {
        public readonly MediaCanvas Canvas;
        private readonly bool _overlayOnly;
        private readonly Image _posterImg;
        private readonly SpinName3DControl _name3D = new SpinName3DControl(1.0);
        private readonly GlowTextControl _clock = new GlowTextControl("", 108, FontWeights.Bold, 1.0);
        private readonly GlowTextControl _date = new GlowTextControl("", 24, FontWeights.SemiBold, 0.7);
        private readonly GlowTextControl _weather = new GlowTextControl("", 20, FontWeights.SemiBold, 0.65);
        private readonly PasswordBox _pinBox = new PasswordBox();
        private readonly TextBlock _hintText = new TextBlock();
        private readonly TextBlock _msg = new TextBlock();
        private readonly DispatcherTimer _timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
        private DispatcherTimer _slideTimer;
        private List<string> _lockSlides;
        private int _lockSlideIdx;
        private readonly System.Drawing.Rectangle _physBounds;
        private readonly AppConfig _cfg;
        private readonly DateTime _openedAt = DateTime.UtcNow;
        private Point? _firstMouse;
        private bool _allowClose;
        private bool _pinUnlocked;

        public event Action<string> UnlockRequested;

        public LockScreenWindow(System.Drawing.Rectangle physBounds, AppConfig cfg, bool overlayOnly)
        {
            _physBounds = physBounds;
            _cfg = cfg;
            _overlayOnly = overlayOnly;
            WindowStyle = WindowStyle.None;
            ResizeMode = ResizeMode.NoResize;
            ShowInTaskbar = false;
            Topmost = true;
            Opacity = 0;
            byte scrimAlpha = (byte)Math.Round(Math.Max(0.0, Math.Min(0.90, cfg.WallScrim)) * 255.0);
            if (overlayOnly)
            {
                AllowsTransparency = true;
                Background = new SolidColorBrush(Color.FromArgb(Math.Max((byte)1, scrimAlpha), 0, 0, 0));
            }
            else
            {
                Background = Brushes.Black;
                Canvas = new MediaCanvas();
            }
            ContentRendered += (s, e) => { Opacity = 1; };
            FontFamily = ThemeManager.BuildFontFamily(cfg.FontKey);

            var root = new Grid();
            if (Canvas != null)
            {
                root.Children.Add(Canvas);
                root.Children.Add(new Border { Background = new SolidColorBrush(Color.FromArgb(scrimAlpha, 0, 0, 0)), IsHitTestVisible = false });
            }
            else
            {
                _posterImg = new Image { Stretch = MediaCanvas.ToStretch(cfg.EffectiveLockFit), IsHitTestVisible = false };
                RenderOptions.SetBitmapScalingMode(_posterImg, BitmapScalingMode.HighQuality);
                try
                {
                    string posterSrc = (cfg.LockSlideshowOn && cfg.GetValidLockSlides().Count > 0)
                        ? cfg.GetValidLockSlides()[0]
                        : cfg.EffectiveLockFile;
                    var thumb = Win32.GetThumbnail(posterSrc, Math.Max(640, physBounds.Width), Math.Max(360, physBounds.Height));
                    if (thumb != null) _posterImg.Source = thumb;
                }
                catch { }
                if (_posterImg.Source == null)
                {
                    root.Background = new SolidColorBrush(Color.FromRgb(16, 20, 30));
                }
                root.Children.Add(_posterImg);
                root.Children.Add(new Border { Background = new SolidColorBrush(Color.FromArgb(scrimAlpha, 0, 0, 0)), IsHitTestVisible = false });
            }

            var center = new StackPanel
            {
                VerticalAlignment = VerticalAlignment.Center,
                HorizontalAlignment = HorizontalAlignment.Center,
            };

            var pal = ThemeManager.GetPalette(cfg.Theme);
            ThemeManager.Palette fp = null;
            bool isPreset = !string.IsNullOrEmpty(cfg.CustomTextColor) && ThemeManager.Palettes.TryGetValue(cfg.CustomTextColor, out fp);
            Color customC = Colors.White;
            bool hasCustom = !isPreset && ThemeManager.TryParseColor(cfg.CustomTextColor, out customC);
            var activePal = isPreset ? fp : pal;
            var titleBrush = new SolidColorBrush(hasCustom ? customC : activePal.TitleCore); titleBrush.Freeze();
            var accentBrush = new SolidColorBrush(hasCustom ? customC : activePal.Accent); accentBrush.Freeze();
            var mutedBrush = new SolidColorBrush(hasCustom ? Color.FromArgb(200, customC.R, customC.G, customC.B) : activePal.Muted); mutedBrush.Freeze();
            var borderBrush = new SolidColorBrush(hasCustom ? customC : activePal.BorderStrong); borderBrush.Freeze();

            _clock.SetThemeAndFont(cfg.Theme, cfg.FontKey, cfg.CustomTextColor);
            _clock.HorizontalAlignment = HorizontalAlignment.Center;

            _date.SetThemeAndFont(cfg.Theme, cfg.FontKey, cfg.CustomTextColor);
            _date.HorizontalAlignment = HorizontalAlignment.Center;
            _date.Margin = new Thickness(0, 6, 0, 6);

            _weather.SetThemeAndFont(cfg.Theme, cfg.FontKey, cfg.CustomTextColor);
            _weather.HorizontalAlignment = HorizontalAlignment.Center;
            _weather.Margin = new Thickness(0, 0, 0, 20);
            if (!cfg.ShowWeather) _weather.Visibility = Visibility.Collapsed;

            center.Children.Add(_clock);
            center.Children.Add(_date);
            center.Children.Add(_weather);

            bool hasPin = !string.IsNullOrEmpty(cfg.Pin);
            if (hasPin)
            {
                _pinBox.Width = 240;
                _pinBox.FontSize = 18;
                _pinBox.Padding = new Thickness(12, 8, 12, 8);
                _pinBox.HorizontalContentAlignment = HorizontalAlignment.Center;
                _pinBox.Background = new SolidColorBrush(Color.FromArgb(145, 0, 0, 0));
                _pinBox.Foreground = titleBrush;
                _pinBox.CaretBrush = accentBrush;
                _pinBox.BorderBrush = borderBrush;
                _pinBox.BorderThickness = new Thickness(1);
                _pinBox.PasswordChanged += (s, e) =>
                {
                    if (_pinUnlocked || string.IsNullOrEmpty(cfg.Pin)) return;
                    if (_pinBox.Password == cfg.Pin)
                    {
                        _pinUnlocked = true;
                        if (UnlockRequested != null) UnlockRequested(_pinBox.Password);
                    }
                };
                _pinBox.KeyDown += (s, e) =>
                {
                    if (e.Key == System.Windows.Input.Key.Enter && !_pinUnlocked)
                    {
                        if (UnlockRequested != null) UnlockRequested(_pinBox.Password);
                    }
                };
                center.Children.Add(_pinBox);

                _hintText.Text = "输入正确 PIN 自动解锁";
                _hintText.Foreground = mutedBrush;
                _hintText.FontSize = 13;
                _hintText.HorizontalAlignment = HorizontalAlignment.Center;
                _hintText.Margin = new Thickness(0, 8, 0, 0);
                center.Children.Add(_hintText);

                _msg.Foreground = new SolidColorBrush(Color.FromRgb(255, 145, 145));
                _msg.FontSize = 14;
                _msg.HorizontalAlignment = HorizontalAlignment.Center;
                _msg.Margin = new Thickness(0, 6, 0, 0);
                center.Children.Add(_msg);
            }
            else
            {
                _hintText.Text = "点击屏幕或按任意键解锁";
                _hintText.Foreground = mutedBrush;
                _hintText.FontSize = 14;
                _hintText.HorizontalAlignment = HorizontalAlignment.Center;
                center.Children.Add(_hintText);
            }

            root.Children.Add(center);

            if (!string.IsNullOrWhiteSpace(cfg.LockNameText))
            {
                double ox = Math.Max(-900, Math.Min(900, double.IsNaN(cfg.LockNameOffsetX) ? 0 : cfg.LockNameOffsetX));
                double oy = Math.Max(-34, Math.Min(900, double.IsNaN(cfg.LockNameOffsetY) ? 0 : cfg.LockNameOffsetY));
                _name3D.HorizontalAlignment = HorizontalAlignment.Center;
                _name3D.VerticalAlignment = VerticalAlignment.Top;
                _name3D.Margin = new Thickness(0, 38, 0, 0);
                _name3D.RenderTransform = new TranslateTransform(ox, oy);
                _name3D.Configure(cfg.LockNameText, cfg.LockNameFontSize, cfg.LockNameSpinSpeed, cfg.Theme, cfg.FontKey, cfg.CustomTextColor);
                root.SizeChanged += (s, e) =>
                {
                    _name3D.MaxWidth = Math.Max(300.0, e.NewSize.Width * 0.94);
                    _name3D.MaxHeight = Math.Max(120.0, e.NewSize.Height * 0.45);
                };
                root.Children.Add(_name3D);
            }

            Content = root;

            SourceInitialized += (s, e) =>
            {
                var hwnd = new WindowInteropHelper(this).Handle;
                Win32.SetWindowPos(hwnd, new IntPtr(-1), _physBounds.X, _physBounds.Y, _physBounds.Width, _physBounds.Height, 0x0040);
            };
            Loaded += (s, e) =>
            {
                if (!_overlayOnly && Canvas != null)
                {
                    var slides = cfg.LockSlideshowOn ? cfg.GetValidLockSlides() : new List<string>();
                    if (slides.Count > 0)
                    {
                        _lockSlides = slides;
                        _lockSlideIdx = 0;
                        Canvas.SetSlideImage(slides[0], cfg.EffectiveLockFit, "fade");
                        if (slides.Count > 1)
                        {
                            _slideTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(Math.Max(2, cfg.LockSlideIntervalSec)) };
                            _slideTimer.Tick += (ts, te) =>
                            {
                                _lockSlideIdx = (_lockSlideIdx + 1) % _lockSlides.Count;
                                Canvas.SetSlideImage(_lockSlides[_lockSlideIdx], cfg.EffectiveLockFit, cfg.LockSlideEffect);
                            };
                            _slideTimer.Start();
                        }
                    }
                    else
                    {
                        Canvas.SetMedia(cfg.EffectiveLockFile, cfg.EffectiveLockMediaType, cfg.EffectiveLockFit, cfg.LockMuted, cfg.LockVolume);
                    }
                }
                UpdateClock();
                if (cfg.ShowWeather)
                {
                    _weather.Text = string.IsNullOrEmpty(cfg.WeatherText) ? "正在获取天气…" : cfg.WeatherText;
                    if (WeatherHelper.IsStale(cfg))
                    {
                        WeatherHelper.FetchAsync(cfg).ContinueWith(t =>
                        {
                            if (!string.IsNullOrEmpty(t.Result))
                                Dispatcher.BeginInvoke(new Action(() => _weather.Text = t.Result));
                            else if (_weather.Text == "正在获取天气…")
                                Dispatcher.BeginInvoke(new Action(() => _weather.Text = ""));
                        });
                    }
                }
                _timer.Tick += (ts, te) => UpdateClock();
                _timer.Start();
                Activate();
                if (hasPin) _pinBox.Focus();
                if (_overlayOnly)
                {
                    var topGuard = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(350) };
                    topGuard.Tick += (ts, te) =>
                    {
                        topGuard.Stop();
                        var hwnd = new WindowInteropHelper(this).Handle;
                        if (hwnd != IntPtr.Zero)
                            Win32.SetWindowPos(hwnd, new IntPtr(-1), _physBounds.X, _physBounds.Y, _physBounds.Width, _physBounds.Height, 0x0040);
                        Activate();
                        if (hasPin) _pinBox.Focus();
                    };
                    topGuard.Start();
                }
            };

            PreviewKeyDown += (s, e) =>
            {
                if (!hasPin)
                {
                    if (e.Key == System.Windows.Input.Key.Escape || (DateTime.UtcNow - _openedAt).TotalMilliseconds > 500)
                    {
                        if (UnlockRequested != null) UnlockRequested("");
                    }
                }
            };
            MouseDown += (s, e) =>
            {
                if (!hasPin && (DateTime.UtcNow - _openedAt).TotalMilliseconds > 500)
                {
                    if (UnlockRequested != null) UnlockRequested("");
                }
                else if (hasPin) _pinBox.Focus();
            };
            MouseMove += (s, e) =>
            {
                if (hasPin || (DateTime.UtcNow - _openedAt).TotalMilliseconds <= 500) return;
                var pt = e.GetPosition(this);
                if (_firstMouse == null) { _firstMouse = pt; return; }
                if (Math.Abs(pt.X - _firstMouse.Value.X) + Math.Abs(pt.Y - _firstMouse.Value.Y) > 28)
                {
                    if (UnlockRequested != null) UnlockRequested("");
                }
            };

            Closing += (s, e) =>
            {
                if (hasPin && !_allowClose) e.Cancel = true;
                else
                {
                    _timer.Stop();
                    if (_slideTimer != null) { _slideTimer.Stop(); _slideTimer = null; }
                    _name3D.Stop();
                    if (Canvas != null) Canvas.Dispose();
                }
            };
        }

        private void UpdateClock()
        {
            var now = DateTime.Now;
            _clock.Text = now.ToString("HH:mm");
            string d = now.ToString("M月d日 dddd");
            if (_cfg.ShowLunar)
            {
                string lunar = LunarHelper.FormatLunar(now);
                if (!string.IsNullOrEmpty(lunar)) d += " · " + lunar;
            }
            _date.Text = d;
        }

        public void EnableFingerprintHint()
        {
            _hintText.Text = string.IsNullOrEmpty(_cfg.Pin)
                ? "点击屏幕、按任意键或按指纹解锁"
                : "输入正确 PIN 自动解锁 · 支持按指纹直接解锁";
        }

        public void ShowHint(string msg)
        {
            _msg.Text = msg ?? "";
        }

        public void ShowPinError()
        {
            _pinUnlocked = false;
            _msg.Text = "PIN 错误";
            _pinBox.Clear();
            _pinBox.Focus();
        }

        public void HidePoster()
        {
            if (_posterImg != null) _posterImg.Visibility = Visibility.Collapsed;
            var root = Content as Grid;
            if (root != null && _overlayOnly) root.Background = Brushes.Transparent;
        }

        public void ForceClose()
        {
            _allowClose = true;
            Close();
        }
    }

    public class LockManager
    {
        private readonly List<LockBgForm> _bgs = new List<LockBgForm>();
        private readonly List<LockScreenWindow> _wins = new List<LockScreenWindow>();
        private readonly WallpaperManager _wall;
        private readonly FingerprintWatcher _fpWatcher = new FingerprintWatcher();
        private DispatcherTimer _lockReadyTimer;
        private DispatcherTimer _unlockTimer;
        private bool _isUnlocking;
        private DateTime _lastUnlockAt = DateTime.MinValue;

        public event Action Locking;

        public bool IsLocked { get { return _wins.Count > 0; } }
        public bool CanAutoTrigger { get { return !IsLocked && (DateTime.UtcNow - _lastUnlockAt).TotalSeconds > 5; } }

        public LockManager(WallpaperManager wall) { _wall = wall; }

        private void StopTransitionTimers()
        {
            if (_lockReadyTimer != null) { _lockReadyTimer.Stop(); _lockReadyTimer = null; }
            if (_unlockTimer != null) { _unlockTimer.Stop(); _unlockTimer = null; }
        }

        public bool Show(AppConfig cfg)
        {
            if (!cfg.EffectiveLockHasMedia) return false;
            Hide(cfg, resumeWall: false);
            _isUnlocking = false;
            if (Locking != null) Locking();

            bool isSlideshow = cfg.LockSlideshowOn && cfg.GetValidLockSlides().Count > 0;
            bool isVideo = !isSlideshow && MediaKinds.UsesMpv(cfg.EffectiveLockFile, cfg.EffectiveLockMediaType);
            foreach (var scr in Forms.Screen.AllScreens)
            {
                var w = new LockScreenWindow(scr.Bounds, cfg, isVideo);
                w.UnlockRequested += pin => TryUnlock(pin, cfg);
                LockBgForm bg = null;
                if (isVideo)
                {
                    bg = new LockBgForm(scr.Bounds, cfg);
                    _bgs.Add(bg);
                    bg.Show();
                    new WindowInteropHelper(w).Owner = bg.Handle;
                }
                _wins.Add(w);
                w.Show();
                w.UpdateLayout();
                w.Activate();
                if (bg != null)
                {
                    var overlayHwnd = new WindowInteropHelper(w).Handle;
                    Win32.SetWindowPos(bg.Handle, overlayHwnd, scr.Bounds.X, scr.Bounds.Y, scr.Bounds.Width, scr.Bounds.Height, Win32.SWP_NOACTIVATE);
                }
            }

            if (cfg.UseFingerprint != false)
            {
                var uiDisp = Application.Current != null ? Application.Current.Dispatcher : Dispatcher.CurrentDispatcher;
                _fpWatcher.Start(
                    () =>
                    {
                        if (uiDisp != null)
                        {
                            uiDisp.BeginInvoke(new Action(() =>
                            {
                                foreach (var w in _wins) w.EnableFingerprintHint();
                            }));
                        }
                    },
                    () =>
                    {
                        if (uiDisp != null)
                        {
                            uiDisp.BeginInvoke(new Action(() => UnlockByFingerprint(cfg)));
                        }
                    },
                    errHint =>
                    {
                        if (uiDisp != null)
                        {
                            uiDisp.BeginInvoke(new Action(() =>
                            {
                                foreach (var w in _wins) w.ShowHint(errHint);
                            }));
                        }
                    });
            }

            if (!isVideo)
            {
                _wall.SuspendForLock();
                return true;
            }

            var started = DateTime.UtcNow;
            _lockReadyTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(35) };
            _lockReadyTimer.Tick += (s, e) =>
            {
                bool allReady = true;
                foreach (var bg in _bgs)
                {
                    if (!bg.IsDisposed && !bg.IsVideoReady) { allReady = false; break; }
                }
                if (allReady || (DateTime.UtcNow - started).TotalMilliseconds >= 900)
                {
                    _lockReadyTimer.Stop();
                    _lockReadyTimer = null;
                    foreach (var bg in _bgs)
                    {
                        if (!bg.IsDisposed) bg.Opacity = 1.0;
                    }
                    foreach (var w in _wins) w.HidePoster();
                    _wall.SuspendForLock();
                }
            };
            _lockReadyTimer.Start();
            return true;
        }

        public void UnlockByFingerprint(AppConfig cfg)
        {
            if (_isUnlocking || _wins.Count == 0) return;
            Hide(cfg, resumeWall: true);
        }

        public bool TryUnlock(string pin, AppConfig cfg)
        {
            if (_isUnlocking) return true;
            if (string.IsNullOrEmpty(cfg.Pin) || pin == cfg.Pin)
            {
                Hide(cfg, resumeWall: true);
                return true;
            }
            foreach (var w in _wins) w.ShowPinError();
            return false;
        }

        public void Hide(AppConfig cfg, bool resumeWall = true)
        {
            _fpWatcher.Stop();
            StopTransitionTimers();
            _lastUnlockAt = DateTime.UtcNow;

            bool needVideoWait = resumeWall
                && cfg.WallActive
                && cfg.EffectiveWallHasMedia
                && _wins.Count > 0;

            if (needVideoWait && !cfg.WallSlideshowOn && MediaKinds.UsesMpv(cfg.File, cfg.MediaType))
            {
                _isUnlocking = true;
                foreach (var bg in _bgs)
                {
                    if (!bg.IsDisposed) bg.SetPaused(true);
                }
                _wall.ResumeAfterLock(cfg);
                var started = DateTime.UtcNow;
                _unlockTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(40) };
                _unlockTimer.Tick += (s, e) =>
                {
                    if (_wall.AreVideosReady() || (DateTime.UtcNow - started).TotalMilliseconds >= 900)
                    {
                        CloseLockWindows();
                    }
                };
                _unlockTimer.Start();
                return;
            }

            if (needVideoWait)
            {
                _wall.ResumeAfterLock(cfg);
            }
            CloseLockWindows();
        }

        private void CloseLockWindows()
        {
            _fpWatcher.Stop();
            StopTransitionTimers();
            _isUnlocking = false;
            _lastUnlockAt = DateTime.UtcNow;
            foreach (var bg in _bgs)
            {
                try { if (!bg.IsDisposed) bg.Opacity = 0.01; } catch { }
            }
            foreach (var w in _wins)
            {
                try { w.ForceClose(); } catch { }
            }
            _wins.Clear();
            foreach (var bg in _bgs)
            {
                try { bg.Close(); bg.Dispose(); } catch { }
            }
            _bgs.Clear();
            System.Threading.Tasks.Task.Delay(120).ContinueWith(_ => Win32.TrimProcessMemory());
        }
    }

    public class MusicManager
    {
        private readonly MediaPlayer _player = new MediaPlayer();
        private readonly Random _rng = new Random();
        private readonly List<int> _playHistory = new List<int>();
        private List<string> _tracks = new List<string>();
        private int _index;
        private bool _playing;
        private int _failStreak;
        private string _mode = "list";

        public event Action TrackChanged;

        public string CurrentTrack
        {
            get { return (_tracks.Count > 0 && _index >= 0 && _index < _tracks.Count) ? _tracks[_index] : ""; }
        }

        public int CurrentIndex { get { return _index; } }
        public int TrackCount { get { return _tracks.Count; } }

        public MusicManager()
        {
            _player.MediaEnded += (s, e) => { _failStreak = 0; OnTrackEnded(); };
            _player.MediaFailed += (s, e) =>
            {
                _failStreak++;
                if (_failStreak < _tracks.Count) Advance(1);
                else _playing = false;
            };
        }

        public void Apply(AppConfig cfg)
        {
            _player.Volume = cfg.MusicVolume;
            _mode = string.IsNullOrEmpty(cfg.MusicMode) ? "list" : cfg.MusicMode;
            var valid = new List<string>();
            if (cfg.Musics != null)
            {
                foreach (var f in cfg.Musics) if (File.Exists(f)) valid.Add(f);
            }

            string prevTrack = CurrentTrack;
            bool same = valid.Count == _tracks.Count;
            if (same)
            {
                for (int i = 0; i < valid.Count; i++) if (valid[i] != _tracks[i]) { same = false; break; }
            }

            _tracks = valid;
            if (_tracks.Count == 0)
            {
                _index = 0;
                _playHistory.Clear();
                _player.Stop();
                _playing = false;
                if (TrackChanged != null) TrackChanged();
                return;
            }

            if (!cfg.MusicOn)
            {
                _player.Pause();
                _playing = false;
                if (!same)
                {
                    int keep = !string.IsNullOrEmpty(prevTrack) ? _tracks.IndexOf(prevTrack) : -1;
                    _index = keep >= 0 ? keep : 0;
                }
                if (TrackChanged != null) TrackChanged();
                return;
            }

            if (!same || !_playing)
            {
                if (!same)
                {
                    int keep = !string.IsNullOrEmpty(prevTrack) ? _tracks.IndexOf(prevTrack) : -1;
                    _index = keep >= 0 ? keep : 0;
                    PlayCurrent();
                }
                else
                {
                    if (_player.Source == null) PlayCurrent();
                    else
                    {
                        _player.Play();
                        _playing = true;
                        if (TrackChanged != null) TrackChanged();
                    }
                }
            }
        }

        public void PlayNext(AppConfig cfg)
        {
            cfg.MusicOn = true;
            ConfigStore.Save(cfg);
            SyncTracks(cfg);
            if (_tracks.Count == 0) return;
            _failStreak = 0;
            PushHistory(_index);
            _index = (_mode == "shuffle" && _tracks.Count > 1) ? PickRandomDifferent(_index) : ((_index + 1) % _tracks.Count);
            PlayCurrent();
        }

        public void PlayPrev(AppConfig cfg)
        {
            cfg.MusicOn = true;
            ConfigStore.Save(cfg);
            SyncTracks(cfg);
            if (_tracks.Count == 0) return;
            _failStreak = 0;
            int prev = -1;
            while (_playHistory.Count > 0)
            {
                int cand = _playHistory[_playHistory.Count - 1];
                _playHistory.RemoveAt(_playHistory.Count - 1);
                if (cand >= 0 && cand < _tracks.Count && cand != _index) { prev = cand; break; }
            }
            _index = prev >= 0 ? prev : ((_index - 1 + _tracks.Count) % _tracks.Count);
            PlayCurrent();
        }

        public void PlayAt(int index, AppConfig cfg)
        {
            cfg.MusicOn = true;
            ConfigStore.Save(cfg);
            SyncTracks(cfg);
            if (_tracks.Count == 0) return;
            _failStreak = 0;
            if (index != _index) PushHistory(_index);
            _index = Math.Max(0, Math.Min(index, _tracks.Count - 1));
            PlayCurrent();
        }

        private void OnTrackEnded()
        {
            if (!_playing || _tracks.Count == 0) return;
            if (_mode == "single")
            {
                PlayCurrent();
                return;
            }
            PushHistory(_index);
            _index = (_mode == "shuffle" && _tracks.Count > 1) ? PickRandomDifferent(_index) : ((_index + 1) % _tracks.Count);
            PlayCurrent();
        }

        private void PushHistory(int idx)
        {
            if (idx < 0 || idx >= _tracks.Count) return;
            _playHistory.Add(idx);
            if (_playHistory.Count > 50) _playHistory.RemoveAt(0);
        }

        private int PickRandomDifferent(int current)
        {
            if (_tracks.Count <= 1) return 0;
            int next = _rng.Next(_tracks.Count - 1);
            return next >= current ? next + 1 : next;
        }

        private void SyncTracks(AppConfig cfg)
        {
            _player.Volume = cfg.MusicVolume;
            _mode = string.IsNullOrEmpty(cfg.MusicMode) ? "list" : cfg.MusicMode;
            var valid = new List<string>();
            if (cfg.Musics != null)
            {
                foreach (var f in cfg.Musics) if (File.Exists(f)) valid.Add(f);
            }
            _tracks = valid;
            if (_index >= _tracks.Count) _index = 0;
        }

        private void PlayCurrent()
        {
            if (_tracks.Count == 0) return;
            _index = ((_index % _tracks.Count) + _tracks.Count) % _tracks.Count;
            _player.Open(new Uri(_tracks[_index], UriKind.Absolute));
            _player.Play();
            _playing = true;
            if (TrackChanged != null) TrackChanged();
        }

        private void Advance(int delta)
        {
            if (!_playing || _tracks.Count == 0) return;
            _index = ((_index + delta) % _tracks.Count + _tracks.Count) % _tracks.Count;
            PlayCurrent();
        }
    }

    public static class SystemLockHelper
    {
        public static bool SetStaticLockImage(string imageFile, out string msg)
        {
            if (string.IsNullOrEmpty(imageFile) || !File.Exists(imageFile))
            {
                msg = "请先选择文件";
                return false;
            }
            string q = imageFile.Replace("'", "''");
            string script =
                "$dir=\"$env:ProgramData\\yxLiveWallpaper\"; New-Item -ItemType Directory $dir -Force | Out-Null; " +
                "$ext=[IO.Path]::GetExtension('" + q + "'); $dst=\"$dir\\lock$ext\"; " +
                "Copy-Item -LiteralPath '" + q + "' $dst -Force; " +
                "$k='HKLM:\\SOFTWARE\\Microsoft\\Windows\\CurrentVersion\\PersonalizationCSP'; " +
                "New-Item $k -Force | Out-Null; " +
                "Set-ItemProperty $k LockScreenImageStatus 1 -Type DWord; " +
                "Set-ItemProperty $k LockScreenImagePath $dst; " +
                "Set-ItemProperty $k LockScreenImageUrl $dst";
            bool ok = RunElevated(script);
            msg = ok ? "已设置系统锁屏图，按 Win+L 查看（家庭版可能不生效）" : "未获得管理员授权或设置失败";
            return ok;
        }

        public static bool ResetStaticLock(out string msg)
        {
            bool ok = RunElevated("Remove-Item 'HKLM:\\SOFTWARE\\Microsoft\\Windows\\CurrentVersion\\PersonalizationCSP' -Recurse -Force -ErrorAction SilentlyContinue");
            msg = ok ? "已恢复系统默认锁屏" : "未获得管理员授权或恢复失败";
            return ok;
        }

        private static bool RunElevated(string command)
        {
            try
            {
                var psi = new ProcessStartInfo("powershell.exe", "-NoProfile -ExecutionPolicy Bypass -Command \"" + command.Replace("\"", "\\\"") + "\"")
                {
                    Verb = "runas",
                    UseShellExecute = true,
                    WindowStyle = ProcessWindowStyle.Hidden,
                };
                var p = Process.Start(psi);
                if (p == null) return false;
                p.WaitForExit();
                return p.ExitCode == 0;
            }
            catch { return false; }
        }
    }
}
