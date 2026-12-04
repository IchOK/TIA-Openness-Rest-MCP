using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using Gfx = GRAFEXELib;
using WinCC.GraphicsDesigner.Addins.TemplateLibrary;
using WinCC.GraphicsDesigner.Addins.UserObjectReplacer;

namespace WinCC.GraphicsDesigner.Addins.Host
{
    [ComVisible(true)]
    [Guid("C4A8E2F1-6B3D-4F57-9A21-8E5D0C7B1A44")]
    [ProgId("WinCC.GraphicsDesigner.Addins.Connect")]
    [ClassInterface(ClassInterfaceType.None)]
    public class Connect : IDTExtensibility2
    {
        private static bool _winFormsReady;
        private Gfx.Application _application;
        private Gfx.DHMIApplicationEvents_Event _events;
        private GraphicsSession _session;
        private bool _eventsAttached;
        private bool _uiReady;
        private bool _released;

        public void OnConnection(object application, ext_ConnectMode connectMode, object addInInst, ref Array custom)
        {
            _application = application as Gfx.Application;
            if (_application == null)
            {
                Log("OnConnection: Application-Typ nicht erkannt.");
                return;
            }

            _session = GraphicsSession.Attach(_application);
            if (connectMode != ext_ConnectMode.ext_cm_Startup)
                EnsureUi();
        }

        public void OnDisconnection(ext_DisconnectMode removeMode, ref Array custom)
        {
            Log("OnDisconnection");
            ReleaseAll();
        }

        public void OnAddInsUpdate(ref Array custom)
        {
        }

        public void OnStartupComplete(ref Array custom)
        {
            EnsureUi();
        }

        public void OnBeginShutdown(ref Array custom)
        {
            Log("OnBeginShutdown");
            ReleaseAll();
        }

        private void ReleaseAll()
        {
            if (_released)
                return;
            _released = true;

            try
            {
                UserObjectReplacerAddin replacer = AddinCatalog.Find("UserObjectReplacer") as UserObjectReplacerAddin;
                if (replacer != null)
                    replacer.Close();
                TemplateLibraryAddin templates = AddinCatalog.Find("TemplateLibrary") as TemplateLibraryAddin;
                if (templates != null)
                    templates.Close();
            }
            catch (Exception)
            {
            }

            Gfx.DHMIApplicationEvents_Event events = _events;
            Gfx.Application application = _application;
            GraphicsSession session = _session;
            _eventsAttached = false;
            _events = null;
            _application = null;
            _session = null;
            _uiReady = false;

            if (session != null)
            {
                try
                {
                    session.Release();
                }
                catch (Exception)
                {
                }
            }

            if (events != null)
            {
                try
                {
                    events.MenuItemClicked -= OnMenuItemClicked;
                }
                catch (Exception)
                {
                }

                try
                {
                    events.BeforeQuit -= OnBeforeQuit;
                }
                catch (Exception)
                {
                }
            }

            if (application != null && !object.ReferenceEquals(application, events))
                ReleaseCom(application);
            ReleaseCom(events);
            Log("Add-in freigegeben.");
        }

        private static void CollectUnusedCom()
        {
            try
            {
                GC.Collect();
                GC.Collect();
                bool pending = Marshal.AreComObjectsAvailableForCleanup();
                Marshal.CleanupUnusedObjectsInCurrentContext();
                Log("COM bereinigt, vorher=" + pending + ", nachher=" + Marshal.AreComObjectsAvailableForCleanup());
            }
            catch (Exception exception)
            {
                Log("COM-Bereinigung: " + exception.Message);
            }
        }

        private void OnBeforeQuit(ref bool cancel)
        {
            try
            {
                Log("BeforeQuit");
                ReleaseAll();
            }
            catch (Exception exception)
            {
                Log("BeforeQuit: " + exception.Message);
            }

            CollectUnusedCom();
        }

        private static void ReleaseCom(object com)
        {
            if (com == null || !Marshal.IsComObject(com))
                return;

            try
            {
                Marshal.FinalReleaseComObject(com);
            }
            catch (Exception)
            {
            }
        }

        private void EnsureUi()
        {
            if (_uiReady || _application == null)
                return;

            try
            {
                if (!_eventsAttached)
                {
                    EnableMenuClicks();
                    _events = (Gfx.DHMIApplicationEvents_Event)_application;
                    _events.MenuItemClicked += OnMenuItemClicked;
                    _events.BeforeQuit += OnBeforeQuit;
                    _eventsAttached = true;
                }

                MenuInstaller.EnsureDesignerMenu(_application);
                _uiReady = true;
                Log("Menü Add-Ins angelegt.");
            }
            catch (Exception exception)
            {
                Log("Menü nicht angelegt: " + exception);
            }
        }

        private void EnableMenuClicks()
        {
            try
            {
                if (!_application.DisableVBAEvents)
                    return;

                _application.DisableVBAEvents = false;
                Log("VBA-Ereignisse waren deaktiviert und wurden wieder eingeschaltet.");
            }
            catch (Exception exception)
            {
                Log("VBA-Ereignisse: " + exception.Message);
            }
        }

        private static void Log(string message)
        {
            try
            {
                string directory = Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),
                    "WinCC-GraphicsAddins",
                    "Logs");
                Directory.CreateDirectory(directory);
                File.AppendAllText(
                    Path.Combine(directory, "Addin.log"),
                    DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + " " + message + Environment.NewLine);
            }
            catch (Exception)
            {
            }
        }

        private void OnMenuItemClicked(Gfx.HMIMenuItem menuItem)
        {
            try
            {
                if (menuItem == null || _session == null)
                    return;

                string key = Convert.ToString(menuItem.Key);
                string label = menuItem.Label ?? string.Empty;
                if (string.Equals(key, MenuInstaller.ItemKey, StringComparison.Ordinal)
                    || string.Equals(label, "Anwenderobjekte ersetzen", StringComparison.OrdinalIgnoreCase))
                {
                    OpenReplacer();
                    return;
                }

                if (string.Equals(key, MenuInstaller.TemplateItemKey, StringComparison.Ordinal)
                    || string.Equals(label, "Vorlagen in Projektbibliothek", StringComparison.OrdinalIgnoreCase))
                {
                    OpenTemplateLibrary();
                }
            }
            catch (Exception exception)
            {
                Log("Menüklick: " + exception.Message);
                try
                {
                    MessageBox.Show(exception.Message, "Add-Ins", MessageBoxButtons.OK, MessageBoxIcon.Error);
                }
                catch (Exception)
                {
                }
            }
        }

        private void OpenTemplateLibrary()
        {
            if (_session == null)
                return;

            PrepareWinForms();
            try
            {
                IGraphicsAddin addin = AddinCatalog.Find("TemplateLibrary");
                if (addin == null)
                    return;
                addin.Run(null, _session);
            }
            catch (Exception exception)
            {
                Log("Vorlagen-Fenster: " + exception.Message);
                MessageBox.Show(
                    exception.Message,
                    "Vorlagen in Projektbibliothek",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Error);
            }
        }

        private void OpenReplacer()
        {
            if (_session == null)
                return;

            PrepareWinForms();
            try
            {
                IGraphicsAddin addin = AddinCatalog.Find("UserObjectReplacer");
                if (addin == null)
                    return;
                addin.Run(null, _session);
            }
            catch (Exception exception)
            {
                Log("Ersetzen-Fenster: " + exception.Message);
                MessageBox.Show(
                    exception.Message,
                    "Anwenderobjekte ersetzen",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Error);
            }
        }

        private static void PrepareWinForms()
        {
            if (_winFormsReady)
                return;
            _winFormsReady = true;
            try
            {
                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
            }
            catch (Exception)
            {
            }
        }
    }
}
