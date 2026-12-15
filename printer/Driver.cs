using System;
using System.Drawing.Printing;
using System.Runtime.InteropServices;
using System.Text;

namespace Juba.Print
{
    /// <summary>
    /// Direct calls to the Windows printer driver (winspool): the paper types the driver offers and the
    /// DEVMODE that holds the driver settings (paper type, quality, one-sided).
    /// </summary>
    internal static class Driver
    {
        [DllImport("winspool.drv", CharSet = CharSet.Unicode, SetLastError = true)]
        static extern bool OpenPrinter(string name, out IntPtr h, IntPtr def);

        [DllImport("winspool.drv", SetLastError = true)]
        static extern bool ClosePrinter(IntPtr h);

        [DllImport("winspool.drv", CharSet = CharSet.Unicode, SetLastError = true)]
        static extern int DocumentProperties(IntPtr hwnd, IntPtr hPrinter, string name, IntPtr outDm, IntPtr inDm, int mode);

        [DllImport("winspool.drv", CharSet = CharSet.Unicode, SetLastError = true)]
        static extern int DeviceCapabilities(string device, string port, short cap, IntPtr output, IntPtr devmode);

        [DllImport("kernel32.dll")] static extern IntPtr GlobalLock(IntPtr h);
        [DllImport("kernel32.dll")] static extern bool GlobalUnlock(IntPtr h);
        [DllImport("kernel32.dll")] static extern IntPtr GlobalFree(IntPtr h);

        const short DC_MEDIATYPENAMES = 34;
        const short DC_MEDIATYPES = 35;
        const int DM_OUT_BUFFER = 2, DM_IN_PROMPT = 4, DM_IN_BUFFER = 8;

        // DEVMODEW offsets
        const int OFS_COPIES = 86, OFS_PRINTQUALITY = 90, OFS_DUPLEX = 94, OFS_SIZE = 68, OFS_DRIVEREXTRA = 70,
                  OFS_FIELDS = 72, OFS_MEDIATYPE = 196;
        const int DM_PRINTQUALITY = 0x400, DM_DUPLEX = 0x1000, DM_MEDIATYPE = 0x02000000;
        const short DMRES_HIGH = -4, DMDUP_SIMPLEX = 1;

        /// <summary>Settings chosen in the last successful <see cref="Run"/>, as base64.</summary>
        public static string Last = "";

        /// <summary>Paper types the driver offers, as (id, name) pairs.</summary>
        public static (int id, string name)[] MediaTypes(string printer)
        {
            int n = DeviceCapabilities(printer, null, DC_MEDIATYPES, IntPtr.Zero, IntPtr.Zero);
            if (n <= 0) return new (int, string)[0];
            IntPtr ids = Marshal.AllocHGlobal(n * 4), names = Marshal.AllocHGlobal(n * 64 * 2);
            try
            {
                DeviceCapabilities(printer, null, DC_MEDIATYPES, ids, IntPtr.Zero);
                DeviceCapabilities(printer, null, DC_MEDIATYPENAMES, names, IntPtr.Zero);
                var list = new (int, string)[n];
                for (int i = 0; i < n; i++)
                {
                    string nm = Marshal.PtrToStringUni(new IntPtr(names.ToInt64() + i * 128), 64).Split('\0')[0];
                    list[i] = (Marshal.ReadInt32(ids, i * 4), nm);
                }
                return list;
            }
            finally { Marshal.FreeHGlobal(ids); Marshal.FreeHGlobal(names); }
        }

        /// <summary>
        /// Builds the input DEVMODE (the saved one, if any, or the current one with paper type, high quality and
        /// one-sided suggested) and lets the driver complete it. With prompt, the driver's Properties box opens.
        /// Returns 1 = OK, 2 = cancelled, negative = error.
        /// </summary>
        public static int Run(IntPtr owner, PrinterSettings ps, PageSettings pg, byte[] saved, int media, bool prompt)
        {
            IntPtr h;
            if (!OpenPrinter(ps.PrinterName, out h, IntPtr.Zero)) return -1;
            IntPtr pIn = IntPtr.Zero, hIn = IntPtr.Zero, pOut = IntPtr.Zero;
            try
            {
                int size = DocumentProperties(owner, h, ps.PrinterName, IntPtr.Zero, IntPtr.Zero, 0);
                if (size <= 0) return -2;
                if (saved != null && saved.Length >= 72)
                {
                    pIn = Marshal.AllocHGlobal(Math.Max(size, saved.Length));
                    Marshal.Copy(saved, 0, pIn, saved.Length);
                }
                else
                {
                    hIn = ps.GetHdevmode(pg);
                    pIn = GlobalLock(hIn);
                    int dmSize = Marshal.ReadInt16(pIn, OFS_SIZE);
                    int fields = Marshal.ReadInt32(pIn, OFS_FIELDS);
                    if (media > 0 && dmSize >= 200) { Marshal.WriteInt32(pIn, OFS_MEDIATYPE, media); fields |= DM_MEDIATYPE; }
                    if (dmSize >= 92) { Marshal.WriteInt16(pIn, OFS_PRINTQUALITY, DMRES_HIGH); fields |= DM_PRINTQUALITY; }
                    if (dmSize >= 96) { Marshal.WriteInt16(pIn, OFS_DUPLEX, DMDUP_SIMPLEX); fields |= DM_DUPLEX; }
                    Marshal.WriteInt32(pIn, OFS_FIELDS, fields);
                }
                Marshal.WriteInt16(pIn, OFS_COPIES, 1);
                pOut = Marshal.AllocHGlobal(size);
                int r = DocumentProperties(owner, h, ps.PrinterName, pOut, pIn,
                    prompt ? DM_IN_BUFFER | DM_IN_PROMPT | DM_OUT_BUFFER : DM_IN_BUFFER | DM_OUT_BUFFER);
                if (r == 1)
                {
                    ps.SetHdevmode(pOut);
                    pg.SetHdevmode(pOut);
                    int len = Marshal.ReadInt16(pOut, OFS_SIZE) + Marshal.ReadInt16(pOut, OFS_DRIVEREXTRA);
                    var b = new byte[len];
                    Marshal.Copy(pOut, b, 0, len);
                    Last = Convert.ToBase64String(b);
                    return 1;
                }
                return r == 2 ? 2 : -3;
            }
            finally
            {
                if (hIn != IntPtr.Zero) { GlobalUnlock(hIn); GlobalFree(hIn); }
                else if (pIn != IntPtr.Zero) Marshal.FreeHGlobal(pIn);
                if (pOut != IntPtr.Zero) Marshal.FreeHGlobal(pOut);
                ClosePrinter(h);
            }
        }
    }
}
