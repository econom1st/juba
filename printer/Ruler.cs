using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;

namespace Juba.Print
{
    /// <summary>A4 calibration sheet at 300 dpi: 100 mm rulers, a 50 mm square and corner marks 5 mm from the edges.</summary>
    internal static class Ruler
    {
        const float DPI = 300f;
        static float P(double mm) => (float)(mm * DPI / 25.4);

        public static void Save(string path, string printer, string paper, string margins)
        {
            int W = (int)Math.Round(P(210)), H = (int)Math.Round(P(297));
            using (var bmp = new Bitmap(W, H, PixelFormat.Format24bppRgb))
            {
                bmp.SetResolution(DPI, DPI);
                using (var g = Graphics.FromImage(bmp))
                {
                    g.Clear(Color.White);
                    g.SmoothingMode = SmoothingMode.AntiAlias;
                    g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
                    Draw(g, printer, paper, margins);
                }
                bmp.Save(path, ImageFormat.Png);
            }
        }

        static void Draw(Graphics g, string printer, string paper, string margins)
        {
            var ink = Color.FromArgb(20, 30, 45);
            var accent = Color.FromArgb(32, 96, 230);
            using (var thin = new Pen(ink, P(0.2)))
            using (var mid = new Pen(ink, P(0.3)))
            using (var bold = new Pen(accent, P(0.4)))
            using (var title = new Font("Segoe UI", 20f, FontStyle.Bold, GraphicsUnit.Point))
            using (var text = new Font("Segoe UI", 10f, FontStyle.Regular, GraphicsUnit.Point))
            using (var small = new Font("Segoe UI", 8f, FontStyle.Regular, GraphicsUnit.Point))
            using (var brush = new SolidBrush(ink))
            using (var accentBrush = new SolidBrush(accent))
            {
                // corner marks 5 mm from each edge: if one is missing, the printer does not reach that edge
                float m = P(5), len = P(8), w = P(210), h = P(297);
                g.DrawLines(mid, new[] { new PointF(m, m + len), new PointF(m, m), new PointF(m + len, m) });
                g.DrawLines(mid, new[] { new PointF(w - m - len, m), new PointF(w - m, m), new PointF(w - m, m + len) });
                g.DrawLines(mid, new[] { new PointF(m, h - m - len), new PointF(m, h - m), new PointF(m + len, h - m) });
                g.DrawLines(mid, new[] { new PointF(w - m - len, h - m), new PointF(w - m, h - m), new PointF(w - m, h - m - len) });

                g.DrawString("Juba · régua de calibração", title, brush, P(20), P(18));
                g.DrawString("Impressora: " + printer, text, brush, P(20), P(30));
                g.DrawString("Papel: " + paper + "    Impresso em " + DateTime.Now.ToString("dd/MM/yyyy HH:mm"), text, brush, P(20), P(35));
                g.DrawString("Borda que a impressora não alcança (esq. cima dir. baixo, mm): " + margins, text, brush, P(20), P(40));

                // horizontal ruler: 100 mm
                float x0 = P(30), y0 = P(70);
                g.DrawLine(bold, x0, y0, x0 + P(100), y0);
                for (int i = 0; i <= 100; i++)
                {
                    float x = x0 + P(i), t = i % 10 == 0 ? P(6) : i % 5 == 0 ? P(4) : P(2.5);
                    g.DrawLine(i % 10 == 0 ? mid : thin, x, y0, x, y0 + t);
                    if (i % 10 == 0) g.DrawString((i / 10).ToString(), small, brush, x - P(1), y0 + P(6.5));
                }
                g.DrawString("100 mm", text, accentBrush, x0 + P(102), y0 - P(2.5));

                // vertical ruler: 100 mm
                float vx = P(30), vy = P(90);
                g.DrawLine(bold, vx, vy, vx, vy + P(100));
                for (int i = 0; i <= 100; i++)
                {
                    float y = vy + P(i), t = i % 10 == 0 ? P(6) : i % 5 == 0 ? P(4) : P(2.5);
                    g.DrawLine(i % 10 == 0 ? mid : thin, vx, y, vx + t, y);
                    if (i % 10 == 0) g.DrawString((i / 10).ToString(), small, brush, vx + P(7), y - P(1.5));
                }
                g.DrawString("100 mm", text, accentBrush, vx - P(3), vy + P(102));

                // 50 mm square
                g.DrawRectangle(bold, P(80), P(100), P(50), P(50));
                g.DrawString("50 × 50 mm", text, accentBrush, P(92), P(122));

                // instructions
                float iy = P(215);
                g.DrawString("Como conferir:", text, brush, P(20), iy);
                var box = new SizeF(P(170), P(11));
                g.DrawString("1. Meça com uma régua: as duas linhas azuis devem ter exatamente 100 mm e o quadrado, 50 mm de lado.", text, brush, new RectangleF(new PointF(P(20), iy + P(7)), box));
                g.DrawString("2. Confira se as quatro marcas de canto, a 5 mm das bordas, saíram. As que faltarem mostram a borda que a impressora não alcança.", text, brush, new RectangleF(new PointF(P(20), iy + P(19)), box));
                g.DrawString("3. Se alguma medida tiver mais de 0,5 mm de diferença, anote o valor e avise.", text, brush, new RectangleF(new PointF(P(20), iy + P(31)), box));

                g.DrawString("Rrroar! Medida certa, corte certo.", small, accentBrush, P(20), P(282));
            }
        }
    }
}
