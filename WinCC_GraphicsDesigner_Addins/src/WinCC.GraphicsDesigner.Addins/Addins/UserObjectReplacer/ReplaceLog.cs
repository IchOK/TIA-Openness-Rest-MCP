using System;
using System.IO;
using System.Text;

namespace WinCC.GraphicsDesigner.Addins.UserObjectReplacer
{
    internal sealed class ReplaceLog : IDisposable
    {
        private readonly StreamWriter _writer;

        private ReplaceLog(string path, string projectName)
        {
            Path = path;
            _writer = new StreamWriter(path, false, new UTF8Encoding(true));
            _writer.WriteLine("WinCC Graphics Designer Add-ins");
            _writer.WriteLine("Projekt: " + (projectName ?? string.Empty));
            _writer.WriteLine("Start: " + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"));
            _writer.WriteLine("Bilder werden nicht automatisch gespeichert.");
            _writer.WriteLine();
            _writer.Flush();
        }

        public string Path { get; private set; }

        public static ReplaceLog Create(string projectName)
        {
            string directory = System.IO.Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),
                "WinCC-GraphicsAddins",
                "Logs");
            Directory.CreateDirectory(directory);

            string stamp = DateTime.Now.ToString("yyyyMMdd_HHmmss");
            string path = System.IO.Path.Combine(directory, "Anwenderobjekte_" + stamp + ".log");
            int suffix = 2;
            while (File.Exists(path))
            {
                path = System.IO.Path.Combine(directory, "Anwenderobjekte_" + stamp + "_" + suffix + ".log");
                suffix++;
            }

            return new ReplaceLog(path, projectName);
        }

        public void SizeMismatch(UserObjectRow row, int originalWidth, int originalHeight, int libraryWidth, int libraryHeight, string action)
        {
            Write(
                "SIZE",
                row,
                "Original=" + originalWidth + "x" + originalHeight
                + "\tBibliothek=" + libraryWidth + "x" + libraryHeight
                + "\tAktion=" + (action ?? string.Empty));
        }

        public void Error(UserObjectRow row, string message)
        {
            Write("ERROR", row, message);
        }

        public void Note(string message)
        {
            Write("INFO", null, message);
        }

        public void Warn(UserObjectRow row, string message)
        {
            Write("WARN", row, message);
        }

        public void Dispose()
        {
            _writer.Dispose();
        }

        private void Write(string level, UserObjectRow row, string message)
        {
            StringBuilder line = new StringBuilder();
            line.Append(DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"));
            line.Append('\t');
            line.Append(level);
            if (row != null)
            {
                line.Append("\tBild=");
                line.Append(row.PictureName ?? string.Empty);
                line.Append("\tObjekt=");
                line.Append(row.ObjectName ?? string.Empty);
                line.Append("\tTyp=");
                line.Append(row.TypeName ?? string.Empty);
            }

            line.Append('\t');
            line.Append(message ?? string.Empty);
            _writer.WriteLine(line.ToString());
            _writer.Flush();
        }
    }
}
