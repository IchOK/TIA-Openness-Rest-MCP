using System;
using System.IO;
using System.Text;

namespace WinCC.GraphicsDesigner.Addins.TemplateLibrary
{
    internal sealed class TemplateLog : IDisposable
    {
        private readonly StreamWriter _writer;

        private TemplateLog(string path, string projectName)
        {
            Path = path;
            _writer = new StreamWriter(path, false, new UTF8Encoding(true));
            _writer.WriteLine("WinCC Graphics Designer Add-ins");
            _writer.WriteLine("Projekt: " + (projectName ?? string.Empty));
            _writer.WriteLine("Start: " + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"));
            _writer.WriteLine("Die geöffneten Bilder werden nicht verändert und nicht gespeichert.");
            _writer.WriteLine();
            _writer.Flush();
        }

        public string Path { get; private set; }

        public static TemplateLog Create(string projectName)
        {
            string directory = System.IO.Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),
                "WinCC-GraphicsAddins",
                "Logs");
            Directory.CreateDirectory(directory);

            string stamp = DateTime.Now.ToString("yyyyMMdd_HHmmss");
            string path = System.IO.Path.Combine(directory, "Vorlagen_" + stamp + ".log");
            int suffix = 2;
            while (File.Exists(path))
            {
                path = System.IO.Path.Combine(directory, "Vorlagen_" + stamp + "_" + suffix + ".log");
                suffix++;
            }

            return new TemplateLog(path, projectName);
        }

        public void Info(TemplateRow row, string message)
        {
            Write("INFO", row, message);
        }

        public void Warn(TemplateRow row, string message)
        {
            Write("WARN", row, message);
        }

        public void Error(TemplateRow row, string message)
        {
            Write("ERROR", row, message);
        }

        public void Dispose()
        {
            _writer.Dispose();
        }

        private void Write(string level, TemplateRow row, string message)
        {
            StringBuilder line = new StringBuilder();
            line.Append(DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"));
            line.Append('\t');
            line.Append(level);
            if (row != null)
            {
                line.Append("\tVorlage=");
                line.Append(row.TemplateName ?? string.Empty);
                line.Append("\tBild=");
                line.Append(row.PictureName ?? string.Empty);
                line.Append("\tObjekt=");
                line.Append(row.ObjectName ?? string.Empty);
            }

            line.Append('\t');
            line.Append(message ?? string.Empty);
            _writer.WriteLine(line.ToString());
            _writer.Flush();
        }
    }
}
