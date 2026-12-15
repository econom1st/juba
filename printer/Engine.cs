using System;
using System.Collections;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Printing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Management;
using System.Text;
using System.Web.Script.Serialization;
using System.Windows.Forms;

namespace Juba.Print
{
    /// <summary>One request from Juba: which printer, which sheets, which size and what to do.</summary>
    internal sealed class Job
    {
        public string Title = "Juba";
        public string Printer = "";       // family: EPSON / KONICA (used when the exact name is not installed)
        public string PrinterName = "";   // exact Windows printer name chosen in Juba
        public string Devmode;            // driver settings saved from Properties (base64) or null
        public List<string> MediaWords = new List<string>();
        public string Mode = "print";     // print | props | margins
        public List<string> Files = new List<string>();
        public double Pw = 210, Ph = 297; // sheet size in mm, as laid out
        public string Scale = "real";     // real | fit | percentage

        public static Job FromFile(string path)
        {
            var js = new JavaScriptSerializer { MaxJsonLength = int.MaxValue };
            var d = js.Deserialize<Dictionary<string, object>>(File.ReadAllText(path, Encoding.UTF8));
            var j = new Job();
            object v;
            if (d.TryGetValue("title", out v) && v != null) j.Title = v.ToString();
            if (d.TryGetValue("printer", out v) && v != null) j.Printer = v.ToString();
            if (d.TryGetValue("printerName", out v) && v != null) j.PrinterName = v.ToString();
            if (d.TryGetValue("devmode", out v) && v != null) j.Devmode = v.ToString();
            if (d.TryGetValue("mode", out v) && v != null) j.Mode = v.ToString();
            if (d.TryGetValue("scale", out v) && v != null) j.Scale = Convert.ToString(v, CultureInfo.InvariantCulture);
            if (d.TryGetValue("pw", out v) && v != null) j.Pw = Convert.ToDouble(v, CultureInfo.InvariantCulture);
            if (d.TryGetValue("ph", out v) && v != null) j.Ph = Convert.ToDouble(v, CultureInfo.InvariantCulture);
            if (d.TryGetValue("mediaWords", out v)) j.MediaWords = Strings(v);
            if (d.TryGetValue("files", out v)) j.Files = Strings(v);
            return j;
        }

        static List<string> Strings(object v)
        {
            var list = new List<string>();
            if (v is string s) { list.Add(s); return list; }
            if (v is IEnumerable e) foreach (var x in e) if (x != null) list.Add(x.ToString());
            return list;
        }
    }

    /// <summary>
    /// The printing itself. Talks to Juba through text lines on standard output:
    /// PRINTER name · MEDIA paper-type · DEVMODE base64 · PROPS · CANCEL · MARGINS l t r b · OK name
    /// </summary>
    internal static class Engine
    {
        public static Action<string> Out = Console.WriteLine;
        static readonly CultureInfo CI = CultureInfo.InvariantCulture;

        public static string Family(string printerName)
        {
            var n = (printerName ?? "").ToUpperInvariant();
            if (n.Contains("EPSON")) return "epson";
            if (n.Contains("KONICA") || n.Contains("MINOLTA")) return "konica";
            return "";
        }

        /// <summary>Paper type names to look for in the driver, first match wins (exact name before "contains").</summary>
        public static List<string> MediaWordsFor(string family, string media)
        {
            var epson = new Dictionary<string, string[]> {
                { "especial", new[] { "Presentation Paper Matte", "Matte", "Fosco" } },
                { "sulfite", new[] { "Papel Normal", "Plain Paper", "Plain", "Normal", "Papel comum", "Comum" } } };
            var konica = new Dictionary<string, string[]> {
                { "especial", new[] { "Espesso 1", "Espesso", "Thick 1", "Thick", "Grosso", "Cartão" } },
                { "sulfite", new[] { "Papel Simples", "Simples", "Plain Paper", "Plain", "Papel Normal", "Normal", "Papel comum", "Comum" } } };
            var table = family == "konica" ? konica : epson;
            string[] w;
            return table.TryGetValue(media, out w) ? w.ToList() : new List<string>();
        }

        /// <summary>Exact name chosen in Juba; else the first printer of the family; else the Windows default.</summary>
        public static string ResolvePrinter(Job j)
        {
            string name = new PrinterSettings().PrinterName;
            var installed = PrinterSettings.InstalledPrinters.Cast<string>().ToList();
            if (!string.IsNullOrEmpty(j.PrinterName))
            {
                var exact = installed.FirstOrDefault(p => string.Equals(p, j.PrinterName, StringComparison.OrdinalIgnoreCase));
                if (exact != null) return exact;
            }
            if (!string.IsNullOrEmpty(j.Printer))
            {
                var fam = installed.FirstOrDefault(p => p.IndexOf(j.Printer, StringComparison.OrdinalIgnoreCase) >= 0);
                if (fam != null) return fam;
            }
            return name;
        }

        /// <summary>The driver's paper that matches the sheet (2.5 mm tolerance), or a custom size.</summary>
        static PaperSize FindPaper(PrinterSettings ps, double pw, double ph)
        {
            double a = Math.Min(pw, ph), b = Math.Max(pw, ph);
            foreach (PaperSize s in ps.PaperSizes)
            {
                double sa = Math.Min(s.Width, s.Height) * 0.254, sb = Math.Max(s.Width, s.Height) * 0.254;
                if (Math.Abs(sa - a) < 2.5 && Math.Abs(sb - b) < 2.5) return s;
            }
            return new PaperSize("Juba", (int)Math.Round(a / 0.254), (int)Math.Round(b / 0.254));
        }

        static int FindMedia(string printer, List<string> words)
        {
            var types = Driver.MediaTypes(printer);
            foreach (var w in words)
            {
                foreach (var t in types)
                    if (string.Equals(t.name.Trim(), w, StringComparison.OrdinalIgnoreCase)) { Out("MEDIA " + t.name); return t.id; }
                foreach (var t in types)
                    if (t.name.IndexOf(w, StringComparison.OrdinalIgnoreCase) >= 0) { Out("MEDIA " + t.name); return t.id; }
            }
            return 0;
        }

        /// <summary>Lists the Windows printers as JSON: [{"Name","PortName","Default"}].</summary>
        public static string ListJson()
        {
            var list = new List<Dictionary<string, object>>();
            try
            {
                using (var s = new ManagementObjectSearcher("SELECT Name, PortName, Default FROM Win32_Printer"))
                    foreach (ManagementObject o in s.Get())
                        list.Add(new Dictionary<string, object> {
                            { "Name", (string)o["Name"] },
                            { "PortName", (string)o["PortName"] ?? "" },
                            { "Default", o["Default"] is bool b && b } });
            }
            catch
            {
                list.Clear();
                string def = new PrinterSettings().PrinterName;
                foreach (string p in PrinterSettings.InstalledPrinters)
                    list.Add(new Dictionary<string, object> { { "Name", p }, { "PortName", "" }, { "Default", p == def } });
            }
            return new JavaScriptSerializer().Serialize(list);
        }

        /// <summary>Runs one job. Returns the process exit code. Errors are thrown.</summary>
        public static int Run(Job j)
        {
            string name = ResolvePrinter(j);
            Out("PRINTER " + name);
            bool land = j.Pw > j.Ph;

            var doc = new PrintDocument();
            doc.DocumentName = j.Title;
            doc.OriginAtMargins = false;
            doc.PrintController = new StandardPrintController();
            doc.PrinterSettings.PrinterName = name;
            if (!doc.PrinterSettings.IsValid) throw new Exception("A impressora \"" + name + "\" não está instalada neste computador.");
            doc.DefaultPageSettings = new PageSettings(doc.PrinterSettings);
            doc.DefaultPageSettings.PaperSize = FindPaper(doc.PrinterSettings, j.Pw, j.Ph);
            doc.DefaultPageSettings.Landscape = land;

            // paper type: the saved driver settings win; otherwise look for the paper's words in the driver
            int media = 0;
            byte[] saved = null;
            if (!string.IsNullOrEmpty(j.Devmode)) saved = Convert.FromBase64String(j.Devmode);
            else media = FindMedia(name, j.MediaWords);

            // props = open the driver's Properties box and return the settings; otherwise validate silently
            bool props = j.Mode == "props";
            int r;
            using (var owner = new Form())
            {
                owner.TopMost = true; owner.ShowInTaskbar = false; owner.Opacity = 0;
                owner.FormBorderStyle = FormBorderStyle.None;
                owner.StartPosition = FormStartPosition.CenterScreen; owner.Size = new Size(1, 1);
                if (props) { owner.Show(); owner.Activate(); }
                r = Driver.Run(owner.Handle, doc.PrinterSettings, doc.DefaultPageSettings, saved, media, props);
                if (r != 1 && r != 2 && saved != null)
                {
                    // saved settings no longer valid (driver changed?): start again from the driver's defaults
                    if (media == 0) media = FindMedia(name, j.MediaWords);
                    r = Driver.Run(owner.Handle, doc.PrinterSettings, doc.DefaultPageSettings, null, media, props);
                }
                owner.Close();
            }
            if (r == 2) { Out("CANCEL"); return 0; }
            if (r != 1) throw new Exception("A caixa da impressora \"" + name + "\" não abriu (código " + r + ").");
            if (props) { Out("DEVMODE " + Driver.Last); Out("PROPS"); return 0; }

            try { WriteMargins(doc, j.Pw, j.Ph); } catch { /* margins are a bonus */ }
            if (j.Mode == "margins") return 0;

            Print(doc, j, name, land);
            Out("OK " + doc.PrinterSettings.PrinterName);
            return 0;
        }

        /// <summary>The border the printer cannot reach on this paper, in mm: left top right bottom (sheet upright).</summary>
        static void WriteMargins(PrintDocument doc, double pw, double ph)
        {
            var pg = (PageSettings)doc.DefaultPageSettings.Clone();
            pg.PaperSize = FindPaper(doc.PrinterSettings, pw, ph);
            pg.Landscape = false;
            var pa = pg.PrintableArea;
            float W = Math.Min(pg.PaperSize.Width, pg.PaperSize.Height), H = Math.Max(pg.PaperSize.Width, pg.PaperSize.Height);
            float ax = pa.X, ay = pa.Y, aw = pa.Width, ah = pa.Height, t;
            if (aw > ah) { t = ax; ax = ay; ay = t; t = aw; aw = ah; ah = t; }
            // rounding in some drivers gives -0.08 mm and the like: a border cannot be negative
            double l = Math.Max(0, ax * 0.254), top = Math.Max(0, ay * 0.254), r = Math.Max(0, (W - ax - aw) * 0.254), b = Math.Max(0, (H - ay - ah) * 0.254);
            Out("MARGINS " + l.ToString("0.00", CI) + " " + top.ToString("0.00", CI) + " " + r.ToString("0.00", CI) + " " + b.ToString("0.00", CI));
        }

        /// <summary>Real-size printing: paper and orientation are always those of the laid-out sheet.</summary>
        static void Print(PrintDocument doc, Job j, string name, bool land)
        {
            if (j.Files.Count == 0) throw new Exception("Nenhuma folha para imprimir.");
            foreach (var f in j.Files) if (!File.Exists(f)) throw new Exception("Folha não encontrada: " + f);

            var paper = FindPaper(doc.PrinterSettings, j.Pw, j.Ph);
            doc.PrinterSettings.Copies = 1;
            // one-sided: the Konica driver comes with duplex on, and a layout is always one-sided
            try { doc.PrinterSettings.Duplex = Duplex.Simplex; } catch { }
            doc.DefaultPageSettings.PaperSize = paper;
            doc.DefaultPageSettings.Landscape = land;

            int i = 0;
            doc.QueryPageSettings += (s, e) =>
            {
                e.PageSettings.PaperSize = paper;
                e.PageSettings.Landscape = land;
                e.PageSettings.Margins = new Margins(0, 0, 0, 0);
            };
            doc.PrintPage += (s, e) =>
            {
                var g = e.Graphics;
                g.PageUnit = GraphicsUnit.Millimeter;
                g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                double hx = e.PageSettings.HardMarginX * 0.254, hy = e.PageSettings.HardMarginY * 0.254;
                // real = 100% in place; fit = shrink to the area the printer reaches; number = percentage, centred
                double w = j.Pw, h = j.Ph, x = 0, y = 0;
                if (j.Scale == "fit")
                {
                    var pa = e.PageSettings.PrintableArea;
                    double ax = pa.X * 0.254, ay = pa.Y * 0.254, aw = pa.Width * 0.254, ah = pa.Height * 0.254, t;
                    // some drivers report the area upright even with the sheet lying down
                    if ((aw < ah) != (j.Pw < j.Ph)) { t = ax; ax = ay; ay = t; t = aw; aw = ah; ah = t; }
                    double k = Math.Min(1.0, Math.Min(aw / j.Pw, ah / j.Ph));
                    w = j.Pw * k; h = j.Ph * k; x = ax + (aw - w) / 2; y = ay + (ah - h) / 2;
                }
                else if (!string.IsNullOrEmpty(j.Scale) && j.Scale != "real")
                {
                    double k = double.Parse(j.Scale, CI) / 100.0;
                    w = j.Pw * k; h = j.Ph * k; x = (j.Pw - w) / 2; y = (j.Ph - h) / 2;
                }
                using (var img = Image.FromFile(j.Files[i]))
                    g.DrawImage(img, new RectangleF((float)(x - hx), (float)(y - hy), (float)w, (float)h));
                i++;
                e.HasMorePages = i < j.Files.Count;
            };
            doc.Print();
        }
    }
}
