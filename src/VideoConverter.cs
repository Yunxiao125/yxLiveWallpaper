using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Text.RegularExpressions;
using System.Threading.Tasks;

namespace YxLiveWallpaper
{
    public class ConvertResult
    {
        public string OutputPath { get; set; }
        public string FileName { get; set; }
        public string Format { get; set; }
        public long SizeBytes { get; set; }
        public string FfmpegPath { get; set; }
    }

    public static class VideoConverter
    {
        public const long MaxWallpaperBytes = 24L * 1024L * 1024L;
        public const long MaxGifBytes = 64L * 1024L * 1024L;

        private sealed class EncodeTier
        {
            public string Codec;
            public int Width;
            public int Fps;
            public int Crf;
            public string Bitrate;
            public string MinRate;
            public string MaxRate;
            public int QMax;
            public int MaxSec;
            public int CpuUsed;
            public string Deadline;
            public int Colors;
            public string Dither;
            public string StatsMode;
            public int Quality;
            public int CompLevel;
        }

        public static string NormalizeFormat(string raw)
        {
            string v = (raw ?? "").Trim().ToLowerInvariant();
            if (v == "gif") return "gif";
            if (v == "webp") return "webp";
            return "webm";
        }

        public static string FindFfmpegBinary(string customPath = "")
        {
            if (!string.IsNullOrWhiteSpace(customPath) && File.Exists(customPath.Trim()))
                return customPath.Trim();

            string envPath = (Environment.GetEnvironmentVariable("FFMPEG_PATH") ?? "").Trim().Trim('"');
            if (!string.IsNullOrEmpty(envPath) && File.Exists(envPath)) return envPath;

            string baseDirCand = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "ffmpeg.exe");
            if (File.Exists(baseDirCand)) return baseDirCand;

            string localBin = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "yxLiveWallpaper", "bin", "ffmpeg.exe");
            if (File.Exists(localBin)) return localBin;

            string pathEnv = Environment.GetEnvironmentVariable("PATH") ?? "";
            foreach (string dir in pathEnv.Split(Path.PathSeparator))
            {
                string trimmed = (dir ?? "").Trim().Trim('"');
                if (string.IsNullOrEmpty(trimmed)) continue;
                try
                {
                    string cand = Path.Combine(trimmed, "ffmpeg.exe");
                    if (File.Exists(cand)) return cand;
                }
                catch { }
            }

            string home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            var condaRoots = new List<string>();
            string condaPrefix = Environment.GetEnvironmentVariable("CONDA_PREFIX");
            if (!string.IsNullOrEmpty(condaPrefix)) condaRoots.Add(condaPrefix);
            condaRoots.Add(@"D:\miniconda3");
            condaRoots.Add(@"C:\miniconda3");
            condaRoots.Add(@"D:\anaconda3");
            condaRoots.Add(@"C:\anaconda3");
            if (!string.IsNullOrEmpty(home))
            {
                condaRoots.Add(Path.Combine(home, "miniconda3"));
                condaRoots.Add(Path.Combine(home, "anaconda3"));
                condaRoots.Add(Path.Combine(home, "miniforge3"));
                condaRoots.Add(Path.Combine(home, "mambaforge"));
                condaRoots.Add(Path.Combine(home, ".conda"));
            }

            var prefixes = new List<string>();
            Action<string> pushPrefix = p =>
            {
                if (!string.IsNullOrEmpty(p) && !prefixes.Contains(p)) prefixes.Add(p);
            };
            foreach (var root in condaRoots)
            {
                string envsDir = Path.Combine(root, "envs");
                pushPrefix(Path.Combine(envsDir, "yunxiao"));
                if (Directory.Exists(envsDir))
                {
                    try
                    {
                        foreach (var sub in Directory.GetDirectories(envsDir)) pushPrefix(sub);
                    }
                    catch { }
                }
                pushPrefix(root);
            }

            foreach (var prefix in prefixes)
            {
                string hit = FindFfmpegInPrefix(prefix);
                if (!string.IsNullOrEmpty(hit)) return hit;
            }

            // Common standalone tool folders (e.g. DownKyi, Program Files)
            var extraDirs = new List<string>
            {
                @"D:\桌面\SOFTWARE",
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), "SOFTWARE"),
                @"C:\Program Files\ffmpeg\bin",
                @"D:\ffmpeg\bin",
            };
            foreach (var ed in extraDirs)
            {
                if (!Directory.Exists(ed)) continue;
                try
                {
                    string direct = Path.Combine(ed, "ffmpeg.exe");
                    if (File.Exists(direct)) return direct;
                    foreach (var sub in Directory.GetDirectories(ed))
                    {
                        string c1 = Path.Combine(sub, "ffmpeg", "ffmpeg.exe");
                        if (File.Exists(c1)) return c1;
                        string c2 = Path.Combine(sub, "ffmpeg.exe");
                        if (File.Exists(c2)) return c2;
                    }
                }
                catch { }
            }

            return "";
        }

        private static string FindFfmpegInPrefix(string prefix)
        {
            if (string.IsNullOrEmpty(prefix) || !Directory.Exists(prefix)) return "";
            string[] direct =
            {
                Path.Combine(prefix, "Library", "bin", "ffmpeg.exe"),
                Path.Combine(prefix, "bin", "ffmpeg.exe"),
                Path.Combine(prefix, "ffmpeg.exe"),
            };
            foreach (var c in direct) if (File.Exists(c)) return c;

            string imageioDir = Path.Combine(prefix, "Lib", "site-packages", "imageio_ffmpeg", "binaries");
            if (Directory.Exists(imageioDir))
            {
                try
                {
                    var files = Directory.GetFiles(imageioDir, "ffmpeg*.exe");
                    Array.Sort(files, StringComparer.OrdinalIgnoreCase);
                    if (files.Length > 0) return files[0];
                }
                catch { }
            }
            return "";
        }

        private static List<EncodeTier> GetEncodeTiers(string format)
        {
            if (format == "webm")
            {
                return new List<EncodeTier>
                {
                    new EncodeTier { Codec = "vp9", Width = 1920, Fps = 0,  Crf = 18, Bitrate = "10M",  MinRate = "3M", MaxRate = "15M", QMax = 25, MaxSec = 22, CpuUsed = 5, Deadline = "realtime" },
                    new EncodeTier { Codec = "vp9", Width = 1920, Fps = 24, Crf = 22, Bitrate = "6.5M", MinRate = "2M", MaxRate = "10M", QMax = 28, MaxSec = 18, CpuUsed = 5, Deadline = "realtime" },
                    new EncodeTier { Codec = "vp8", Width = 1600, Fps = 24, Crf = 10, Bitrate = "4.5M", QMax = 28, MaxSec = 16, CpuUsed = 4, Deadline = "good" },
                    new EncodeTier { Codec = "vp8", Width = 1280, Fps = 20, Crf = 12, Bitrate = "3M",   QMax = 30, MaxSec = 14, CpuUsed = 4, Deadline = "good" },
                };
            }
            if (format == "gif")
            {
                return new List<EncodeTier>
                {
                    new EncodeTier { Width = 1080, Fps = 15, Colors = 256, MaxSec = 10, Dither = "bayer:bayer_scale=3", StatsMode = "diff" },
                    new EncodeTier { Width = 960,  Fps = 12, Colors = 256, MaxSec = 9,  Dither = "bayer:bayer_scale=3", StatsMode = "diff" },
                    new EncodeTier { Width = 720,  Fps = 10, Colors = 192, MaxSec = 8,  Dither = "bayer:bayer_scale=2", StatsMode = "full" },
                };
            }
            return new List<EncodeTier>
            {
                new EncodeTier { Width = 1920, Fps = 20, Quality = 86, CompLevel = 4, MaxSec = 18 },
                new EncodeTier { Width = 1920, Fps = 16, Quality = 80, CompLevel = 4, MaxSec = 15 },
                new EncodeTier { Width = 1600, Fps = 15, Quality = 76, CompLevel = 5, MaxSec = 14 },
                new EncodeTier { Width = 1280, Fps = 14, Quality = 72, CompLevel = 5, MaxSec = 12 },
                new EncodeTier { Width = 1080, Fps = 12, Quality = 66, CompLevel = 5, MaxSec = 10 },
            };
        }

        private static string QuoteArg(string a)
        {
            if (string.IsNullOrEmpty(a)) return "\"\"";
            if (a.IndexOfAny(new[] { ' ', '"', '\t' }) < 0) return a;
            return "\"" + a.Replace("\"", "\\\"") + "\"";
        }

        private static string BuildArgs(string srcFile, string outFile, string format, EncodeTier t)
        {
            var args = new List<string> { "-y", "-i", srcFile, "-an" };
            if (t.MaxSec > 0) { args.Add("-t"); args.Add(t.MaxSec.ToString(CultureInfo.InvariantCulture)); }

            if (format == "webm")
            {
                string scale = "scale='min(" + t.Width + ",iw)':-2:flags=lanczos";
                string vf = t.Fps > 0 ? ("fps=" + t.Fps + "," + scale) : scale;
                args.Add("-vf"); args.Add(vf);
                if (t.Codec == "vp8")
                {
                    args.AddRange(new[]
                    {
                        "-c:v", "libvpx",
                        "-crf", t.Crf.ToString(CultureInfo.InvariantCulture),
                        "-b:v", t.Bitrate,
                        "-qmin", "2",
                        "-qmax", t.QMax.ToString(CultureInfo.InvariantCulture),
                        "-g", "48",
                        "-deadline", t.Deadline,
                        "-cpu-used", t.CpuUsed.ToString(CultureInfo.InvariantCulture),
                        "-threads", "0",
                        "-pix_fmt", "yuv420p",
                        outFile,
                    });
                }
                else
                {
                    args.AddRange(new[]
                    {
                        "-c:v", "libvpx-vp9",
                        "-crf", t.Crf.ToString(CultureInfo.InvariantCulture),
                        "-b:v", t.Bitrate,
                        "-minrate", t.MinRate,
                        "-maxrate", t.MaxRate,
                        "-qmin", "4",
                        "-qmax", t.QMax.ToString(CultureInfo.InvariantCulture),
                        "-g", "48",
                        "-row-mt", "1",
                        "-tile-columns", "2",
                        "-deadline", t.Deadline,
                        "-cpu-used", t.CpuUsed.ToString(CultureInfo.InvariantCulture),
                        "-threads", "0",
                        "-pix_fmt", "yuv420p",
                        outFile,
                    });
                }
            }
            else if (format == "gif")
            {
                string vf = string.Format(
                    CultureInfo.InvariantCulture,
                    "fps={0},scale='min({1},iw)':-2:flags=lanczos,split[s0][s1];[s0]palettegen=max_colors={2}:stats_mode={3}[p];[s1][p]paletteuse=dither={4}",
                    t.Fps, t.Width, t.Colors, t.StatsMode, t.Dither);
                args.AddRange(new[] { "-vf", vf, "-loop", "0", outFile });
            }
            else
            {
                string vf = string.Format(CultureInfo.InvariantCulture, "fps={0},scale='min({1},iw)':-2:flags=lanczos", t.Fps, t.Width);
                args.AddRange(new[]
                {
                    "-vf", vf,
                    "-vcodec", "libwebp",
                    "-lossless", "0",
                    "-compression_level", t.CompLevel.ToString(CultureInfo.InvariantCulture),
                    "-q:v", t.Quality.ToString(CultureInfo.InvariantCulture),
                    "-loop", "0",
                    outFile,
                });
            }

            var quoted = new string[args.Count];
            for (int i = 0; i < args.Count; i++) quoted[i] = QuoteArg(args[i]);
            return string.Join(" ", quoted);
        }

        private static void RunFfmpeg(string bin, string arguments, int timeoutMs = 240000)
        {
            var psi = new ProcessStartInfo(bin, arguments)
            {
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardError = true,
                RedirectStandardOutput = false,
            };
            using (var p = Process.Start(psi))
            {
                if (p == null) throw new InvalidOperationException("无法启动 ffmpeg 进程");
                string stderr = p.StandardError.ReadToEnd();
                if (!p.WaitForExit(timeoutMs))
                {
                    try { p.Kill(); } catch { }
                    throw new TimeoutException("ffmpeg 转码超时");
                }
                if (p.ExitCode != 0)
                {
                    string tail = (stderr ?? "").Trim();
                    if (tail.Length > 260) tail = tail.Substring(tail.Length - 260);
                    throw new InvalidOperationException("ffmpeg 转码失败 (" + p.ExitCode + "): " + tail);
                }
            }
        }

        public static ConvertResult Convert(string srcPath, string format, string outputDir = null, string customFfmpeg = "", Action<string> onStatus = null)
        {
            if (string.IsNullOrEmpty(srcPath) || !File.Exists(srcPath))
                throw new FileNotFoundException("找不到源视频文件", srcPath);

            string fmt = NormalizeFormat(format);
            string bin = FindFfmpegBinary(customFfmpeg);
            if (string.IsNullOrEmpty(bin))
                throw new InvalidOperationException("未找到 ffmpeg，请确认 yunxiao 环境、PATH 或 DownKyi 中存在 ffmpeg.exe");

            string targetDir = string.IsNullOrEmpty(outputDir) ? ConfigStore.ConvertedWallpapersDir : outputDir;
            try
            {
                Directory.CreateDirectory(targetDir);
                string probe = Path.Combine(targetDir, ".write_test_" + Process.GetCurrentProcess().Id);
                File.WriteAllText(probe, "");
                File.Delete(probe);
            }
            catch (UnauthorizedAccessException)
            {
                targetDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "yxLiveWallpaper", "wallpapers");
                Directory.CreateDirectory(targetDir);
            }

            string rawStem = Path.GetFileNameWithoutExtension(srcPath) ?? "live_wallpaper";
            string safeStem = Regex.Replace(rawStem, @"[^a-zA-Z0-9\u4e00-\u9fa5_-]+", "_").Trim('_');
            if (safeStem.Length > 52) safeStem = safeStem.Substring(0, 52);
            if (string.IsNullOrEmpty(safeStem)) safeStem = "live_wallpaper";
            string outFileName = safeStem + "." + fmt;
            string finalPath = Path.Combine(targetDir, outFileName);
            long limitBytes = (fmt == "gif") ? MaxGifBytes : MaxWallpaperBytes;

            // Already in target wallpapers folder with desired format and size
            if (string.Equals(Path.GetFullPath(srcPath), Path.GetFullPath(finalPath), StringComparison.OrdinalIgnoreCase)
                && new FileInfo(srcPath).Length <= limitBytes)
            {
                return new ConvertResult
                {
                    OutputPath = finalPath,
                    FileName = outFileName,
                    Format = fmt,
                    SizeBytes = new FileInfo(srcPath).Length,
                    FfmpegPath = bin,
                };
            }

            string tempWork = Path.Combine(Path.GetTempPath(), "yx_conv_" + Guid.NewGuid().ToString("N").Substring(0, 8));
            Directory.CreateDirectory(tempWork);
            string tempOut = Path.Combine(tempWork, outFileName);

            try
            {
                string srcExt = Path.GetExtension(srcPath).ToLowerInvariant();
                long srcSize = new FileInfo(srcPath).Length;
                long outSize = 0;

                if (fmt == "webm" && srcExt == ".webm" && srcSize > 0 && srcSize <= limitBytes)
                {
                    if (onStatus != null) onStatus("原视频已是适配大小 WebM，正在复制至 wallpapers…");
                    File.Copy(srcPath, tempOut, true);
                    outSize = srcSize;
                }
                else
                {
                    var tiers = GetEncodeTiers(fmt);
                    for (int i = 0; i < tiers.Count; i++)
                    {
                        if (onStatus != null)
                        {
                            string label = fmt == "webm" ? "原画 WebM" : (fmt == "gif" ? "高清 GIF" : "超清 WebP");
                            onStatus(string.Format("正在转码 {0}（档位 {1}/{2}）…", label, i + 1, tiers.Count));
                        }
                        RunFfmpeg(bin, BuildArgs(srcPath, tempOut, fmt, tiers[i]));
                        outSize = File.Exists(tempOut) ? new FileInfo(tempOut).Length : 0;
                        if (outSize > 0 && outSize <= limitBytes) break;
                    }
                }

                if (outSize <= 0)
                    throw new InvalidOperationException("视频转码未生成有效文件");
                if (outSize > limitBytes)
                    throw new InvalidOperationException(string.Format("转换后 {0} 大小为 {1:F1} MB，超过 {2} MB 上限", fmt.ToUpperInvariant(), outSize / 1048576.0, limitBytes / 1048576L));

                if (File.Exists(finalPath)) File.Delete(finalPath);
                try { File.Move(tempOut, finalPath); }
                catch { File.Copy(tempOut, finalPath, true); }

                return new ConvertResult
                {
                    OutputPath = finalPath,
                    FileName = outFileName,
                    Format = fmt,
                    SizeBytes = outSize,
                    FfmpegPath = bin,
                };
            }
            finally
            {
                try { if (Directory.Exists(tempWork)) Directory.Delete(tempWork, true); } catch { }
            }
        }

        public static Task<ConvertResult> ConvertAsync(string srcPath, string format, string outputDir = null, Action<string> onStatus = null)
        {
            return Task.Run(() => Convert(srcPath, format, outputDir, "", onStatus));
        }
    }
}
