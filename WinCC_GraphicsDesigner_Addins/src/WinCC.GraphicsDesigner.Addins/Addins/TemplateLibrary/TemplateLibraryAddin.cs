using System;
using System.Windows.Forms;
using WinCC.GraphicsDesigner.Addins.Host;

namespace WinCC.GraphicsDesigner.Addins.TemplateLibrary
{
    internal sealed class TemplateLibraryAddin : IGraphicsAddin
    {
        private TemplateLibraryForm _form;

        public string Id
        {
            get { return "TemplateLibrary"; }
        }

        public string Title
        {
            get { return "Vorlagen in Projektbibliothek"; }
        }

        public string Description
        {
            get
            {
                return "Kopiert die Anwenderobjekt-Vorlagen aus den geöffneten Bildern ins Stammverzeichnis der Projektbibliothek. Je TopCtrlType wird ein Objekt kopiert. Vorhandene Einträge werden nur ersetzt, wenn das Überschreiben angehakt ist.";
            }
        }

        public void Run(IWin32Window owner, GraphicsSession session)
        {
            if (_form != null && !_form.IsDisposed)
            {
                if (_form.WindowState == FormWindowState.Minimized)
                    _form.WindowState = FormWindowState.Normal;
                _form.Activate();
                return;
            }

            _form = new TemplateLibraryForm(session);
            if (owner == null)
                _form.Show();
            else
                _form.Show(owner);
        }

        public void Close()
        {
            TemplateLibraryForm form = _form;
            _form = null;
            if (form == null || form.IsDisposed)
                return;

            try
            {
                form.Close();
            }
            catch (Exception)
            {
            }
        }

        public override string ToString()
        {
            return Title;
        }
    }
}
