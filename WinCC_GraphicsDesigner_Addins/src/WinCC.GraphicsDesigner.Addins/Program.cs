using System;
using System.Windows.Forms;
using WinCC.GraphicsDesigner.Addins.Host;

namespace WinCC.GraphicsDesigner.Addins
{
    internal static class Program
    {
        [STAThread]
        private static void Main(string[] args)
        {
            string addinId = ParseAddinId(args);
            if (!SingleInstance.Acquire(addinId))
                return;

            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            MainForm form = new MainForm(addinId);
            SingleInstance.Attach(form);
            Application.Run(form);
        }

        private static string ParseAddinId(string[] args)
        {
            if (args == null)
                return null;

            for (int i = 0; i < args.Length; i++)
            {
                string arg = args[i];
                if (string.IsNullOrEmpty(arg))
                    continue;

                if (string.Equals(arg, "--addin", StringComparison.OrdinalIgnoreCase) && i + 1 < args.Length)
                    return args[i + 1];

                const string prefix = "--addin=";
                if (arg.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
                    return arg.Substring(prefix.Length);
            }

            return null;
        }
    }
}
