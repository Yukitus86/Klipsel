using System;
using System.Runtime.InteropServices;

namespace Klipsel.Core
{
    /// <summary>Reads how much brighter than reference white (80 nits) Windows shows normal content on HDR displays.</summary>
    internal static class HdrInfo
    {
        [StructLayout(LayoutKind.Sequential)] struct Luid { public uint Low; public int High; }
        [StructLayout(LayoutKind.Sequential)] struct Header { public int Type, Size; public Luid Adapter; public uint Id; }
        [StructLayout(LayoutKind.Sequential)] struct PathInfo
        {
            public Luid SourceAdapter; public uint SourceId, SourceMode, SourceStatus;
            public Luid TargetAdapter; public uint TargetId, TargetMode, Technology, Rotation, Scaling, RateNum, RateDen, ScanLine;
            public int Available; public uint TargetStatus, Flags;
        }
        [StructLayout(LayoutKind.Sequential, Size = 64)] struct ModeInfo { public int Type; }
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)] struct SourceName
        {
            public Header Header;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string Device;
        }
        [StructLayout(LayoutKind.Sequential)] struct WhiteLevel { public Header Header; public uint Level; }

        [DllImport("user32.dll")] static extern int GetDisplayConfigBufferSizes(uint flags, out int paths, out int modes);
        [DllImport("user32.dll")] static extern int QueryDisplayConfig(uint flags, ref int paths, [Out] PathInfo[] p, ref int modes, [Out] ModeInfo[] m, IntPtr topology);
        [DllImport("user32.dll")] static extern int DisplayConfigGetDeviceInfo(ref SourceName info);
        [DllImport("user32.dll")] static extern int DisplayConfigGetDeviceInfo(ref WhiteLevel info);

        /// <returns>1 for SDR displays, e.g. 2.5 if SDR white is shown at 200 nits.</returns>
        public static double WhiteScale(string device)
        {
            try
            {
                if (GetDisplayConfigBufferSizes(2, out int np, out int nm) != 0) return 1;
                var paths = new PathInfo[np];
                var modes = new ModeInfo[nm];
                if (QueryDisplayConfig(2, ref np, paths, ref nm, modes, IntPtr.Zero) != 0) return 1;
                for (int i = 0; i < np; i++)
                {
                    var name = new SourceName { Header = new Header { Type = 1, Size = Marshal.SizeOf(typeof(SourceName)), Adapter = paths[i].SourceAdapter, Id = paths[i].SourceId } };
                    if (DisplayConfigGetDeviceInfo(ref name) != 0 || name.Device != device) continue;
                    var white = new WhiteLevel { Header = new Header { Type = 11, Size = Marshal.SizeOf(typeof(WhiteLevel)), Adapter = paths[i].TargetAdapter, Id = paths[i].TargetId } };
                    if (DisplayConfigGetDeviceInfo(ref white) == 0 && white.Level > 0) return white.Level / 1000.0;
                }
            }
            catch (Exception ex) { Log.Warn("HDR state not readable: " + ex.Message); }
            return 1;
        }
    }
}
