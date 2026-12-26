using System;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;

namespace YxLiveWallpaper
{
    public sealed class MpvPlayer : IDisposable
    {
        private const int MPV_FORMAT_FLAG = 3;
        private const int MPV_FORMAT_INT64 = 4;
        private const int MPV_FORMAT_DOUBLE = 5;

        [DllImport("libmpv-2.dll", CallingConvention = CallingConvention.Cdecl)]
        private static extern IntPtr mpv_create();

        [DllImport("libmpv-2.dll", CallingConvention = CallingConvention.Cdecl)]
        private static extern int mpv_initialize(IntPtr ctx);

        [DllImport("libmpv-2.dll", CallingConvention = CallingConvention.Cdecl)]
        private static extern void mpv_terminate_destroy(IntPtr ctx);

        [DllImport("libmpv-2.dll", CallingConvention = CallingConvention.Cdecl)]
        private static extern int mpv_set_option_string(IntPtr ctx, byte[] name, byte[] data);

        [DllImport("libmpv-2.dll", CallingConvention = CallingConvention.Cdecl)]
        private static extern int mpv_set_option(IntPtr ctx, byte[] name, int format, ref long data);

        [DllImport("libmpv-2.dll", CallingConvention = CallingConvention.Cdecl)]
        private static extern int mpv_set_property_string(IntPtr ctx, byte[] name, byte[] data);

        [DllImport("libmpv-2.dll", CallingConvention = CallingConvention.Cdecl)]
        private static extern int mpv_set_property(IntPtr ctx, byte[] name, int format, ref int data);

        [DllImport("libmpv-2.dll", CallingConvention = CallingConvention.Cdecl)]
        private static extern int mpv_set_property(IntPtr ctx, byte[] name, int format, ref double data);

        [DllImport("libmpv-2.dll", CallingConvention = CallingConvention.Cdecl)]
        private static extern int mpv_get_property(IntPtr ctx, byte[] name, int format, out double data);

        [DllImport("libmpv-2.dll", CallingConvention = CallingConvention.Cdecl)]
        private static extern int mpv_command(IntPtr ctx, IntPtr[] args);

        private static readonly object LoadLock = new object();
        private static bool _dllLoaded;
        private static string _cachedDllPath;

        private readonly object _sync = new object();
        private IntPtr _ctx = IntPtr.Zero;
        private string _curFile = "";
        private bool _disposed;

        public bool IsAlive
        {
            get
            {
                lock (_sync) { return !_disposed && _ctx != IntPtr.Zero; }
            }
        }

        private static byte[] U8(string s)
        {
            byte[] raw = Encoding.UTF8.GetBytes(s ?? "");
            byte[] z = new byte[raw.Length + 1];
            Buffer.BlockCopy(raw, 0, z, 0, raw.Length);
            return z;
        }

        public static bool EnsureLibMpv()
        {
            if (_dllLoaded) return true;
            lock (LoadLock)
            {
                if (_dllLoaded) return true;
                string dllPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "libmpv-2.dll");
                if (!File.Exists(dllPath) || new FileInfo(dllPath).Length < 1000000)
                {
                    string binDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "yxLiveWallpaper", "bin");
                    dllPath = Path.Combine(binDir, "libmpv-2.dll");
                    // Remove legacy standalone mpv.exe left by pre-3.2.0 versions
                    string oldExe = Path.Combine(binDir, "mpv.exe");
                    if (File.Exists(oldExe)) { try { File.Delete(oldExe); } catch { } }

                    if (!File.Exists(dllPath) || new FileInfo(dllPath).Length < 1000000)
                    {
                        Directory.CreateDirectory(binDir);
                        string tmp = dllPath + ".tmp";
                        using (var raw = Assembly.GetExecutingAssembly().GetManifestResourceStream("libmpv-2.dll.gz"))
                        {
                            if (raw != null)
                            {
                                using (var gz = new GZipStream(raw, CompressionMode.Decompress))
                                using (var fs = File.Create(tmp))
                                {
                                    gz.CopyTo(fs);
                                }
                                if (File.Exists(dllPath)) File.Delete(dllPath);
                                File.Move(tmp, dllPath);
                            }
                        }
                    }
                }
                if (!File.Exists(dllPath)) return false;
                IntPtr mod = Win32.LoadLibrary(dllPath);
                if (mod == IntPtr.Zero) return false;
                _cachedDllPath = dllPath;
                _dllLoaded = true;
                return true;
            }
        }

        public bool Start(IntPtr hwnd, string file, string fit, bool muted, double volume)
        {
            if (_disposed || hwnd == IntPtr.Zero || string.IsNullOrEmpty(file) || !File.Exists(file)) return false;

            lock (_sync)
            {
                if (_disposed) return false;
                if (_ctx != IntPtr.Zero)
                {
                    if (!string.Equals(_curFile, file, StringComparison.OrdinalIgnoreCase))
                    {
                        RunCommand(_ctx, "loadfile", file, "replace");
                        _curFile = file;
                    }
                    ApplyFit(_ctx, fit);
                    ApplyAudio(_ctx, muted, volume);
                    ApplyPause(_ctx, false);
                    return true;
                }

                if (!EnsureLibMpv()) return false;

                IntPtr ctx = CreateAndInit(hwnd, fit, muted, volume, useD3D11: true);
                if (ctx == IntPtr.Zero)
                {
                    ctx = CreateAndInit(hwnd, fit, muted, volume, useD3D11: false);
                }
                if (ctx == IntPtr.Zero) return false;

                _ctx = ctx;
                _curFile = file;
                RunCommand(_ctx, "loadfile", file, "replace");
                return true;
            }
        }

        private static IntPtr CreateAndInit(IntPtr hwnd, string fit, bool muted, double volume, bool useD3D11)
        {
            IntPtr ctx = IntPtr.Zero;
            try
            {
                ctx = mpv_create();
                if (ctx == IntPtr.Zero) return IntPtr.Zero;

                long wid = hwnd.ToInt64();
                int threads = Math.Max(2, Math.Min(3, Environment.ProcessorCount / 2));
                string panscan = (fit == "cover" || string.IsNullOrEmpty(fit)) ? "1.0" : "0.0";
                string keepAspect = (fit == "fill") ? "no" : "yes";
                string muteStr = muted ? "yes" : "no";
                int volInt = Math.Max(0, Math.Min(100, (int)Math.Round(volume * 100)));

                mpv_set_option(ctx, U8("wid"), MPV_FORMAT_INT64, ref wid);
                mpv_set_option_string(ctx, U8("config"), U8("no"));
                mpv_set_option_string(ctx, U8("hwdec"), U8("no"));
                mpv_set_option_string(ctx, U8("vd-lavc-threads"), U8(threads.ToString(CultureInfo.InvariantCulture)));
                if (useD3D11)
                {
                    mpv_set_option_string(ctx, U8("vo"), U8("gpu"));
                    mpv_set_option_string(ctx, U8("gpu-api"), U8("d3d11"));
                    mpv_set_option_string(ctx, U8("gpu-dumb-mode"), U8("yes"));
                    mpv_set_option_string(ctx, U8("swapchain-depth"), U8("2"));
                }
                else
                {
                    mpv_set_option_string(ctx, U8("vo"), U8("direct3d"));
                }
                mpv_set_option_string(ctx, U8("video-sync"), U8("display-resample"));
                mpv_set_option_string(ctx, U8("interpolation"), U8("no"));
                mpv_set_option_string(ctx, U8("cache"), U8("no"));
                mpv_set_option_string(ctx, U8("demuxer-max-bytes"), U8("4M"));
                mpv_set_option_string(ctx, U8("demuxer-max-back-bytes"), U8("1M"));
                mpv_set_option_string(ctx, U8("loop-file"), U8("inf"));
                mpv_set_option_string(ctx, U8("osc"), U8("no"));
                mpv_set_option_string(ctx, U8("osd-bar"), U8("no"));
                mpv_set_option_string(ctx, U8("input-default-bindings"), U8("no"));
                mpv_set_option_string(ctx, U8("input-vo-keyboard"), U8("no"));
                mpv_set_option_string(ctx, U8("cursor-autohide"), U8("no"));
                mpv_set_option_string(ctx, U8("panscan"), U8(panscan));
                mpv_set_option_string(ctx, U8("keepaspect"), U8(keepAspect));
                mpv_set_option_string(ctx, U8("mute"), U8(muteStr));
                mpv_set_option_string(ctx, U8("volume"), U8(volInt.ToString(CultureInfo.InvariantCulture)));

                if (mpv_initialize(ctx) < 0)
                {
                    mpv_terminate_destroy(ctx);
                    return IntPtr.Zero;
                }
                return ctx;
            }
            catch
            {
                if (ctx != IntPtr.Zero) { try { mpv_terminate_destroy(ctx); } catch { } }
                return IntPtr.Zero;
            }
        }

        public void SetFit(string fit)
        {
            lock (_sync)
            {
                if (_ctx != IntPtr.Zero) ApplyFit(_ctx, fit);
            }
        }

        public void SetAudio(bool muted, double volume)
        {
            lock (_sync)
            {
                if (_ctx != IntPtr.Zero) ApplyAudio(_ctx, muted, volume);
            }
        }

        public void SetPause(bool paused)
        {
            lock (_sync)
            {
                if (_ctx != IntPtr.Zero) ApplyPause(_ctx, paused);
            }
        }

        public bool IsFrameReady()
        {
            lock (_sync)
            {
                if (_ctx == IntPtr.Zero || _disposed) return false;
                try
                {
                    double pos;
                    if (mpv_get_property(_ctx, U8("time-pos"), MPV_FORMAT_DOUBLE, out pos) >= 0)
                        return pos >= 0.06;
                }
                catch { }
                return false;
            }
        }

        public bool Screenshot(string pngPath)
        {
            if (string.IsNullOrEmpty(pngPath)) return false;
            lock (_sync)
            {
                if (_ctx == IntPtr.Zero || _disposed) return false;
                return RunCommand(_ctx, "screenshot-to-file", pngPath, "video") >= 0;
            }
        }

        private static void ApplyFit(IntPtr ctx, string fit)
        {
            double panscan = (fit == "cover" || string.IsNullOrEmpty(fit)) ? 1.0 : 0.0;
            string keepAspect = (fit == "fill") ? "no" : "yes";
            mpv_set_property(ctx, U8("panscan"), MPV_FORMAT_DOUBLE, ref panscan);
            mpv_set_property_string(ctx, U8("keepaspect"), U8(keepAspect));
        }

        private static void ApplyAudio(IntPtr ctx, bool muted, double volume)
        {
            int muteFlag = muted ? 1 : 0;
            double vol = Math.Max(0.0, Math.Min(100.0, Math.Round(volume * 100.0)));
            mpv_set_property(ctx, U8("mute"), MPV_FORMAT_FLAG, ref muteFlag);
            mpv_set_property(ctx, U8("volume"), MPV_FORMAT_DOUBLE, ref vol);
        }

        private static void ApplyPause(IntPtr ctx, bool paused)
        {
            int flag = paused ? 1 : 0;
            mpv_set_property(ctx, U8("pause"), MPV_FORMAT_FLAG, ref flag);
        }

        private static int RunCommand(IntPtr ctx, params string[] args)
        {
            var ptrs = new IntPtr[args.Length + 1];
            for (int i = 0; i < args.Length; i++)
            {
                byte[] b = U8(args[i]);
                ptrs[i] = Marshal.AllocHGlobal(b.Length);
                Marshal.Copy(b, 0, ptrs[i], b.Length);
            }
            ptrs[args.Length] = IntPtr.Zero;
            try
            {
                return mpv_command(ctx, ptrs);
            }
            catch { return -1; }
            finally
            {
                for (int i = 0; i < args.Length; i++)
                    if (ptrs[i] != IntPtr.Zero) Marshal.FreeHGlobal(ptrs[i]);
            }
        }

        public void Stop()
        {
            IntPtr ctx;
            lock (_sync)
            {
                ctx = _ctx;
                _ctx = IntPtr.Zero;
                _curFile = "";
            }
            if (ctx != IntPtr.Zero)
            {
                try { mpv_terminate_destroy(ctx); } catch { }
            }
        }

        public void Dispose()
        {
            _disposed = true;
            Stop();
        }
    }
}
