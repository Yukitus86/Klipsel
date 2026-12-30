using System;
using System.Runtime.InteropServices;

namespace Klipsel.Native
{
    /// <summary>Minimal helpers for calling COM methods by vtable slot (avoids shipping an interop library).</summary>
    internal static unsafe class Com
    {
        public static void* Fn(IntPtr obj, int slot) => (*(void***)obj)[slot];

        public static void Check(int hr, string what)
        {
            if (hr < 0) throw new COMException($"{what} (0x{hr:X8})", hr);
        }

        public static void Release(ref IntPtr p)
        {
            if (p == IntPtr.Zero) return;
            Marshal.Release(p);
            p = IntPtr.Zero;
        }

        public static IntPtr Query(IntPtr obj, Guid iid, string what)
        {
            Check(Marshal.QueryInterface(obj, ref iid, out var result), what);
            return result;
        }
    }
}
