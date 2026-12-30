using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Image = System.Windows.Controls.Image;

namespace YxLiveWallpaper
{
    public class MediaCanvas : Grid, IDisposable
    {
        private MediaElement _video;
        private Image _image;
        private Bitmap _gifBitmap;
        private WriteableBitmap _gifWb;
        private DispatcherTimer _gifTimer;
        private string _curFile = "";
        private string _curType = "";
        private int _slideEpoch;
        private bool _disposed;

        public MediaCanvas()
        {
            Background = System.Windows.Media.Brushes.Black;
            ClipToBounds = true;
        }

        public static Stretch ToStretch(string fit)
        {
            if (fit == "contain") return Stretch.Uniform;
            if (fit == "fill") return Stretch.Fill;
            return Stretch.UniformToFill;
        }

        public void SetMedia(string file, string mediaType, string fit, bool muted, double volume)
        {
            if (_disposed) return;
            if (string.IsNullOrEmpty(file) || !File.Exists(file))
            {
                Clear();
                return;
            }

            Stretch stretch = ToStretch(fit);
            bool same = string.Equals(_curFile, file, StringComparison.OrdinalIgnoreCase) && _curType == mediaType;

            if (mediaType == "video")
            {
                if (same && _video != null)
                {
                    _video.Stretch = stretch;
                    _video.IsMuted = muted;
                    _video.Volume = volume;
                    return;
                }
                Clear();
                _curFile = file;
                _curType = mediaType;

                _video = new MediaElement
                {
                    LoadedBehavior = MediaState.Manual,
                    UnloadedBehavior = MediaState.Manual,
                    ScrubbingEnabled = true,
                    Stretch = stretch,
                    IsMuted = muted,
                    Volume = volume,
                };
                _video.MediaEnded += (s, e) =>
                {
                    if (_video == null || _disposed) return;
                    _video.Position = TimeSpan.Zero;
                    _video.Play();
                };
                _video.MediaFailed += (s, e) => { };
                _video.Source = new Uri(file, UriKind.Absolute);
                Children.Add(_video);
                _video.Play();
                return;
            }

            if (MediaKinds.IsGif(file))
            {
                if (same && _image != null)
                {
                    _image.Stretch = stretch;
                    return;
                }
                Clear();
                _curFile = file;
                _curType = mediaType;
                LoadAnimatedGif(file, stretch);
                return;
            }

            // Static image
            if (same && _image != null)
            {
                _image.Stretch = stretch;
                return;
            }
            Clear();
            _curFile = file;
            _curType = mediaType;
            try
            {
                var bi = new BitmapImage();
                bi.BeginInit();
                bi.UriSource = new Uri(file, UriKind.Absolute);
                bi.CacheOption = BitmapCacheOption.OnLoad;
                bi.EndInit();
                bi.Freeze();
                _image = new Image { Source = bi, Stretch = stretch };
                RenderOptions.SetBitmapScalingMode(_image, BitmapScalingMode.HighQuality);
                Children.Add(_image);
            }
            catch { }
        }

        private void LoadAnimatedGif(string file, Stretch stretch)
        {
            try
            {
                _gifBitmap = new Bitmap(file);
                _gifWb = new WriteableBitmap(_gifBitmap.Width, _gifBitmap.Height, 96, 96, PixelFormats.Bgra32, null);
                _image = new Image { Source = _gifWb, Stretch = stretch };
                RenderOptions.SetBitmapScalingMode(_image, BitmapScalingMode.HighQuality);
                Children.Add(_image);

                if (ImageAnimator.CanAnimate(_gifBitmap))
                {
                    ImageAnimator.Animate(_gifBitmap, (s, e) => { });
                    _gifTimer = new DispatcherTimer(DispatcherPriority.Render) { Interval = TimeSpan.FromMilliseconds(33) };
                    _gifTimer.Tick += (s, e) => UpdateGifFrame();
                    _gifTimer.Start();
                }
                UpdateGifFrame();
            }
            catch { }
        }

        private void UpdateGifFrame()
        {
            if (_gifBitmap == null || _gifWb == null || _disposed) return;
            try
            {
                ImageAnimator.UpdateFrames(_gifBitmap);
                var rect = new Rectangle(0, 0, _gifBitmap.Width, _gifBitmap.Height);
                var data = _gifBitmap.LockBits(rect, ImageLockMode.ReadOnly, System.Drawing.Imaging.PixelFormat.Format32bppArgb);
                try
                {
                    _gifWb.WritePixels(new Int32Rect(0, 0, _gifBitmap.Width, _gifBitmap.Height), data.Scan0, data.Stride * data.Height, data.Stride);
                }
                finally
                {
                    _gifBitmap.UnlockBits(data);
                }
            }
            catch { }
        }

        public void Pause()
        {
            try { if (_video != null) _video.Pause(); } catch { }
            try { if (_gifTimer != null) _gifTimer.Stop(); } catch { }
        }

        public void Resume()
        {
            try { if (_video != null) _video.Play(); } catch { }
            try { if (_gifTimer != null) _gifTimer.Start(); } catch { }
        }

        public BitmapSource CaptureCurrentFrame()
        {
            try
            {
                int w = Math.Max(1, (int)ActualWidth);
                int h = Math.Max(1, (int)ActualHeight);
                var rtb = new RenderTargetBitmap(w, h, 96, 96, PixelFormats.Pbgra32);
                rtb.Render(this);
                rtb.Freeze();
                return rtb;
            }
            catch { return null; }
        }

        public void SetSlideImage(string file, string fit, string effect)
        {
            if (_disposed || string.IsNullOrEmpty(file) || !File.Exists(file)) return;
            Stretch stretch = ToStretch(fit);
            int epoch = ++_slideEpoch;

            if (_image == null)
            {
                Clear();
                _curFile = file;
                _curType = "image";
                int maxW = (int)Math.Max(1280, SystemParameters.PrimaryScreenWidth);
                BitmapSource bmp = WpfSlideAnimator.LoadWpfImage(file, maxW);
                if (bmp == null) return;
                _image = new Image { Source = bmp, Stretch = stretch };
                RenderOptions.SetBitmapScalingMode(_image, BitmapScalingMode.HighQuality);
                Children.Add(_image);
                return;
            }

            if (string.Equals(_curFile, file, StringComparison.OrdinalIgnoreCase))
            {
                _image.Stretch = stretch;
                return;
            }

            int decodeW = (int)Math.Max(1280, ActualWidth > 0 ? ActualWidth : SystemParameters.PrimaryScreenWidth);
            string concrete = TransitionKinds.Resolve(effect);
            Task.Run(() => WpfSlideAnimator.LoadWpfImage(file, decodeW)).ContinueWith(t =>
            {
                BitmapSource bmp = t.Result;
                if (bmp == null || _disposed || epoch != _slideEpoch) return;
                Dispatcher.BeginInvoke(new Action(() =>
                {
                    if (_disposed || epoch != _slideEpoch) return;
                    if (_gifTimer != null) { _gifTimer.Stop(); _gifTimer = null; }
                    if (_gifBitmap != null) { try { ImageAnimator.StopAnimate(_gifBitmap, (s, e) => { }); } catch { } _gifBitmap.Dispose(); _gifBitmap = null; }
                    _gifWb = null;
                    if (_video != null) { try { _video.Stop(); _video.Close(); } catch { } Children.Remove(_video); _video = null; }

                    Image oldImg = _image;
                    var nextImg = new Image { Source = bmp, Stretch = stretch };
                    RenderOptions.SetBitmapScalingMode(nextImg, BitmapScalingMode.HighQuality);
                    Children.Add(nextImg);
                    _image = nextImg;
                    _curFile = file;
                    _curType = "image";

                    WpfSlideAnimator.Transition(this, nextImg, oldImg, concrete, () =>
                    {
                        if (_disposed) return;
                        if (oldImg != null && Children.Contains(oldImg)) Children.Remove(oldImg);
                        for (int i = Children.Count - 1; i >= 0; i--)
                        {
                            var child = Children[i];
                            if (child != _image) Children.RemoveAt(i);
                        }
                    });
                }));
            });
        }

        public void Clear()
        {
            _slideEpoch++;
            if (_gifTimer != null) { _gifTimer.Stop(); _gifTimer = null; }
            if (_gifBitmap != null) { try { ImageAnimator.StopAnimate(_gifBitmap, (s, e) => { }); } catch { } _gifBitmap.Dispose(); _gifBitmap = null; }
            _gifWb = null;
            if (_video != null)
            {
                try { _video.Stop(); _video.Close(); } catch { }
                _video = null;
            }
            _image = null;
            Children.Clear();
            _curFile = "";
            _curType = "";
        }

        public void Dispose()
        {
            _disposed = true;
            Clear();
        }
    }
}
