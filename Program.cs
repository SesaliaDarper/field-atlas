using System;
using System.IO;
using System.Text;
using System.Windows.Forms;

namespace TarkovLocator
{
    internal static class Program
    {
        [STAThread]
        private static int Main(string[] args)
        {
            if (args.Length > 1 && args[0] == "--brand-assets") { BrandMark.WriteAssets(args[1]); return 0; }
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            if (args.Length > 0 && args[0] == "--test") return Tests.Run(args.Length > 1 ? args[1] : Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "test-results.txt"));
            try
            {
                bool smoke = args.Length > 0 && args[0] == "--smoke";
                string previewPath = smoke && args.Length > 1 ? args[1] : null;
                MainForm form = new MainForm(smoke, previewPath);
                Application.Run(form);
                return smoke && !form.SmokePassed ? 1 : 0;
            }
            catch (Exception ex)
            {
                if (args.Length > 0 && args[0] == "--smoke")
                {
                    File.WriteAllText(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "smoke-results.txt"), "FAIL " + ex, new UTF8Encoding(false));
                    return 1;
                }
                MessageBox.Show("启动失败：\n" + ex.Message, "Tarkov Locator", MessageBoxButtons.OK, MessageBoxIcon.Error);
                return 1;
            }
        }
    }
}
