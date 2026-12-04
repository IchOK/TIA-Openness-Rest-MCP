using System;
using System.Runtime.InteropServices;
using GRAFEXELib;

namespace WinCC.GraphicsDesigner.Addins.Host
{
    internal sealed class GraphicsSession
    {
        private GraphicsSession(Application application)
        {
            Application = application;
        }

        public Application Application { get; private set; }

        public void Release()
        {
            Application = null;
        }

        public static GraphicsSession Attach(Application application)
        {
            if (application == null)
                throw new ArgumentNullException("application");
            return new GraphicsSession(application);
        }

        public static GraphicsSession Connect()
        {
            object active;
            try
            {
                active = Marshal.GetActiveObject("Grafexe.Application");
            }
            catch (COMException exception)
            {
                throw new InvalidOperationException(
                    "Der Graphics Designer ist nicht geöffnet. Bitte den WinCC Graphics Designer mit einem Projekt starten.",
                    exception);
            }

            Application application = active as Application;
            if (application == null)
            {
                throw new InvalidOperationException(
                    "Der Graphics Designer wurde gefunden, der COM-Typ passt aber nicht zu Grafexe.Application.");
            }

            return new GraphicsSession(application);
        }

        public string Describe()
        {
            string project = Read(delegate { return Application.ProjectName; });
            string version = Read(delegate { return Application.Version; });

            if (string.IsNullOrEmpty(project))
            {
                if (string.IsNullOrEmpty(version))
                    return "Verbunden mit dem Graphics Designer.";
                return "Verbunden mit Graphics Designer " + version + ".";
            }

            if (string.IsNullOrEmpty(version))
                return "Verbunden mit Projekt \"" + project + "\".";
            return "Verbunden mit Projekt \"" + project + "\" (Graphics Designer " + version + ").";
        }

        private static string Read(Func<string> read)
        {
            try
            {
                return read() ?? string.Empty;
            }
            catch (Exception)
            {
                return string.Empty;
            }
        }
    }
}
