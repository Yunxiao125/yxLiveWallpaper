using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net;
using System.Reflection;
using System.Text;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows;
using System.Windows.Media;
using Microsoft.Win32;

namespace YxLiveWallpaper
{
    public class HistoryItem
    {
        public long Time { get; set; }
        public string Target { get; set; } // "wallpaper" or "lock"
        public string File { get; set; }
        public string MediaType { get; set; }
        public string Fit { get; set; }
        public double WallScrim { get; set; }
        public string VideoConvertFormat { get; set; }
        public bool? WallAutoConvert { get; set; }
        public string LockConvertFormat { get; set; }
        public bool? LockAutoConvert { get; set; }
        public bool Muted { get; set; }
        public double Volume { get; set; }
        public bool Autostart { get; set; }
    }

    public class AppConfig
    {
        public string File { get; set; }
        public string MediaType { get; set; }
        public string Fit { get; set; }
        public double WallScrim { get; set; }
        public string VideoConvertFormat { get; set; }
        public bool? WallAutoConvert { get; set; }
        public string LockConvertFormat { get; set; }
        public bool? LockAutoConvert { get; set; }
        public bool Muted { get; set; }
        public double Volume { get; set; }
        public bool Autostart { get; set; }
        public bool WallActive { get; set; }

        public string LockFile { get; set; }
        public string LockMediaType { get; set; }
        public string LockFit { get; set; }
        public bool LockMuted { get; set; }
        public double LockVolume { get; set; }

        public string Pin { get; set; }
        public bool? UseFingerprint { get; set; }
        public int AutoLockMin { get; set; }
        public string LockHotkey { get; set; }
        public bool ShowLunar { get; set; }
        public bool ShowWeather { get; set; }
        public string WeatherCity { get; set; }
        public string WeatherText { get; set; }
        public long WeatherUpdatedAt { get; set; }
        public string Theme { get; set; }
        public string FontKey { get; set; }
        public string CustomTextColor { get; set; }
        public string CustomLogoPath { get; set; }
        public string ShortcutVersion { get; set; }
        public bool TrayHidden { get; set; }
        public bool WallSlideshowOn { get; set; }
        public List<string> WallSlides { get; set; }
        public int WallSlideIntervalSec { get; set; }
        public string WallSlideEffect { get; set; }
        public bool LockSlideshowOn { get; set; }
        public List<string> LockSlides { get; set; }
        public int LockSlideIntervalSec { get; set; }
        public string LockSlideEffect { get; set; }
        public string LockNameText { get; set; }
        public double LockNameFontSize { get; set; }
        public double LockNameSpinSpeed { get; set; }
        public double LockNameOffsetX { get; set; }
        public double LockNameOffsetY { get; set; }
        public List<string> Musics { get; set; }
        public double MusicVolume { get; set; }
        public bool MusicOn { get; set; }
        public string MusicMode { get; set; }
        public List<HistoryItem> History { get; set; }

        [ScriptIgnore]
        public string EffectiveLockFile { get { return !string.IsNullOrEmpty(LockFile) ? LockFile : File; } }

        [ScriptIgnore]
        public string EffectiveLockMediaType
        {
            get
            {
                if (!string.IsNullOrEmpty(LockFile))
                    return string.IsNullOrEmpty(LockMediaType) ? MediaKinds.Detect(LockFile) : LockMediaType;
                return MediaType;
            }
        }

        [ScriptIgnore]
        public string EffectiveLockFit
        {
            get
            {
                if (!string.IsNullOrEmpty(LockFile))
                    return string.IsNullOrEmpty(LockFit) ? "cover" : LockFit;
                return string.IsNullOrEmpty(Fit) ? "cover" : Fit;
            }
        }

        public List<string> GetValidWallSlides()
        {
            var res = new List<string>();
            if (WallSlides == null) return res;
            foreach (var f in WallSlides)
            {
                if (!string.IsNullOrEmpty(f) && System.IO.File.Exists(f)) res.Add(f);
            }
            return res;
        }

        public List<string> GetValidLockSlides()
        {
            var res = new List<string>();
            if (LockSlides == null) return res;
            foreach (var f in LockSlides)
            {
                if (!string.IsNullOrEmpty(f) && System.IO.File.Exists(f)) res.Add(f);
            }
            return res;
        }

        [ScriptIgnore]
        public bool EffectiveWallHasMedia
        {
            get
            {
                if (WallSlideshowOn && GetValidWallSlides().Count > 0) return true;
                return !string.IsNullOrEmpty(File) && System.IO.File.Exists(File);
            }
        }

        [ScriptIgnore]
        public bool EffectiveLockHasMedia
        {
            get
            {
                if (LockSlideshowOn && GetValidLockSlides().Count > 0) return true;
                string lf = EffectiveLockFile;
                return !string.IsNullOrEmpty(lf) && System.IO.File.Exists(lf);
            }
        }

        public AppConfig()
        {
            File = "";
            MediaType = "";
            Fit = "cover";
            Muted = true;
            Volume = 0.5;
            Autostart = false;
            WallActive = true;
            WallSlideshowOn = false;
            WallSlides = new List<string>();
            WallSlideIntervalSec = 15;
            WallSlideEffect = "fade";
            LockSlideshowOn = false;
            LockSlides = new List<string>();
            LockSlideIntervalSec = 15;
            LockSlideEffect = "fade";
            LockNameText = "";
            LockNameFontSize = 56;
            LockNameSpinSpeed = 1.0;
            LockNameOffsetX = 0;
            LockNameOffsetY = 0;
            LockFile = "";
            LockMediaType = "";
            LockFit = "cover";
            LockMuted = false;
            LockVolume = 0.5;
            Pin = "";
            UseFingerprint = true;
            AutoLockMin = 0;
            LockHotkey = "Ctrl+Alt+L";
            ShowLunar = true;
            ShowWeather = true;
            WeatherCity = "";
            WeatherText = "";
            WeatherUpdatedAt = 0;
            Theme = "bombarda";
            FontKey = "brush";
            CustomTextColor = "";
            CustomLogoPath = "";
            Musics = new List<string>();
            MusicVolume = 0.5;
            MusicOn = false;
            MusicMode = "list";
            History = new List<HistoryItem>();
        }
    }

    public static class MediaKinds
    {
        private static readonly HashSet<string> VideoExt = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
            { ".mp4", ".webm", ".mkv", ".mov", ".m4v", ".ogv", ".avi", ".wmv", ".flv", ".ts", ".m2ts", ".3gp", ".mpeg", ".mpg" };
        private static readonly HashSet<string> ImageExt = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
            { ".png", ".jpg", ".jpeg", ".bmp", ".gif", ".webp", ".tiff", ".ico", ".avif", ".heic" };

        public static string Detect(string path)
        {
            if (string.IsNullOrEmpty(path)) return "";
            string ext = Path.GetExtension(path);
            if (VideoExt.Contains(ext)) return "video";
            if (ImageExt.Contains(ext)) return "image";
            return "";
        }

        public static bool IsGif(string path)
        {
            return string.Equals(Path.GetExtension(path ?? ""), ".gif", StringComparison.OrdinalIgnoreCase);
        }

        public static bool IsWebp(string path)
        {
            return string.Equals(Path.GetExtension(path ?? ""), ".webp", StringComparison.OrdinalIgnoreCase);
        }

        public static bool UsesMpv(string path, string mediaType)
        {
            return mediaType == "video" || IsWebp(path);
        }
    }

    public static class ConfigStore
    {
        private static readonly JavaScriptSerializer Json = new JavaScriptSerializer { MaxJsonLength = int.MaxValue };

        public static string DirPath
        {
            get
            {
                string env = Environment.GetEnvironmentVariable("YX_DATA_DIR");
                if (!string.IsNullOrEmpty(env)) return env;
                return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "yxLiveWallpaper");
            }
        }
        public static string FilePath { get { return Path.Combine(DirPath, "config.json"); } }
        public static string BackupPath { get { return Path.Combine(DirPath, "config.bak.json"); } }
        public static string ConvertedWallpapersDir
        {
            get
            {
                string env = Environment.GetEnvironmentVariable("YX_WALLPAPERS_DIR");
                if (!string.IsNullOrEmpty(env)) return env;
                return Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "wallpapers");
            }
        }

        public static AppConfig Load()
        {
            AppConfig cfg = TryLoadFile(FilePath) ?? TryLoadFile(BackupPath);
            if (cfg == null) cfg = new AppConfig();
            if (cfg.Musics == null) cfg.Musics = new List<string>();
            if (cfg.History == null) cfg.History = new List<HistoryItem>();
            if (cfg.WallSlides == null) cfg.WallSlides = new List<string>();
            if (cfg.LockSlides == null) cfg.LockSlides = new List<string>();
            if (cfg.WallSlideIntervalSec <= 0) cfg.WallSlideIntervalSec = 15;
            if (string.IsNullOrEmpty(cfg.WallSlideEffect)) cfg.WallSlideEffect = "fade";
            if (cfg.LockSlideIntervalSec <= 0) cfg.LockSlideIntervalSec = 15;
            if (string.IsNullOrEmpty(cfg.LockSlideEffect)) cfg.LockSlideEffect = "fade";
            if (double.IsNaN(cfg.LockNameFontSize) || cfg.LockNameFontSize < 18) cfg.LockNameFontSize = 56;
            if (cfg.LockNameFontSize > 140) cfg.LockNameFontSize = 140;
            if (double.IsNaN(cfg.LockNameSpinSpeed) || cfg.LockNameSpinSpeed < 0) cfg.LockNameSpinSpeed = 1.0;
            if (cfg.LockNameSpinSpeed > 5.0) cfg.LockNameSpinSpeed = 5.0;
            if (double.IsNaN(cfg.LockNameOffsetX) || cfg.LockNameOffsetX < -900) cfg.LockNameOffsetX = Math.Max(-900, Math.Min(900, double.IsNaN(cfg.LockNameOffsetX) ? 0 : cfg.LockNameOffsetX));
            if (cfg.LockNameOffsetX > 900) cfg.LockNameOffsetX = 900;
            if (double.IsNaN(cfg.LockNameOffsetY) || cfg.LockNameOffsetY < -34) cfg.LockNameOffsetY = Math.Max(-34, Math.Min(900, double.IsNaN(cfg.LockNameOffsetY) ? 0 : cfg.LockNameOffsetY));
            if (cfg.LockNameOffsetY > 900) cfg.LockNameOffsetY = 900;
            if (string.IsNullOrEmpty(cfg.Fit)) cfg.Fit = "cover";
            if (double.IsNaN(cfg.WallScrim) || cfg.WallScrim < 0) cfg.WallScrim = 0;
            if (cfg.WallScrim > 0.90) cfg.WallScrim = 0.90;
            if (string.IsNullOrEmpty(cfg.VideoConvertFormat)) cfg.VideoConvertFormat = "webm";
            if (cfg.WallAutoConvert == null) cfg.WallAutoConvert = true;
            if (string.IsNullOrEmpty(cfg.LockConvertFormat)) cfg.LockConvertFormat = "webm";
            if (cfg.LockAutoConvert == null) cfg.LockAutoConvert = true;
            if (cfg.UseFingerprint == null) cfg.UseFingerprint = true;
            if (string.IsNullOrEmpty(cfg.LockFit)) cfg.LockFit = "cover";
            if (string.IsNullOrEmpty(cfg.Theme)) cfg.Theme = "bombarda";
            if (string.IsNullOrEmpty(cfg.FontKey)) cfg.FontKey = "brush";
            if (string.IsNullOrEmpty(cfg.LockHotkey)) cfg.LockHotkey = "Ctrl+Alt+L";
            if (string.IsNullOrEmpty(cfg.MusicMode)) cfg.MusicMode = "list";
            if (DeduplicateHistory(cfg.History)) Save(cfg);
            return cfg;
        }

        public static string HistoryKey(string file)
        {
            if (string.IsNullOrEmpty(file)) return "";
            try
            {
                string name = Path.GetFileName(file.Trim());
                return string.IsNullOrEmpty(name) ? file.Trim() : name;
            }
            catch { return file.Trim(); }
        }

        public static bool DeduplicateHistory(List<HistoryItem> history)
        {
            if (history == null || history.Count <= 1) return false;
            var bestByKey = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            var keepIndices = new HashSet<int>();
            for (int i = 0; i < history.Count; i++)
            {
                var item = history[i];
                if (item == null || string.IsNullOrEmpty(item.File)) continue;
                string key = HistoryKey(item.File);
                if (string.IsNullOrEmpty(key)) continue;

                int prevIdx;
                if (!bestByKey.TryGetValue(key, out prevIdx))
                {
                    bestByKey[key] = i;
                    keepIndices.Add(i);
                }
                else
                {
                    var prev = history[prevIdx];
                    bool prevExists = !string.IsNullOrEmpty(prev.File) && System.IO.File.Exists(prev.File);
                    bool curExists = System.IO.File.Exists(item.File);
                    if (!prevExists && curExists)
                    {
                        keepIndices.Remove(prevIdx);
                        bestByKey[key] = i;
                        keepIndices.Add(i);
                    }
                }
            }
            if (keepIndices.Count == history.Count) return false;
            var deduped = new List<HistoryItem>(keepIndices.Count);
            for (int i = 0; i < history.Count; i++)
            {
                if (keepIndices.Contains(i)) deduped.Add(history[i]);
            }
            history.Clear();
            history.AddRange(deduped);
            return true;
        }

        private static AppConfig TryLoadFile(string path)
        {
            try
            {
                if (!System.IO.File.Exists(path)) return null;
                string raw = System.IO.File.ReadAllText(path);
                if (string.IsNullOrWhiteSpace(raw)) return null;

                var cfg = Json.Deserialize<AppConfig>(raw);
                if (cfg == null) return null;

                // Migrate legacy lowercase Electron config fields if present
                var dict = Json.DeserializeObject(raw) as Dictionary<string, object>;
                if (dict != null && string.IsNullOrEmpty(cfg.File) && dict.ContainsKey("file"))
                {
                    cfg.File = Convert.ToString(dict["file"]) ?? "";
                    cfg.MediaType = dict.ContainsKey("type") ? (Convert.ToString(dict["type"]) ?? MediaKinds.Detect(cfg.File)) : MediaKinds.Detect(cfg.File);
                    if (dict.ContainsKey("fit")) cfg.Fit = Convert.ToString(dict["fit"]) ?? "cover";
                    if (dict.ContainsKey("muted")) cfg.Muted = Convert.ToBoolean(dict["muted"]);
                    if (dict.ContainsKey("volume")) cfg.Volume = Convert.ToDouble(dict["volume"]);
                    if (dict.ContainsKey("autostart")) cfg.Autostart = Convert.ToBoolean(dict["autostart"]);
                    if (dict.ContainsKey("pin")) cfg.Pin = Convert.ToString(dict["pin"]) ?? "";
                    if (dict.ContainsKey("history") && dict["history"] is object[])
                    {
                        var hist = new List<HistoryItem>();
                        foreach (var obj in (object[])dict["history"])
                        {
                            var hd = obj as Dictionary<string, object>;
                            if (hd == null || !hd.ContainsKey("file")) continue;
                            hist.Add(new HistoryItem
                            {
                                Time = hd.ContainsKey("time") ? Convert.ToInt64(hd["time"]) : 0,
                                File = Convert.ToString(hd["file"]) ?? "",
                                MediaType = hd.ContainsKey("type") ? (Convert.ToString(hd["type"]) ?? "") : "",
                                Fit = hd.ContainsKey("fit") ? (Convert.ToString(hd["fit"]) ?? "cover") : "cover",
                                Muted = hd.ContainsKey("muted") && Convert.ToBoolean(hd["muted"]),
                                Volume = hd.ContainsKey("volume") ? Convert.ToDouble(hd["volume"]) : 0.5,
                                Autostart = hd.ContainsKey("autostart") && Convert.ToBoolean(hd["autostart"]),
                            });
                        }
                        cfg.History = hist;
                    }
                }
                return cfg;
            }
            catch { return null; }
        }

        public static void Save(AppConfig cfg)
        {
            try
            {
                Directory.CreateDirectory(DirPath);
                string json = Json.Serialize(cfg);
                string tmp = FilePath + ".tmp";
                System.IO.File.WriteAllText(tmp, json);
                if (System.IO.File.Exists(FilePath))
                {
                    try { System.IO.File.Copy(FilePath, BackupPath, true); } catch { }
                    System.IO.File.Delete(FilePath);
                }
                System.IO.File.Move(tmp, FilePath);
            }
            catch { }
        }

        public static void SetAutostart(bool enable)
        {
            try
            {
                using (var key = Registry.CurrentUser.OpenSubKey(@"SOFTWARE\Microsoft\Windows\CurrentVersion\Run", true))
                {
                    if (key == null) return;
                    if (enable)
                    {
                        string exe = System.Diagnostics.Process.GetCurrentProcess().MainModule.FileName;
                        key.SetValue("yxLiveWallpaper", "\"" + exe + "\" --hidden");
                    }
                    else
                    {
                        key.DeleteValue("yxLiveWallpaper", false);
                    }
                }
            }
            catch { }
        }
    }

    public static class ThemeManager
    {
        public class Palette
        {
            public string Name;
            public Color BgBase, BgBar, Surface, Surface2, SurfaceHover, Border, BorderStrong;
            public Color TitleCore, H2Color, Text, TextStrong, Muted, Dim, Accent, BtnGradA, BtnGradB;
            public Color GlowCore, GlowStroke, GlowHalo, CardCenter;
            public bool DarkCoreGlow;
        }

        public static readonly Dictionary<string, Palette> Palettes = new Dictionary<string, Palette>
        {
            {
                "obsidian", new Palette
            {
                Name = "暗夜墨黑金晕",
                BgBase = (Color)ColorConverter.ConvertFromString("#070B10"),
                BgBar = (Color)ColorConverter.ConvertFromString("#0A0E14"),
                Surface = (Color)ColorConverter.ConvertFromString("#11151C"),
                Surface2 = (Color)ColorConverter.ConvertFromString("#0B0F15"),
                SurfaceHover = (Color)ColorConverter.ConvertFromString("#22262E"),
                Border = (Color)ColorConverter.ConvertFromString("#4A4231"),
                BorderStrong = (Color)ColorConverter.ConvertFromString("#E8D8A8"),
                TitleCore = (Color)ColorConverter.ConvertFromString("#FAF4DC"),
                H2Color = (Color)ColorConverter.ConvertFromString("#F0E2B6"),
                Text = (Color)ColorConverter.ConvertFromString("#E8DFC6"),
                TextStrong = (Color)ColorConverter.ConvertFromString("#FAF4DC"),
                Muted = (Color)ColorConverter.ConvertFromString("#B4AA8E"),
                Dim = (Color)ColorConverter.ConvertFromString("#7F7864"),
                Accent = (Color)ColorConverter.ConvertFromString("#D6CAA2"),
                BtnGradA = (Color)ColorConverter.ConvertFromString("#161920"),
                BtnGradB = (Color)ColorConverter.ConvertFromString("#2A261B"),
                GlowCore = (Color)ColorConverter.ConvertFromString("#08090B"),
                GlowStroke = (Color)ColorConverter.ConvertFromString("#FAF4DC"),
                GlowHalo = (Color)ColorConverter.ConvertFromString("#D6CAA2"),
                CardCenter = (Color)ColorConverter.ConvertFromString("#1A2836"),
                DarkCoreGlow = true,
            }
            },
            {
                "patronus", new Palette
            {
                Name = "守护神暗黑冰蓝",
                BgBase = (Color)ColorConverter.ConvertFromString("#050B12"),
                BgBar = (Color)ColorConverter.ConvertFromString("#07101A"),
                Surface = (Color)ColorConverter.ConvertFromString("#09141F"),
                Surface2 = (Color)ColorConverter.ConvertFromString("#060E17"),
                SurfaceHover = (Color)ColorConverter.ConvertFromString("#12263A"),
                Border = (Color)ColorConverter.ConvertFromString("#1E3E5C"),
                BorderStrong = (Color)ColorConverter.ConvertFromString("#60D0F2"),
                TitleCore = (Color)ColorConverter.ConvertFromString("#9EEBFF"),
                H2Color = (Color)ColorConverter.ConvertFromString("#BFEFFF"),
                Text = (Color)ColorConverter.ConvertFromString("#D4F0FB"),
                TextStrong = (Color)ColorConverter.ConvertFromString("#ECFBFF"),
                Muted = (Color)ColorConverter.ConvertFromString("#84B8CF"),
                Dim = (Color)ColorConverter.ConvertFromString("#5B8CA4"),
                Accent = (Color)ColorConverter.ConvertFromString("#60D0F2"),
                BtnGradA = (Color)ColorConverter.ConvertFromString("#072030"),
                BtnGradB = (Color)ColorConverter.ConvertFromString("#124866"),
                GlowCore = (Color)ColorConverter.ConvertFromString("#0A293D"),
                GlowStroke = (Color)ColorConverter.ConvertFromString("#DAF8FF"),
                GlowHalo = (Color)ColorConverter.ConvertFromString("#60D0F2"),
                CardCenter = (Color)ColorConverter.ConvertFromString("#1A4E68"),
                DarkCoreGlow = true,
            }
            },
            {
                "bombarda", new Palette
            {
                Name = "爆破圣银星尘",
                BgBase = (Color)ColorConverter.ConvertFromString("#12161A"),
                BgBar = (Color)ColorConverter.ConvertFromString("#0F1317"),
                Surface = (Color)ColorConverter.ConvertFromString("#181E24"),
                Surface2 = (Color)ColorConverter.ConvertFromString("#11161B"),
                SurfaceHover = (Color)ColorConverter.ConvertFromString("#242D36"),
                Border = (Color)ColorConverter.ConvertFromString("#36434F"),
                BorderStrong = (Color)ColorConverter.ConvertFromString("#CBD7E3"),
                TitleCore = (Color)ColorConverter.ConvertFromString("#F4F7FA"),
                H2Color = (Color)ColorConverter.ConvertFromString("#ECF2F7"),
                Text = (Color)ColorConverter.ConvertFromString("#E2E8EF"),
                TextStrong = (Color)ColorConverter.ConvertFromString("#F4F7FA"),
                Muted = (Color)ColorConverter.ConvertFromString("#9AA8B6"),
                Dim = (Color)ColorConverter.ConvertFromString("#6C7A88"),
                Accent = (Color)ColorConverter.ConvertFromString("#CFDBE6"),
                BtnGradA = (Color)ColorConverter.ConvertFromString("#1B2229"),
                BtnGradB = (Color)ColorConverter.ConvertFromString("#343E48"),
                GlowCore = (Color)ColorConverter.ConvertFromString("#F4F7FA"),
                GlowStroke = (Color)ColorConverter.ConvertFromString("#EBF2F8"),
                GlowHalo = (Color)ColorConverter.ConvertFromString("#BAC8D4"),
                CardCenter = (Color)ColorConverter.ConvertFromString("#343C42"),
                DarkCoreGlow = false,
            }
            },
        };

        public static Palette GetPalette(string themeKey)
        {
            Palette p;
            if (!Palettes.TryGetValue(themeKey ?? "", out p)) p = Palettes["bombarda"];
            return p;
        }

        public static string FontsDir
        {
            get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "yxLiveWallpaper", "fonts"); }
        }

        private static string EnsureFontDir(string subDir, string ttfName)
        {
            string dir = Path.Combine(FontsDir, subDir);
            string dst = Path.Combine(dir, ttfName);
            if (!File.Exists(dst) || new FileInfo(dst).Length == 0)
            {
                try
                {
                    Directory.CreateDirectory(dir);
                    using (var raw = Assembly.GetExecutingAssembly().GetManifestResourceStream(ttfName + ".gz"))
                    {
                        if (raw != null)
                        {
                            using (var gz = new GZipStream(raw, CompressionMode.Decompress))
                            using (var fs = File.Create(dst))
                            {
                                gz.CopyTo(fs);
                            }
                        }
                    }
                }
                catch { }
            }
            return new Uri(dir.TrimEnd('\\') + "\\").AbsoluteUri;
        }

        public static FontFamily BuildFontFamily(string fontKey)
        {
            if (fontKey == "song") return new FontFamily("SimSun, NSimSun, Songti SC");

            string en = EnsureFontDir("en", "hp-en.ttf") + "#Cinzel Mixed";
            if (fontKey == "magic")
            {
                string cn = EnsureFontDir("magic", "hp-cn.ttf") + "#哈利波特魔幻宋云霄体";
                return new FontFamily(en + ", " + cn + ", Microsoft YaHei");
            }
            if (fontKey == "xiaowei")
            {
                string xw = EnsureFontDir("xiaowei", "hp-xiaowei.ttf") + "#ZCOOL XiaoWei";
                return new FontFamily(en + ", " + xw + ", Microsoft YaHei");
            }

            // default: brush (狂舞毛笔)
            string br = EnsureFontDir("brush", "hp-brush.ttf") + "#Ma Shan Zheng";
            return new FontFamily(en + ", " + br + ", Microsoft YaHei");
        }

        public static bool TryParseColor(string hex, out Color color)
        {
            color = Colors.White;
            if (string.IsNullOrWhiteSpace(hex)) return false;
            try
            {
                color = (Color)ColorConverter.ConvertFromString(hex.Trim());
                return true;
            }
            catch { return false; }
        }

        public static void Apply(ResourceDictionary res, string themeKey, string fontKey, string customTextColor = "")
        {
            Palette p = GetPalette(themeKey);

            res["BgBaseBrush"] = FreezeBrush(p.BgBase);
            res["BgBarBrush"] = FreezeBrush(p.BgBar);
            res["SurfaceBrush"] = FreezeBrush(p.Surface);
            res["Surface2Brush"] = FreezeBrush(p.Surface2);
            res["SurfaceHoverBrush"] = FreezeBrush(p.SurfaceHover);
            res["BorderBrush"] = FreezeBrush(p.Border);
            var g = new LinearGradientBrush(p.BtnGradA, p.BtnGradB, 35);
            g.Freeze();
            res["BtnBgBrush"] = g;

            Palette fp;
            Color c;
            if (!string.IsNullOrEmpty(customTextColor) && Palettes.TryGetValue(customTextColor, out fp))
            {
                res["BorderStrongBrush"] = FreezeBrush(fp.BorderStrong);
                res["TitleBrush"] = FreezeBrush(fp.TitleCore);
                res["H2Brush"] = FreezeBrush(fp.H2Color);
                res["TextBrush"] = FreezeBrush(fp.Text);
                res["TextStrongBrush"] = FreezeBrush(fp.TextStrong);
                res["MutedBrush"] = FreezeBrush(fp.Muted);
                res["DimBrush"] = FreezeBrush(fp.Dim);
                res["AccentBrush"] = FreezeBrush(fp.Accent);
            }
            else if (TryParseColor(customTextColor, out c))
            {
                res["TitleBrush"] = FreezeBrush(c);
                res["H2Brush"] = FreezeBrush(c);
                res["TextStrongBrush"] = FreezeBrush(c);
                res["TextBrush"] = FreezeBrush(Color.FromArgb(238, c.R, c.G, c.B));
                res["MutedBrush"] = FreezeBrush(Color.FromArgb(190, c.R, c.G, c.B));
                res["DimBrush"] = FreezeBrush(Color.FromArgb(150, c.R, c.G, c.B));
                res["AccentBrush"] = FreezeBrush(c);
                res["BorderStrongBrush"] = FreezeBrush(c);
            }
            else
            {
                res["BorderStrongBrush"] = FreezeBrush(p.BorderStrong);
                res["TitleBrush"] = FreezeBrush(p.TitleCore);
                res["H2Brush"] = FreezeBrush(p.H2Color);
                res["TextBrush"] = FreezeBrush(p.Text);
                res["TextStrongBrush"] = FreezeBrush(p.TextStrong);
                res["MutedBrush"] = FreezeBrush(p.Muted);
                res["DimBrush"] = FreezeBrush(p.Dim);
                res["AccentBrush"] = FreezeBrush(p.Accent);
            }

            res["AppFont"] = BuildFontFamily(fontKey);
        }

        private static SolidColorBrush FreezeBrush(Color c)
        {
            var b = new SolidColorBrush(c);
            b.Freeze();
            return b;
        }
    }

    public static class LunarHelper
    {
        private static readonly string[] TianGan = { "甲", "乙", "丙", "丁", "戊", "己", "庚", "辛", "壬", "癸" };
        private static readonly string[] DiZhi = { "子", "丑", "寅", "卯", "辰", "巳", "午", "未", "申", "酉", "戌", "亥" };
        private static readonly string[] Months = { "正", "二", "三", "四", "五", "六", "七", "八", "九", "十", "冬", "腊" };
        private static readonly string[] Days =
        {
            "初一", "初二", "初三", "初四", "初五", "初六", "初七", "初八", "初九", "初十",
            "十一", "十二", "十三", "十四", "十五", "十六", "十七", "十八", "十九", "二十",
            "廿一", "廿二", "廿三", "廿四", "廿五", "廿六", "廿七", "廿八", "廿九", "三十"
        };

        public static string FormatLunar(DateTime dt)
        {
            try
            {
                var cal = new ChineseLunisolarCalendar();
                if (dt < cal.MinSupportedDateTime || dt > cal.MaxSupportedDateTime) return "";
                int y = cal.GetYear(dt);
                int m = cal.GetMonth(dt);
                int d = cal.GetDayOfMonth(dt);
                int leap = cal.GetLeapMonth(y);

                string prefix = "";
                if (leap > 0)
                {
                    if (m == leap) { prefix = "闰"; m--; }
                    else if (m > leap) m--;
                }
                string gz = TianGan[(y - 4) % 10] + DiZhi[(y - 4) % 12];
                string mStr = (m >= 1 && m <= 12) ? (prefix + Months[m - 1] + "月") : "";
                string dStr = (d >= 1 && d <= 30) ? Days[d - 1] : "";
                return "农历" + gz + "年" + mStr + dStr;
            }
            catch { return ""; }
        }
    }

    public static class WeatherHelper
    {
        private static readonly JavaScriptSerializer Json = new JavaScriptSerializer();

        private static string IconForCode(string code)
        {
            if (code == "113") return "☀";
            if (code == "116") return "⛅";
            if (code == "119" || code == "122") return "☁";
            if (code == "143" || code == "248" || code == "260") return "🌫";
            if (code == "200" || code == "386" || code == "389" || code == "392" || code == "395") return "⛈";
            if (code == "179" || code == "227" || code == "230" || code == "323" || code == "326" || code == "329" || code == "332" || code == "335" || code == "338" || code == "368" || code == "371") return "❄";
            if (code == "176" || code == "263" || code == "266" || code == "293" || code == "296" || code == "299" || code == "302" || code == "305" || code == "308" || code == "353" || code == "356" || code == "359") return "🌧";
            return "🌤";
        }

        public static bool IsStale(AppConfig cfg)
        {
            long now = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
            return string.IsNullOrEmpty(cfg.WeatherText) || (now - cfg.WeatherUpdatedAt) > 1200;
        }

        public static Task<string> FetchAsync(AppConfig cfg)
        {
            return Task.Run(() =>
            {
                try
                {
                    ServicePointManager.SecurityProtocol = SecurityProtocolType.Tls12 | SecurityProtocolType.Tls11 | SecurityProtocolType.Tls;
                    string city = (cfg.WeatherCity ?? "").Trim();
                    string url = string.IsNullOrEmpty(city)
                        ? "https://wttr.in/?format=j1&lang=zh-cn"
                        : ("https://wttr.in/" + Uri.EscapeDataString(city) + "?format=j1&lang=zh-cn");

                    using (var wc = new WebClient { Encoding = Encoding.UTF8 })
                    {
                        wc.Headers[HttpRequestHeader.UserAgent] = "yxLiveWallpaper/2.0";
                        string body = wc.DownloadString(url);
                        var root = Json.DeserializeObject(body) as Dictionary<string, object>;
                        if (root == null) return "";

                        var condArr = root.ContainsKey("current_condition") ? root["current_condition"] as object[] : null;
                        if (condArr == null || condArr.Length == 0) return "";
                        var cond = condArr[0] as Dictionary<string, object>;
                        if (cond == null) return "";

                        string temp = cond.ContainsKey("temp_C") ? Convert.ToString(cond["temp_C"]) : "";
                        string code = cond.ContainsKey("weatherCode") ? Convert.ToString(cond["weatherCode"]) : "";
                        string desc = ReadNestedValue(cond, "lang_zh-cn") ?? ReadNestedValue(cond, "weatherDesc") ?? "";

                        string areaName = city;
                        if (string.IsNullOrEmpty(areaName) && root.ContainsKey("nearest_area"))
                        {
                            var areas = root["nearest_area"] as object[];
                            if (areas != null && areas.Length > 0)
                            {
                                areaName = ReadNestedValue(areas[0] as Dictionary<string, object>, "areaName") ?? "";
                            }
                        }

                        string icon = IconForCode(code);
                        string text = icon + " " + (string.IsNullOrEmpty(areaName) ? "" : (areaName + " · ")) + desc + (string.IsNullOrEmpty(temp) ? "" : (" " + temp + "°C"));
                        text = text.Trim();
                        if (!string.IsNullOrEmpty(text))
                        {
                            cfg.WeatherText = text;
                            cfg.WeatherUpdatedAt = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
                            ConfigStore.Save(cfg);
                        }
                        return text;
                    }
                }
                catch { return cfg.WeatherText ?? ""; }
            });
        }

        private static string ReadNestedValue(Dictionary<string, object> obj, string key)
        {
            if (obj == null || !obj.ContainsKey(key)) return null;
            var arr = obj[key] as object[];
            if (arr == null || arr.Length == 0) return null;
            var item = arr[0] as Dictionary<string, object>;
            if (item != null && item.ContainsKey("value")) return Convert.ToString(item["value"]);
            return null;
        }
    }
}
