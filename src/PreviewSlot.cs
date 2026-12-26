using System;
using System.IO;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Forms.Integration;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Forms = System.Windows.Forms;

namespace YxLiveWallpaper
{
    public sealed class PreviewSlot : Grid, IDisposable
    {
        private readonly Image _thumbImg = new Image { Stretch = Stretch.Uniform };
        private readonly TextBlock _emptyText = new TextBlock
        {
            Text = "未选择媒体",
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            FontSize = 13,
        };
        private readonly Grid _liveHost = new Grid { Visibility = Visibility.Collapsed };
        private readonly TextBlock _statusText = new TextBlock { FontSize = 12, VerticalAlignment = VerticalAlignment.Center };
        private readonly Button _toggleBtn = new Button { Content = "▶ 动态预览", Padding = new Thickness(11, 4, 11, 4), FontSize = 12.5, Cursor = System.Windows.Input.Cursors.Hand };

        private MpvPlayer _mpv;
        private WindowsFormsHost _wfHost;
        private Forms.Panel _wfPanel;
        private MediaCanvas _gifCanvas;

        private string _file = "";
        private string _mediaType = "";
        private bool _isPlaying;
        private bool _disposed;

        public event Action PreviewStarting;

        public PreviewSlot(ControlTemplate btnTemplate)
        {
            RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

            var stage = new Grid { Background = Brushes.Black, ClipToBounds = true };
            RenderOptions.SetBitmapScalingMode(_thumbImg, BitmapScalingMode.HighQuality);
            _emptyText.SetResourceReference(TextBlock.ForegroundProperty, "DimBrush");
            stage.Children.Add(_thumbImg);
            stage.Children.Add(_emptyText);
            stage.Children.Add(_liveHost);
            SetRow(stage, 0);
            Children.Add(stage);

            var bar = new Border { Padding = new Thickness(10, 6, 10, 6), BorderThickness = new Thickness(0, 1, 0, 0) };
            bar.SetResourceReference(Border.BackgroundProperty, "Surface2Brush");
            bar.SetResourceReference(Border.BorderBrushProperty, "BorderBrush");

            var barGrid = new DockPanel();
            _toggleBtn.Template = btnTemplate;
            _toggleBtn.SetResourceReference(Button.BackgroundProperty, "BtnBgBrush");
            _toggleBtn.SetResourceReference(Button.ForegroundProperty, "TextStrongBrush");
            _toggleBtn.SetResourceReference(Button.BorderBrushProperty, "BorderStrongBrush");
            _toggleBtn.Click += (s, e) =>
            {
                if (_isPlaying) StopPreview();
                else StartPreview();
            };
            DockPanel.SetDock(_toggleBtn, Dock.Right);
            barGrid.Children.Add(_toggleBtn);

            _statusText.SetResourceReference(TextBlock.ForegroundProperty, "MutedBrush");
            barGrid.Children.Add(_statusText);
            bar.Child = barGrid;
            SetRow(bar, 1);
            Children.Add(bar);

            UpdateBarState();
        }

        public void SetSource(string file, string mediaType)
        {
            if (_disposed) return;
            StopPreview(trimMemory: false);
            _file = file ?? "";
            _mediaType = mediaType ?? "";
            _thumbImg.Source = null;

            bool valid = !string.IsNullOrEmpty(_file) && File.Exists(_file);
            _emptyText.Visibility = valid ? Visibility.Collapsed : Visibility.Visible;
            if (!valid)
            {
                UpdateBarState();
                return;
            }

            if (!MediaKinds.UsesMpv(_file, _mediaType) && !MediaKinds.IsGif(_file))
            {
                try
                {
                    var bi = new BitmapImage();
                    bi.BeginInit();
                    bi.UriSource = new Uri(_file, UriKind.Absolute);
                    bi.DecodePixelWidth = 640;
                    bi.CacheOption = BitmapCacheOption.OnLoad;
                    bi.EndInit();
                    bi.Freeze();
                    _thumbImg.Source = bi;
                }
                catch { }
            }
            else
            {
                string f = _file;
                Task.Run(() => Win32.GetThumbnail(f, 560, 320)).ContinueWith(t =>
                {
                    if (t.Result != null && !_disposed && string.Equals(_file, f, StringComparison.OrdinalIgnoreCase))
                        Dispatcher.BeginInvoke(new Action(() => _thumbImg.Source = t.Result));
                });
            }
            UpdateBarState();
        }

        public void StartPreview()
        {
            if (_disposed || string.IsNullOrEmpty(_file) || !File.Exists(_file)) return;
            bool useMpv = MediaKinds.UsesMpv(_file, _mediaType);
            if (!useMpv && !MediaKinds.IsGif(_file)) return;

            if (PreviewStarting != null) PreviewStarting();
            StopPreview(trimMemory: false);

            _isPlaying = true;
            _liveHost.Visibility = Visibility.Visible;
            _thumbImg.Visibility = Visibility.Collapsed;

            if (useMpv)
            {
                _wfPanel = new Forms.Panel { BackColor = System.Drawing.Color.Black, Dock = Forms.DockStyle.Fill };
                _wfHost = new WindowsFormsHost { Child = _wfPanel };
                _liveHost.Children.Add(_wfHost);
                _mpv = new MpvPlayer();
                string f = _file;
                _wfPanel.HandleCreated += (s, e) =>
                {
                    if (!_disposed && _isPlaying && _mpv != null)
                        _mpv.Start(_wfPanel.Handle, f, "contain", true, 0);
                };
                if (_wfPanel.IsHandleCreated) _mpv.Start(_wfPanel.Handle, f, "contain", true, 0);
            }
            else
            {
                _gifCanvas = new MediaCanvas();
                _liveHost.Children.Add(_gifCanvas);
                _gifCanvas.SetMedia(_file, "image", "contain", true, 0);
            }
            UpdateBarState();
        }

        public void StopPreview(bool trimMemory = true)
        {
            bool hadLive = _isPlaying || _mpv != null || _gifCanvas != null;
            _isPlaying = false;
            if (_mpv != null) { _mpv.Dispose(); _mpv = null; }
            if (_wfHost != null)
            {
                try { _wfHost.Child = null; _wfHost.Dispose(); } catch { }
                _wfHost = null;
            }
            if (_wfPanel != null) { try { _wfPanel.Dispose(); } catch { } _wfPanel = null; }
            if (_gifCanvas != null) { _gifCanvas.Dispose(); _gifCanvas = null; }
            _liveHost.Children.Clear();
            _liveHost.Visibility = Visibility.Collapsed;
            _thumbImg.Visibility = Visibility.Visible;
            UpdateBarState();
            if (hadLive && trimMemory) Win32.TrimProcessMemory();
        }

        public bool CaptureToPng(string outPng)
        {
            if (string.IsNullOrEmpty(_file) || !File.Exists(_file)) return false;
            if (_mpv != null && _mpv.IsAlive)
            {
                try
                {
                    if (File.Exists(outPng)) File.Delete(outPng);
                    if (_mpv.Screenshot(outPng))
                    {
                        for (int i = 0; i < 12; i++)
                        {
                            if (File.Exists(outPng) && new FileInfo(outPng).Length > 0) return true;
                            System.Threading.Thread.Sleep(40);
                        }
                    }
                }
                catch { }
            }
            var bmp = Win32.GetThumbnail(_file, 1920, 1080);
            if (bmp == null) return false;
            var enc = new PngBitmapEncoder();
            enc.Frames.Add(BitmapFrame.Create(bmp));
            using (var fs = File.Create(outPng)) enc.Save(fs);
            return true;
        }

        private void UpdateBarState()
        {
            bool canDynamic = !string.IsNullOrEmpty(_file) && File.Exists(_file) && (MediaKinds.UsesMpv(_file, _mediaType) || MediaKinds.IsGif(_file));
            _toggleBtn.Visibility = canDynamic ? Visibility.Visible : Visibility.Collapsed;
            _toggleBtn.Content = _isPlaying ? "■ 停止预览" : "▶ 动态预览";
            if (string.IsNullOrEmpty(_file))
                _statusText.Text = "请选择本地视频或图片";
            else if (!canDynamic)
                _statusText.Text = "静态图片预览（低内存模式）";
            else if (_isPlaying)
                _statusText.Text = "正在硬件解码预览中（切页或应用后自动释放内存）";
            else
                _statusText.Text = "缩略图省内存模式（点击右侧可动态播放）";
        }

        public void Dispose()
        {
            _disposed = true;
            StopPreview(trimMemory: false);
        }
    }
}
