using System;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;
using System.Windows.Media.Imaging;
using System.Windows.Media.Media3D;
using System.Windows.Shapes;

namespace YxLiveWallpaper
{
    internal struct GlowColorSpec
    {
        public Color Core, Stroke, Halo;
        public bool DarkCore;

        public static GlowColorSpec Resolve(string themeKey, string customColor)
        {
            string effectiveTheme = (!string.IsNullOrEmpty(customColor) && ThemeManager.Palettes.ContainsKey(customColor))
                ? customColor
                : themeKey;
            var pal = ThemeManager.GetPalette(effectiveTheme);
            var spec = new GlowColorSpec
            {
                Core = pal.GlowCore,
                Stroke = pal.GlowStroke,
                Halo = pal.GlowHalo,
                DarkCore = pal.DarkCoreGlow,
            };
            Color custom;
            if (!ThemeManager.Palettes.ContainsKey(customColor ?? "") && ThemeManager.TryParseColor(customColor, out custom))
            {
                spec.Core = (Color)ColorConverter.ConvertFromString("#08090B");
                spec.Stroke = custom;
                spec.Halo = custom;
                spec.DarkCore = true;
            }
            return spec;
        }
    }
    public class GlowTextControl : Grid
    {
        private readonly System.Windows.Shapes.Path _haloPath = new System.Windows.Shapes.Path();
        private readonly System.Windows.Shapes.Path _mainPath = new System.Windows.Shapes.Path();
        private string _text = "";
        private double _fontSize = 20;
        private FontWeight _fontWeight = FontWeights.Bold;
        private string _themeKey = "bombarda";
        private string _fontKey = "brush";
        private string _customColor = "";
        private double _strokeScale = 1.0;

        public GlowTextControl(string text, double fontSize, FontWeight weight, double strokeScale = 1.0)
        {
            _text = text ?? "";
            _fontSize = fontSize;
            _fontWeight = weight;
            _strokeScale = strokeScale;
            IsHitTestVisible = false;
            ClipToBounds = false;
            HorizontalAlignment = HorizontalAlignment.Center;
            VerticalAlignment = VerticalAlignment.Center;

            _haloPath.StrokeLineJoin = PenLineJoin.Round;
            _haloPath.StrokeStartLineCap = PenLineCap.Round;
            _haloPath.StrokeEndLineCap = PenLineCap.Round;

            _mainPath.StrokeLineJoin = PenLineJoin.Round;
            _mainPath.StrokeStartLineCap = PenLineCap.Round;
            _mainPath.StrokeEndLineCap = PenLineCap.Round;

            Children.Add(_haloPath);
            Children.Add(_mainPath);
        }

        public string Text
        {
            get { return _text; }
            set
            {
                string next = value ?? "";
                if (_text == next) return;
                _text = next;
                Rebuild();
            }
        }

        public void SetThemeAndFont(string themeKey, string fontKey, string customColor = "")
        {
            _themeKey = themeKey ?? "bombarda";
            _fontKey = fontKey ?? "brush";
            _customColor = customColor ?? "";
            Rebuild();
        }

        public void Rebuild()
        {
            if (string.IsNullOrEmpty(_text))
            {
                _haloPath.Data = null;
                _mainPath.Data = null;
                Width = 0;
                Height = 0;
                return;
            }

            var ff = ThemeManager.BuildFontFamily(_fontKey);
            var tf = new Typeface(ff, FontStyles.Normal, _fontWeight, FontStretches.Normal);
            var ft = new FormattedText(
                _text,
                CultureInfo.CurrentUICulture,
                FlowDirection.LeftToRight,
                tf,
                _fontSize,
                Brushes.White,
                1.0);

            var geo = ft.BuildGeometry(new Point(0, 0));
            geo.Freeze();

            var spec = GlowColorSpec.Resolve(_themeKey, _customColor);
            double stroke = Math.Max(0.45, Math.Min(1.7, _fontSize * 0.032)) * _strokeScale;
            if (!spec.DarkCore) stroke = Math.Max(0.25, stroke * 0.35);

            var haloBrush = new SolidColorBrush(spec.Halo); haloBrush.Freeze();
            var strokeBrush = new SolidColorBrush(spec.Stroke); strokeBrush.Freeze();
            var coreBrush = new SolidColorBrush(spec.Core); coreBrush.Freeze();

            double haloBlur = Math.Max(2.2, Math.Min(9.0, _fontSize * 0.13));
            double rimBlur = Math.Max(2.0, Math.Min(8.0, _fontSize * 0.11));

            _haloPath.Data = geo;
            _haloPath.Stroke = haloBrush;
            _haloPath.StrokeThickness = stroke * 1.45;
            _haloPath.Fill = null;
            _haloPath.Opacity = spec.DarkCore ? 0.65 : 0.4;
            _haloPath.Effect = new BlurEffect { Radius = haloBlur };

            _mainPath.Data = geo;
            _mainPath.Fill = coreBrush;
            _mainPath.Stroke = strokeBrush;
            _mainPath.StrokeThickness = stroke;
            _mainPath.Effect = new DropShadowEffect
            {
                Color = spec.Halo,
                BlurRadius = rimBlur,
                ShadowDepth = 0,
                Opacity = spec.DarkCore ? 0.72 : 0.42,
            };

            Width = Math.Ceiling(ft.Width) + 6;
            Height = Math.Ceiling(ft.Height) + 4;
        }
    }

    public class SpinName3DControl : Grid
    {
        private readonly Viewbox _vb = new Viewbox
        {
            Stretch = Stretch.Uniform,
            StretchDirection = StretchDirection.DownOnly,
        };
        private readonly Viewport3D _vp = new Viewport3D();
        private AxisAngleRotation3D _spinRot;
        private double _displayScale = 1.0;

        public SpinName3DControl(double displayScale = 1.0)
        {
            _displayScale = displayScale;
            IsHitTestVisible = false;
            ClipToBounds = false;
            _vb.Child = _vp;
            Children.Add(_vb);
        }

        public void Stop()
        {
            if (_spinRot != null)
            {
                try { _spinRot.BeginAnimation(AxisAngleRotation3D.AngleProperty, null); } catch { }
            }
        }

        public void Configure(string text, double fontSize, double spinSpeed, string themeKey, string fontKey, string customColor)
        {
            Stop();
            _vp.Children.Clear();
            string clean = (text ?? "").Trim();
            if (string.IsNullOrEmpty(clean))
            {
                Visibility = Visibility.Collapsed;
                _vp.Width = 0;
                _vp.Height = 0;
                return;
            }
            Visibility = Visibility.Visible;

            double fs = Math.Max(18.0, Math.Min(140.0, fontSize)) * _displayScale;
            var spec = GlowColorSpec.Resolve(themeKey, customColor);
            var ff = ThemeManager.BuildFontFamily(fontKey);
            var tf = new Typeface(ff, FontStyles.Normal, FontWeights.Bold, FontStretches.Normal);
            var ft = new FormattedText(clean, CultureInfo.CurrentUICulture, FlowDirection.LeftToRight, tf, fs, Brushes.White, 1.0);
            double maxSingleLineW = Math.Max(680.0, 1280.0 * _displayScale);
            if (clean.IndexOf('\n') >= 0 || ft.WidthIncludingTrailingWhitespace > maxSingleLineW)
            {
                ft.MaxTextWidth = maxSingleLineW;
                ft.TextAlignment = TextAlignment.Center;
            }
            var geo = ft.BuildGeometry(new Point(0, 0));
            geo.Freeze();

            Rect gb = geo.Bounds;
            if (gb.IsEmpty || gb.Width <= 0 || gb.Height <= 0)
                gb = new Rect(0, 0, Math.Max(1.0, ft.WidthIncludingTrailingWhitespace), Math.Max(1.0, ft.Height));

            double padX = Math.Max(20, fs * 0.36);
            double padY = Math.Max(16, fs * 0.30);
            double wPx = Math.Ceiling(gb.Width + padX * 2);
            double hPx = Math.Ceiling(gb.Height + padY * 2);
            double shiftX = (wPx - gb.Width) * 0.5 - gb.Left;
            double shiftY = (hPx - gb.Height) * 0.5 - gb.Top;

            double strokeW = Math.Max(1.0, fs * 0.036);
            if (!spec.DarkCore) strokeW = Math.Max(0.6, strokeW * 0.55);

            var haloC = Color.FromArgb(140, spec.Halo.R, spec.Halo.G, spec.Halo.B);
            var haloBrush = new SolidColorBrush(haloC); haloBrush.Freeze();
            var strokeBrush = new SolidColorBrush(spec.Stroke); strokeBrush.Freeze();
            var coreBrush = new SolidColorBrush(spec.Core); coreBrush.Freeze();
            var rimBrush = new SolidColorBrush(Color.FromArgb(220, spec.Halo.R, spec.Halo.G, spec.Halo.B)); rimBrush.Freeze();

            var frontTex = RenderLayerTexture(geo, wPx, hPx, shiftX, shiftY, coreBrush, strokeBrush, strokeW, haloBrush, strokeW * 2.2);
            var bodyTex = RenderLayerTexture(geo, wPx, hPx, shiftX, shiftY, rimBrush, rimBrush, strokeW * 1.15, haloBrush, strokeW * 1.6);

            double vpW = Math.Max(120, wPx * 1.38);
            double vpH = Math.Max(56, hPx * 1.44);
            _vp.Width = vpW;
            _vp.Height = vpH;

            double hh = 0.62;
            double hw = hh * (wPx / Math.Max(1.0, hPx));
            double vpAspect = vpW / Math.Max(1.0, vpH);
            double fovXDeg = 32.0;
            double halfFovXRad = (fovXDeg * 0.5) * Math.PI / 180.0;
            double tanX = Math.Tan(halfFovXRad);
            double sinX = Math.Sin(halfFovXRad);
            double tanY = tanX / Math.Max(0.25, vpAspect);
            double rXZ = Math.Sqrt(hw * hw + 0.055 * 0.055);
            double needZHorz = Math.Max((hw * 1.38) / tanX, (rXZ / sinX) * 1.15);
            double needZVert = rXZ + (hh * 1.18) / tanY;
            double camZ = Math.Max(4.2, Math.Max(needZHorz, needZVert));

            _vp.Camera = new PerspectiveCamera(new Point3D(0, 0, camZ), new Vector3D(0, 0, -1), new Vector3D(0, 1, 0), fovXDeg);

            var grp = new Model3DGroup();
            grp.Children.Add(new AmbientLight(Color.FromRgb(235, 235, 235)));
            grp.Children.Add(new DirectionalLight(Colors.White, new Vector3D(0.25, -0.35, -1.0)));

            var frontMat = new MaterialGroup();
            var frontImgBrush = new ImageBrush(frontTex); frontImgBrush.Freeze();
            frontMat.Children.Add(new DiffuseMaterial(frontImgBrush));
            frontMat.Children.Add(new EmissiveMaterial(frontImgBrush));

            // Never add SpecularMaterial on transparent image quads: WPF applies specular lighting across the full mesh rectangle
            var bodyMat = new MaterialGroup();
            var bodyImgBrush = new ImageBrush(bodyTex); bodyImgBrush.Freeze();
            bodyMat.Children.Add(new DiffuseMaterial(bodyImgBrush));
            var bodyEmitBrush = new ImageBrush(bodyTex) { Opacity = 0.35 }; bodyEmitBrush.Freeze();
            bodyMat.Children.Add(new EmissiveMaterial(bodyEmitBrush));

            // 9 volumetric slices give authentic 3D extruded depth from side angles
            for (int i = -3; i <= 3; i++)
            {
                double z = i * 0.012;
                grp.Children.Add(new GeometryModel3D(MakeQuad(hw, hh, z, false), bodyMat));
                grp.Children.Add(new GeometryModel3D(MakeQuad(hw, hh, z, true), bodyMat));
            }
            grp.Children.Add(new GeometryModel3D(MakeQuad(hw, hh, 0.048, false), frontMat));
            grp.Children.Add(new GeometryModel3D(MakeQuad(hw, hh, -0.048, true), frontMat));

            // Pure vertical Y-axis rotation centered on the exact glyph ink origin (no X tilt wobble)
            _spinRot = new AxisAngleRotation3D(new Vector3D(0, 1, 0), 0);
            grp.Transform = new RotateTransform3D(_spinRot);

            _vp.Children.Add(new ModelVisual3D { Content = grp });

            if (spinSpeed > 0.01)
            {
                double secPerRev = Math.Max(0.7, 4.5 / Math.Min(5.0, spinSpeed));
                var anim = new DoubleAnimation(0, 360, TimeSpan.FromSeconds(secPerRev))
                {
                    RepeatBehavior = RepeatBehavior.Forever,
                };
                _spinRot.BeginAnimation(AxisAngleRotation3D.AngleProperty, anim);
            }
        }

        public void SetAngle(double degrees)
        {
            Stop();
            if (_spinRot != null) _spinRot.Angle = degrees;
        }

        private static RenderTargetBitmap RenderLayerTexture(Geometry geo, double wPx, double hPx, double shiftX, double shiftY, Brush fill, Brush stroke, double strokeW, Brush haloBrush, double haloW)
        {
            double maxDim = Math.Max(wPx, hPx);
            double dpr = maxDim > 1400.0 ? Math.Max(1.0, Math.Min(2.0, 2800.0 / maxDim)) : 2.0;
            var dv = new DrawingVisual();
            using (var dc = dv.RenderOpen())
            {
                dc.PushTransform(new TranslateTransform(shiftX, shiftY));
                dc.DrawGeometry(null, new Pen(haloBrush, haloW) { LineJoin = PenLineJoin.Round }, geo);
                dc.DrawGeometry(fill, new Pen(stroke, strokeW) { LineJoin = PenLineJoin.Round }, geo);
            }
            int pxW = Math.Max(16, (int)Math.Ceiling(wPx * dpr));
            int pxH = Math.Max(16, (int)Math.Ceiling(hPx * dpr));
            var rtb = new RenderTargetBitmap(pxW, pxH, 96.0 * dpr, 96.0 * dpr, PixelFormats.Pbgra32);
            rtb.Render(dv);
            rtb.Freeze();
            return rtb;
        }

        private static MeshGeometry3D MakeQuad(double hw, double hh, double z, bool flipBack)
        {
            var m = new MeshGeometry3D();
            m.Positions.Add(new Point3D(-hw, hh, z));
            m.Positions.Add(new Point3D(hw, hh, z));
            m.Positions.Add(new Point3D(hw, -hh, z));
            m.Positions.Add(new Point3D(-hw, -hh, z));
            if (!flipBack)
            {
                m.TextureCoordinates.Add(new Point(0, 0));
                m.TextureCoordinates.Add(new Point(1, 0));
                m.TextureCoordinates.Add(new Point(1, 1));
                m.TextureCoordinates.Add(new Point(0, 1));
                m.TriangleIndices = new Int32Collection(new[] { 0, 3, 2, 0, 2, 1 });
            }
            else
            {
                m.TextureCoordinates.Add(new Point(1, 0));
                m.TextureCoordinates.Add(new Point(0, 0));
                m.TextureCoordinates.Add(new Point(0, 1));
                m.TextureCoordinates.Add(new Point(1, 1));
                m.TriangleIndices = new Int32Collection(new[] { 0, 1, 2, 0, 2, 3 });
            }
            return m;
        }
    }
}
