using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;

namespace YxLiveWallpaper
{
    public static class TransitionKinds
    {
        private static readonly Random Rng = new Random();
        private static readonly string[] ConcreteEffects = { "fade", "zoom", "slide_left", "slide_up", "wipe", "circle" };

        public static readonly string[][] Options = new[]
        {
            new[] { "fade", "淡入淡出" },
            new[] { "zoom", "缩放融入" },
            new[] { "slide_left", "左滑切入" },
            new[] { "slide_up", "上滑切入" },
            new[] { "wipe", "柔光擦除" },
            new[] { "circle", "中心扩散" },
            new[] { "random", "随机特效" },
        };

        public static string Normalize(string key)
        {
            string k = (key ?? "").Trim().ToLowerInvariant();
            foreach (var opt in Options)
            {
                if (opt[0] == k) return k;
            }
            return "fade";
        }

        public static string Resolve(string key)
        {
            string k = Normalize(key);
            if (k == "random")
            {
                return ConcreteEffects[Rng.Next(ConcreteEffects.Length)];
            }
            return k;
        }
    }

    public sealed class PreFittedSlide : IDisposable
    {
        public string FilePath { get; private set; }
        public string Fit { get; private set; }
        public int Width { get; private set; }
        public int Height { get; private set; }
        public Bitmap Bitmap { get; private set; }
        public IntPtr HBitmap { get; private set; }

        private PreFittedSlide() { }

        public static PreFittedSlide Create(string file, string fit, int width, int height)
        {
            if (string.IsNullOrEmpty(file) || !File.Exists(file)) return null;
            int w = Math.Max(1, width);
            int h = Math.Max(1, height);
            string normFit = string.IsNullOrEmpty(fit) ? "cover" : fit;

            Bitmap srcBmp = null;
            Bitmap dst = null;
            IntPtr hbm = IntPtr.Zero;
            try
            {
                srcBmp = LoadSourceBitmap(file, w, h);
                if (srcBmp == null) return null;

                dst = new Bitmap(w, h, System.Drawing.Imaging.PixelFormat.Format32bppPArgb);
                using (var g = Graphics.FromImage(dst))
                {
                    g.Clear(System.Drawing.Color.Black);
                    g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                    g.CompositingQuality = CompositingQuality.HighSpeed;
                    g.PixelOffsetMode = PixelOffsetMode.Half;

                    int iw = Math.Max(1, srcBmp.Width);
                    int ih = Math.Max(1, srcBmp.Height);
                    if (normFit == "fill")
                    {
                        g.DrawImage(srcBmp, 0, 0, w, h);
                    }
                    else
                    {
                        double scale = (normFit == "contain")
                            ? Math.Min((double)w / iw, (double)h / ih)
                            : Math.Max((double)w / iw, (double)h / ih);
                        float dw = (float)(iw * scale);
                        float dh = (float)(ih * scale);
                        g.DrawImage(srcBmp, (w - dw) / 2f, (h - dh) / 2f, dw, dh);
                    }
                }
                hbm = dst.GetHbitmap(System.Drawing.Color.Black);
                return new PreFittedSlide
                {
                    FilePath = file,
                    Fit = normFit,
                    Width = w,
                    Height = h,
                    Bitmap = dst,
                    HBitmap = hbm,
                };
            }
            catch
            {
                if (hbm != IntPtr.Zero) try { Win32.DeleteObject(hbm); } catch { }
                if (dst != null) dst.Dispose();
                return null;
            }
            finally
            {
                if (srcBmp != null) srcBmp.Dispose();
            }
        }

        private static Bitmap LoadSourceBitmap(string file, int targetW, int targetH)
        {
            if (!MediaKinds.IsWebp(file))
            {
                try
                {
                    byte[] bytes = File.ReadAllBytes(file);
                    var ms = new MemoryStream(bytes);
                    using (var raw = System.Drawing.Image.FromStream(ms))
                    {
                        // Pre-scale if huge (> 2x screen) so we don't keep giant bitmaps around
                        int rw = raw.Width, rh = raw.Height;
                        if (rw > targetW * 1.5 || rh > targetH * 1.5)
                        {
                            double s = Math.Max((double)targetW / rw, (double)targetH / rh);
                            int nw = Math.Max(targetW, (int)Math.Ceiling(rw * s));
                            int nh = Math.Max(targetH, (int)Math.Ceiling(rh * s));
                            var small = new Bitmap(nw, nh, System.Drawing.Imaging.PixelFormat.Format32bppPArgb);
                            using (var g = Graphics.FromImage(small))
                            {
                                g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                                g.DrawImage(raw, 0, 0, nw, nh);
                            }
                            ms.Dispose();
                            return small;
                        }
                        var copy = new Bitmap(rw, rh, System.Drawing.Imaging.PixelFormat.Format32bppPArgb);
                        using (var g = Graphics.FromImage(copy)) g.DrawImage(raw, 0, 0, rw, rh);
                        ms.Dispose();
                        return copy;
                    }
                }
                catch { }
            }

            // Fallback via IShellItemImageFactory (supports WebP / AVIF / HEIC cleanly)
            try
            {
                BitmapSource src = Win32.GetThumbnail(file, targetW, targetH);
                if (src == null) return null;
                var conv = new FormatConvertedBitmap(src, PixelFormats.Pbgra32, null, 0);
                int w = conv.PixelWidth, h = conv.PixelHeight;
                var bmp = new Bitmap(w, h, System.Drawing.Imaging.PixelFormat.Format32bppPArgb);
                var data = bmp.LockBits(new Rectangle(0, 0, w, h), ImageLockMode.WriteOnly, System.Drawing.Imaging.PixelFormat.Format32bppPArgb);
                try
                {
                    conv.CopyPixels(Int32Rect.Empty, data.Scan0, data.Stride * h, data.Stride);
                }
                finally
                {
                    bmp.UnlockBits(data);
                }
                return bmp;
            }
            catch { return null; }
        }

        public void Dispose()
        {
            if (HBitmap != IntPtr.Zero)
            {
                try { Win32.DeleteObject(HBitmap); } catch { }
                HBitmap = IntPtr.Zero;
            }
            if (Bitmap != null)
            {
                try { Bitmap.Dispose(); } catch { }
                Bitmap = null;
            }
        }
    }

    public static class SlideGdiRenderer
    {
        public static double EaseInOutCubic(double t)
        {
            if (t <= 0) return 0;
            if (t >= 1) return 1;
            return t < 0.5 ? (4.0 * t * t * t) : (1.0 - Math.Pow(-2.0 * t + 2.0, 3.0) / 2.0);
        }

        public static void PaintTransition(Graphics g, int cw, int ch, PreFittedSlide prev, PreFittedSlide cur, string concreteEffect, double progress)
        {
            if (cur == null || cur.HBitmap == IntPtr.Zero) return;
            double e = EaseInOutCubic(progress);

            IntPtr dstHdc = g.GetHdc();
            IntPtr dcCur = IntPtr.Zero;
            IntPtr dcPrev = IntPtr.Zero;
            IntPtr bufDc = IntPtr.Zero;
            IntPtr bufHbm = IntPtr.Zero;
            IntPtr oldBufObj = IntPtr.Zero;
            IntPtr oldCurObj = IntPtr.Zero;
            IntPtr oldPrevObj = IntPtr.Zero;
            try
            {
                dcCur = Win32.CreateCompatibleDC(dstHdc);
                oldCurObj = Win32.SelectObject(dcCur, cur.HBitmap);

                if (prev == null || prev.HBitmap == IntPtr.Zero || e >= 0.999)
                {
                    Win32.BitBlt(dstHdc, 0, 0, cw, ch, dcCur, 0, 0, Win32.SRCCOPY);
                    return;
                }

                // Double-buffered offscreen composition DC inside WorkerW prevents any tearing
                bufDc = Win32.CreateCompatibleDC(dstHdc);
                using (var backBmp = new Bitmap(cw, ch, System.Drawing.Imaging.PixelFormat.Format32bppPArgb))
                {
                    bufHbm = backBmp.GetHbitmap(System.Drawing.Color.Black);
                    oldBufObj = Win32.SelectObject(bufDc, bufHbm);

                    dcPrev = Win32.CreateCompatibleDC(dstHdc);
                    oldPrevObj = Win32.SelectObject(dcPrev, prev.HBitmap);

                    if (concreteEffect == "slide_left")
                    {
                        int dx = (int)Math.Round(cw * e);
                        if (dx < cw) Win32.BitBlt(bufDc, -dx, 0, cw, ch, dcPrev, 0, 0, Win32.SRCCOPY);
                        Win32.BitBlt(bufDc, cw - dx, 0, cw, ch, dcCur, 0, 0, Win32.SRCCOPY);
                    }
                    else if (concreteEffect == "slide_up")
                    {
                        int dy = (int)Math.Round(ch * e);
                        if (dy < ch) Win32.BitBlt(bufDc, 0, -dy, cw, ch, dcPrev, 0, 0, Win32.SRCCOPY);
                        Win32.BitBlt(bufDc, 0, ch - dy, cw, ch, dcCur, 0, 0, Win32.SRCCOPY);
                    }
                    else if (concreteEffect == "zoom")
                    {
                        Win32.BitBlt(bufDc, 0, 0, cw, ch, dcPrev, 0, 0, Win32.SRCCOPY);
                        double scale = 1.12 - 0.12 * e;
                        int sw = Math.Max(1, (int)Math.Round(cw / scale));
                        int sh = Math.Max(1, (int)Math.Round(ch / scale));
                        int sx = Math.Max(0, (cw - sw) / 2);
                        int sy = Math.Max(0, (ch - sh) / 2);
                        byte alpha = (byte)Math.Max(0, Math.Min(255, (int)Math.Round(e * 255.0)));
                        var bf = new Win32.BLENDFUNCTION { BlendOp = 0, BlendFlags = 0, SourceConstantAlpha = alpha, AlphaFormat = 0 };
                        Win32.GdiAlphaBlend(bufDc, 0, 0, cw, ch, dcCur, sx, sy, sw, sh, bf);
                    }
                    else if (concreteEffect == "wipe")
                    {
                        Win32.BitBlt(bufDc, 0, 0, cw, ch, dcPrev, 0, 0, Win32.SRCCOPY);
                        int wipeX = (int)Math.Round(cw * e);
                        int feather = Math.Min(120, cw / 10);
                        int solidW = Math.Max(0, wipeX - feather);
                        if (solidW > 0)
                        {
                            Win32.BitBlt(bufDc, 0, 0, solidW, ch, dcCur, 0, 0, Win32.SRCCOPY);
                        }
                        if (wipeX > solidW)
                        {
                            int bands = 12;
                            int totalBand = wipeX - solidW;
                            int step = Math.Max(1, totalBand / bands);
                            for (int bx = solidW; bx < wipeX; bx += step)
                            {
                                int bw = Math.Min(step, wipeX - bx);
                                double frac = 1.0 - (double)(bx - solidW) / Math.Max(1, totalBand);
                                byte alpha = (byte)Math.Max(0, Math.Min(255, (int)Math.Round(frac * 255.0)));
                                var bf = new Win32.BLENDFUNCTION { BlendOp = 0, BlendFlags = 0, SourceConstantAlpha = alpha, AlphaFormat = 0 };
                                Win32.GdiAlphaBlend(bufDc, bx, 0, bw, ch, dcCur, bx, 0, bw, ch, bf);
                            }
                        }
                    }
                    else if (concreteEffect == "circle")
                    {
                        Win32.BitBlt(bufDc, 0, 0, cw, ch, dcPrev, 0, 0, Win32.SRCCOPY);
                        double maxR = Math.Sqrt((cw / 2.0) * (cw / 2.0) + (ch / 2.0) * (ch / 2.0)) + 4.0;
                        int rad = Math.Max(1, (int)Math.Round(maxR * e));
                        int cx = cw / 2, cy = ch / 2;
                        IntPtr rgn = Win32.CreateEllipticRgn(cx - rad, cy - rad, cx + rad, cy + rad);
                        if (rgn != IntPtr.Zero)
                        {
                            Win32.SelectClipRgn(bufDc, rgn);
                            Win32.BitBlt(bufDc, 0, 0, cw, ch, dcCur, 0, 0, Win32.SRCCOPY);
                            Win32.SelectClipRgn(bufDc, IntPtr.Zero);
                            Win32.DeleteObject(rgn);
                        }
                    }
                    else // fade
                    {
                        Win32.BitBlt(bufDc, 0, 0, cw, ch, dcPrev, 0, 0, Win32.SRCCOPY);
                        byte alpha = (byte)Math.Max(0, Math.Min(255, (int)Math.Round(e * 255.0)));
                        var bf = new Win32.BLENDFUNCTION { BlendOp = 0, BlendFlags = 0, SourceConstantAlpha = alpha, AlphaFormat = 0 };
                        Win32.GdiAlphaBlend(bufDc, 0, 0, cw, ch, dcCur, 0, 0, cw, ch, bf);
                    }

                    Win32.BitBlt(dstHdc, 0, 0, cw, ch, bufDc, 0, 0, Win32.SRCCOPY);
                }
            }
            finally
            {
                if (oldPrevObj != IntPtr.Zero && dcPrev != IntPtr.Zero) Win32.SelectObject(dcPrev, oldPrevObj);
                if (oldCurObj != IntPtr.Zero && dcCur != IntPtr.Zero) Win32.SelectObject(dcCur, oldCurObj);
                if (oldBufObj != IntPtr.Zero && bufDc != IntPtr.Zero) Win32.SelectObject(bufDc, oldBufObj);
                if (bufHbm != IntPtr.Zero) Win32.DeleteObject(bufHbm);
                if (dcPrev != IntPtr.Zero) Win32.DeleteDC(dcPrev);
                if (dcCur != IntPtr.Zero) Win32.DeleteDC(dcCur);
                if (bufDc != IntPtr.Zero) Win32.DeleteDC(bufDc);
                g.ReleaseHdc(dstHdc);
            }
        }
    }

    public static class WpfSlideAnimator
    {
        public static BitmapSource LoadWpfImage(string file, int maxWidth)
        {
            if (string.IsNullOrEmpty(file) || !File.Exists(file)) return null;
            if (!MediaKinds.IsWebp(file))
            {
                try
                {
                    var bi = new BitmapImage();
                    bi.BeginInit();
                    bi.UriSource = new Uri(file, UriKind.Absolute);
                    bi.DecodePixelWidth = Math.Max(640, maxWidth);
                    bi.CacheOption = BitmapCacheOption.OnLoad;
                    bi.EndInit();
                    bi.Freeze();
                    return bi;
                }
                catch { }
            }
            return Win32.GetThumbnail(file, Math.Max(640, maxWidth), Math.Max(360, maxWidth * 9 / 16));
        }

        public static void Transition(Grid stage, System.Windows.Controls.Image newImg, System.Windows.Controls.Image oldImg, string concreteEffect, Action onDone)
        {
            if (oldImg == null)
            {
                newImg.Opacity = 1;
                if (onDone != null) onDone();
                return;
            }

            double w = stage.ActualWidth > 0 ? stage.ActualWidth : SystemParameters.PrimaryScreenWidth;
            double h = stage.ActualHeight > 0 ? stage.ActualHeight : SystemParameters.PrimaryScreenHeight;
            var dur = TimeSpan.FromMilliseconds(720);
            var ease = new CubicEase { EasingMode = EasingMode.EaseInOut };

            if (concreteEffect == "slide_left")
            {
                var ttNew = new TranslateTransform(w, 0);
                var ttOld = new TranslateTransform(0, 0);
                newImg.RenderTransform = ttNew;
                oldImg.RenderTransform = ttOld;
                var aOld = new DoubleAnimation(0, -w, dur) { EasingFunction = ease };
                var aNew = new DoubleAnimation(w, 0, dur) { EasingFunction = ease };
                aNew.Completed += (s, e) => { newImg.RenderTransform = Transform.Identity; if (onDone != null) onDone(); };
                ttOld.BeginAnimation(TranslateTransform.XProperty, aOld);
                ttNew.BeginAnimation(TranslateTransform.XProperty, aNew);
            }
            else if (concreteEffect == "slide_up")
            {
                var ttNew = new TranslateTransform(0, h);
                var ttOld = new TranslateTransform(0, 0);
                newImg.RenderTransform = ttNew;
                oldImg.RenderTransform = ttOld;
                var aOld = new DoubleAnimation(0, -h, dur) { EasingFunction = ease };
                var aNew = new DoubleAnimation(h, 0, dur) { EasingFunction = ease };
                aNew.Completed += (s, e) => { newImg.RenderTransform = Transform.Identity; if (onDone != null) onDone(); };
                ttOld.BeginAnimation(TranslateTransform.YProperty, aOld);
                ttNew.BeginAnimation(TranslateTransform.YProperty, aNew);
            }
            else if (concreteEffect == "zoom")
            {
                var st = new ScaleTransform(1.12, 1.12);
                newImg.RenderTransformOrigin = new System.Windows.Point(0.5, 0.5);
                newImg.RenderTransform = st;
                newImg.Opacity = 0;
                var aOp = new DoubleAnimation(0, 1, dur) { EasingFunction = ease };
                var aSx = new DoubleAnimation(1.12, 1.0, dur) { EasingFunction = ease };
                var aSy = new DoubleAnimation(1.12, 1.0, dur) { EasingFunction = ease };
                aOp.Completed += (s, e) => { newImg.RenderTransform = Transform.Identity; if (onDone != null) onDone(); };
                st.BeginAnimation(ScaleTransform.ScaleXProperty, aSx);
                st.BeginAnimation(ScaleTransform.ScaleYProperty, aSy);
                newImg.BeginAnimation(UIElement.OpacityProperty, aOp);
            }
            else if (concreteEffect == "wipe")
            {
                var rg = new RectangleGeometry(new Rect(0, 0, 0, h));
                newImg.Clip = rg;
                newImg.Opacity = 0.25;
                var aRect = new RectAnimation(new Rect(0, 0, 0, h), new Rect(0, 0, w, h), dur) { EasingFunction = ease };
                var aOp = new DoubleAnimation(0.25, 1.0, TimeSpan.FromMilliseconds(420)) { EasingFunction = ease };
                aRect.Completed += (s, e) => { newImg.Clip = null; if (onDone != null) onDone(); };
                rg.BeginAnimation(RectangleGeometry.RectProperty, aRect);
                newImg.BeginAnimation(UIElement.OpacityProperty, aOp);
            }
            else if (concreteEffect == "circle")
            {
                double maxR = Math.Sqrt((w / 2.0) * (w / 2.0) + (h / 2.0) * (h / 2.0)) + 8.0;
                var eg = new EllipseGeometry(new System.Windows.Point(w / 2.0, h / 2.0), 0, 0);
                newImg.Clip = eg;
                var aRx = new DoubleAnimation(0, maxR, dur) { EasingFunction = ease };
                var aRy = new DoubleAnimation(0, maxR, dur) { EasingFunction = ease };
                aRx.Completed += (s, e) => { newImg.Clip = null; if (onDone != null) onDone(); };
                eg.BeginAnimation(EllipseGeometry.RadiusXProperty, aRx);
                eg.BeginAnimation(EllipseGeometry.RadiusYProperty, aRy);
            }
            else // fade
            {
                newImg.Opacity = 0;
                var aOp = new DoubleAnimation(0, 1, dur) { EasingFunction = ease };
                aOp.Completed += (s, e) => { if (onDone != null) onDone(); };
                newImg.BeginAnimation(UIElement.OpacityProperty, aOp);
            }
        }
    }
}
