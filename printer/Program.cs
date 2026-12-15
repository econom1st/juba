using System;
using System.Collections.Generic;
using System.Drawing.Printing;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows.Forms;

namespace Juba.Print
{
    /// <summary>
    /// JubaPrint.exe
    ///   list              printers as JSON
    ///   run job.json      print / props / margins, as Juba asks
    ///   regua file.png    draw the calibration sheet only
    ///   (no arguments)    test menu for the shop counter
    /// </summary>
    internal static class Program
    {
        [STAThread]
        static int Main(string[] args)
        {
            Console.OutputEncoding = new UTF8Encoding(false);
            Application.EnableVisualStyles();
            try
            {
                if (args.Length == 0) return Menu();
                switch (args[0].ToLowerInvariant())
                {
                    case "list":
                        Console.WriteLine(Engine.ListJson());
                        return 0;
                    case "run":
                        if (args.Length < 2) throw new Exception("Faltou o arquivo do trabalho.");
                        return Engine.Run(Job.FromFile(args[1]));
                    case "regua":
                        Ruler.Save(args.Length > 1 ? args[1] : "regua.png", "(nenhuma)", "(nenhum)", "(não medida)");
                        return 0;
                    default:
                        if (args[0].EndsWith(".json", StringComparison.OrdinalIgnoreCase)) return Engine.Run(Job.FromFile(args[0]));
                        throw new Exception("Comando desconhecido: " + args[0]);
                }
            }
            catch (Exception e)
            {
                Console.Error.WriteLine("ERRO " + e.Message);
                return 1;
            }
        }

        // ---------- test menu: double-click JubaPrint.exe ----------

        static int Menu()
        {
            Console.Title = "JubaPrint · teste de impressão";
            while (true)
            {
                Console.Clear();
                Console.WriteLine();
                Console.WriteLine("  JubaPrint · teste de impressão da Juba");
                Console.WriteLine("  =======================================");
                Console.WriteLine();
                var printers = PrinterSettings.InstalledPrinters.Cast<string>().ToList();
                string def = new PrinterSettings().PrinterName;
                if (printers.Count == 0) { Console.WriteLine("  Nenhuma impressora instalada neste computador."); Pause(); return 1; }
                Console.WriteLine("  Impressoras encontradas:");
                for (int i = 0; i < printers.Count; i++)
                    Console.WriteLine("   " + (i + 1).ToString().PadLeft(2) + ". " + printers[i] + (printers[i] == def ? "  (padrão)" : ""));
                Console.WriteLine();
                Console.Write("  Número da impressora (0 = sair): ");
                int n;
                if (!int.TryParse(Console.ReadLine(), out n) || n < 0 || n > printers.Count) continue;
                if (n == 0) return 0;
                PrinterMenu(printers[n - 1]);
            }
        }

        static void PrinterMenu(string printer)
        {
            string family = Engine.Family(printer);
            string devmode = null;
            while (true)
            {
                Console.WriteLine();
                Console.WriteLine("  " + printer);
                Console.WriteLine("    1. Imprimir a régua em papel sulfite");
                Console.WriteLine("    2. Imprimir a régua em papel especial (fosco / cartão)");
                Console.WriteLine("    3. Abrir as Propriedades da impressora (a próxima régua usa o que você escolher)");
                Console.WriteLine("    4. Ver a borda que a impressora não alcança");
                Console.WriteLine("    0. Voltar");
                Console.Write("  Opção: ");
                string op = (Console.ReadLine() ?? "").Trim();
                if (op == "0" || op == "") return;
                try
                {
                    if (op == "1" || op == "2")
                    {
                        string media = op == "1" ? "sulfite" : "especial";
                        PrintRuler(printer, family, media, devmode);
                    }
                    else if (op == "3")
                    {
                        var lines = Capture(() => Engine.Run(new Job { PrinterName = printer, Mode = "props", Devmode = devmode, MediaWords = Engine.MediaWordsFor(family, "especial") }));
                        var dm = lines.FirstOrDefault(l => l.StartsWith("DEVMODE "));
                        if (lines.Contains("CANCEL")) Console.WriteLine("  Propriedades canceladas. Nada mudou.");
                        else if (dm != null) { devmode = dm.Substring(8); Console.WriteLine("  Ajustes guardados para os próximos testes desta impressora."); }
                    }
                    else if (op == "4")
                    {
                        var lines = Capture(() => Engine.Run(new Job { PrinterName = printer, Mode = "margins", Devmode = devmode }));
                        Console.WriteLine("  Borda que a impressora não alcança (esq. cima dir. baixo, mm): " + Margins(lines));
                    }
                }
                catch (Exception e)
                {
                    Console.WriteLine("  ERRO: " + e.Message);
                }
            }
        }

        static void PrintRuler(string printer, string family, string media, string devmode)
        {
            var dir = Path.Combine(Path.GetTempPath(), "juba-teste-" + DateTime.Now.Ticks);
            Directory.CreateDirectory(dir);
            try
            {
                var words = Engine.MediaWordsFor(family, media);
                var probe = Capture(() => Engine.Run(new Job { PrinterName = printer, Mode = "margins", Devmode = devmode, MediaWords = words }));
                var mediaLine = probe.FirstOrDefault(l => l.StartsWith("MEDIA "));
                string paperName = devmode != null ? "escolhido nas Propriedades" : mediaLine != null ? mediaLine.Substring(6) : "padrão do driver";
                var file = Path.Combine(dir, "regua.png");
                Ruler.Save(file, printer, paperName, Margins(probe));
                Console.WriteLine("  Enviando a régua (A4, tamanho real)...");
                var lines = Capture(() => Engine.Run(new Job
                {
                    Title = "Juba régua de calibração", PrinterName = printer, Printer = family.ToUpperInvariant(),
                    Devmode = devmode, MediaWords = words, Mode = "print", Files = new List<string> { file },
                    Pw = 210, Ph = 297, Scale = "real"
                }));
                var ok = lines.FirstOrDefault(l => l.StartsWith("OK "));
                Console.WriteLine(ok != null ? "  Rrroar! Régua enviada para " + ok.Substring(3) + ". Tipo de papel: " + paperName + "."
                                             : "  A impressão não confirmou. Respostas: " + string.Join(" | ", lines));
            }
            finally
            {
                try { Directory.Delete(dir, true); } catch { }
            }
        }

        static string Margins(List<string> lines)
        {
            var m = lines.FirstOrDefault(l => l.StartsWith("MARGINS "));
            return m != null ? m.Substring(8) : "(o driver não informou)";
        }

        static List<string> Capture(Func<int> run)
        {
            var lines = new List<string>();
            var old = Engine.Out;
            Engine.Out = s => lines.Add(s);
            try { run(); } finally { Engine.Out = old; }
            return lines;
        }

        static void Pause()
        {
            Console.Write("  Pressione Enter para sair.");
            Console.ReadLine();
        }
    }
}
