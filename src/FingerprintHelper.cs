using System;
using System.Runtime.InteropServices;
using System.Security.Principal;
using System.Threading;

namespace YxLiveWallpaper
{
    public sealed class FingerprintStatus
    {
        public bool HasSensor { get; set; }
        public int EnrolledCount { get; set; }
        public bool Available { get { return HasSensor && EnrolledCount > 0; } }
        public string Summary { get; set; }
    }

    public static class FingerprintHelper
    {
        private const uint WINBIO_TYPE_FINGERPRINT = 0x00000008;
        private const uint WINBIO_POOL_SYSTEM = 1;
        private const uint WINBIO_FLAG_DEFAULT = 0;
        internal const uint WINBIO_ID_TYPE_SID = 3;

        internal const int WINBIO_E_CANCELED = unchecked((int)0x80098004);
        internal const int WINBIO_E_NO_MATCH = unchecked((int)0x80098005);
        internal const int WINBIO_E_BAD_CAPTURE = unchecked((int)0x80098008);

        [StructLayout(LayoutKind.Sequential)]
        internal struct WINBIO_IDENTITY
        {
            public uint Type;
            public uint AccountSidSize;
            [MarshalAs(UnmanagedType.ByValArray, SizeConst = 68)]
            public byte[] AccountSidData;
        }

        [DllImport("winbio.dll")]
        internal static extern int WinBioEnumBiometricUnits(uint Factor, out IntPtr UnitSchemaArray, out UIntPtr UnitCount);

        [DllImport("winbio.dll")]
        internal static extern int WinBioOpenSession(uint Factor, uint PoolType, uint Flags, IntPtr UnitArray, UIntPtr UnitCount, IntPtr DatabaseId, out UIntPtr SessionHandle);

        [DllImport("winbio.dll")]
        internal static extern int WinBioCloseSession(UIntPtr SessionHandle);

        [DllImport("winbio.dll")]
        internal static extern int WinBioCancel(UIntPtr SessionHandle);

        [DllImport("winbio.dll")]
        internal static extern int WinBioEnumEnrollments(UIntPtr SessionHandle, uint UnitId, ref WINBIO_IDENTITY Identity, out IntPtr SubFactorArray, out UIntPtr SubFactorCount);

        [DllImport("winbio.dll")]
        internal static extern int WinBioIdentify(UIntPtr SessionHandle, out uint UnitId, IntPtr IdentityBuffer, out byte SubFactor, out uint RejectDetail);

        [DllImport("winbio.dll")]
        internal static extern int WinBioFree(IntPtr Address);

        internal static byte[] GetCurrentUserSidBytes()
        {
            var sid = WindowsIdentity.GetCurrent().User;
            byte[] raw = new byte[sid.BinaryLength];
            sid.GetBinaryForm(raw, 0);
            return raw;
        }

        internal static WINBIO_IDENTITY BuildCurrentUserIdentity()
        {
            byte[] raw = GetCurrentUserSidBytes();
            var id = new WINBIO_IDENTITY
            {
                Type = WINBIO_ID_TYPE_SID,
                AccountSidSize = (uint)raw.Length,
                AccountSidData = new byte[68],
            };
            Buffer.BlockCopy(raw, 0, id.AccountSidData, 0, Math.Min(raw.Length, 68));
            return id;
        }

        internal static bool MatchesUserSid(IntPtr idBuf, byte[] expectedSid)
        {
            if (idBuf == IntPtr.Zero || expectedSid == null || expectedSid.Length == 0) return false;
            uint idType = (uint)Marshal.ReadInt32(idBuf, 0);
            if (idType != WINBIO_ID_TYPE_SID) return false;
            uint sidLen = (uint)Marshal.ReadInt32(idBuf, 4);
            if (sidLen != (uint)expectedSid.Length || sidLen > 68) return false;
            for (int i = 0; i < expectedSid.Length; i++)
            {
                if (Marshal.ReadByte(idBuf, 8 + i) != expectedSid[i]) return false;
            }
            return true;
        }

        public static FingerprintStatus ProbeStatus()
        {
            var res = new FingerprintStatus { Summary = "未检测到指纹传感器" };
            try
            {
                IntPtr unitPtr;
                UIntPtr unitCnt;
                int hr = WinBioEnumBiometricUnits(WINBIO_TYPE_FINGERPRINT, out unitPtr, out unitCnt);
                if (hr != 0 || unitCnt.ToUInt64() == 0 || unitPtr == IntPtr.Zero)
                {
                    if (unitPtr != IntPtr.Zero) WinBioFree(unitPtr);
                    return res;
                }

                uint unitId = (uint)Marshal.ReadInt32(unitPtr);
                WinBioFree(unitPtr);
                res.HasSensor = true;

                UIntPtr sess;
                hr = WinBioOpenSession(WINBIO_TYPE_FINGERPRINT, WINBIO_POOL_SYSTEM, WINBIO_FLAG_DEFAULT, IntPtr.Zero, UIntPtr.Zero, IntPtr.Zero, out sess);
                if (hr != 0 || sess == UIntPtr.Zero)
                {
                    res.Summary = "检测到指纹传感器，但指纹服务暂不可用";
                    return res;
                }
                try
                {
                    var id = BuildCurrentUserIdentity();
                    IntPtr sfPtr;
                    UIntPtr sfCnt;
                    int ehr = WinBioEnumEnrollments(sess, unitId, ref id, out sfPtr, out sfCnt);
                    if (sfPtr != IntPtr.Zero) WinBioFree(sfPtr);
                    if (ehr == 0)
                    {
                        res.EnrolledCount = (int)sfCnt.ToUInt64();
                    }
                    res.Summary = res.EnrolledCount > 0
                        ? string.Format("已就绪（已录入 {0} 枚指纹）", res.EnrolledCount)
                        : "检测到指纹传感器，请先在 Windows 设置中录入指纹";
                }
                finally
                {
                    WinBioCloseSession(sess);
                }
            }
            catch
            {
                res.Summary = "当前系统不支持 Windows 指纹框架";
            }
            return res;
        }
    }

    public sealed class FingerprintWatcher
    {
        private readonly object _sync = new object();
        private UIntPtr _session = UIntPtr.Zero;
        private Thread _thread;
        private volatile bool _stopped;

        public void Start(Action onAvailable, Action onMatch, Action<string> onErrorHint)
        {
            Stop();
            _stopped = false;
            var t = new Thread(() => RunLoop(onAvailable, onMatch, onErrorHint))
            {
                IsBackground = true,
                Name = "yxFingerprintWatcher",
            };
            _thread = t;
            t.Start();
        }

        private void RunLoop(Action onAvailable, Action onMatch, Action<string> onErrorHint)
        {
            var status = FingerprintHelper.ProbeStatus();
            if (_stopped || !status.Available) return;

            UIntPtr sess;
            int hr = FingerprintHelper.WinBioOpenSession(0x00000008, 1, 0, IntPtr.Zero, UIntPtr.Zero, IntPtr.Zero, out sess);
            if (hr != 0 || sess == UIntPtr.Zero) return;

            lock (_sync)
            {
                if (_stopped)
                {
                    FingerprintHelper.WinBioCloseSession(sess);
                    return;
                }
                _session = sess;
            }

            if (onAvailable != null)
            {
                try { onAvailable(); } catch { }
            }

            IntPtr idBuf = Marshal.AllocHGlobal(80);
            try
            {
                byte[] userSid = FingerprintHelper.GetCurrentUserSidBytes();
                int consecutiveFails = 0;
                while (!_stopped)
                {
                    for (int b = 0; b < 80; b++) Marshal.WriteByte(idBuf, b, 0);
                    uint unitId;
                    byte subFactor;
                    uint reject;
                    int vhr = FingerprintHelper.WinBioIdentify(sess, out unitId, idBuf, out subFactor, out reject);
                    if (_stopped || vhr == FingerprintHelper.WINBIO_E_CANCELED) break;

                    if (vhr == 0)
                    {
                        if (FingerprintHelper.MatchesUserSid(idBuf, userSid))
                        {
                            if (onMatch != null) onMatch();
                            break;
                        }
                        consecutiveFails = 0;
                        if (onErrorHint != null) onErrorHint("该指纹不属于当前账户，请重试");
                        Thread.Sleep(220);
                    }
                    else if (vhr == FingerprintHelper.WINBIO_E_NO_MATCH)
                    {
                        consecutiveFails = 0;
                        if (onErrorHint != null) onErrorHint("指纹未匹配，请调整角度重按");
                        Thread.Sleep(180);
                    }
                    else if (vhr == FingerprintHelper.WINBIO_E_BAD_CAPTURE)
                    {
                        consecutiveFails = 0;
                        if (onErrorHint != null) onErrorHint("识别不清，请擦净手指重按传感器");
                        Thread.Sleep(180);
                    }
                    else
                    {
                        consecutiveFails++;
                        if (onErrorHint != null) onErrorHint("指纹检测异常 (0x" + vhr.ToString("X8") + ")，请用 PIN 解锁");
                        if (consecutiveFails >= 5) break;
                        Thread.Sleep(450);
                    }
                }
            }
            catch
            {
            }
            finally
            {
                Marshal.FreeHGlobal(idBuf);
                lock (_sync)
                {
                    if (_session == sess) _session = UIntPtr.Zero;
                }
                try { FingerprintHelper.WinBioCloseSession(sess); } catch { }
            }
        }

        public void Stop()
        {
            _stopped = true;
            UIntPtr sess;
            lock (_sync)
            {
                sess = _session;
            }
            if (sess != UIntPtr.Zero)
            {
                try { FingerprintHelper.WinBioCancel(sess); } catch { }
            }
            _thread = null;
        }
    }
}
