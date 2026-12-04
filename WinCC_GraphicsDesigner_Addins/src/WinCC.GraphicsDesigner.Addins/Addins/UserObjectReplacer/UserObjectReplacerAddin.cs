using System;
using System.Windows.Forms;
using WinCC.GraphicsDesigner.Addins.Host;

namespace WinCC.GraphicsDesigner.Addins.UserObjectReplacer
{
    internal sealed class UserObjectReplacerAddin : IGraphicsAddin
    {
        private UserObjectReplacerForm _form;

        public string Id
        {
            get { return "UserObjectReplacer"; }
        }

        public string Title
        {
            get { return "Anwenderobjekte ersetzen"; }
        }

        public string Description
        {
            get
            {
                return "Listet Anwenderobjekte in allen offenen Bildern. Die Spalte Ersetzen bietet die Projektbibliothek. TopCtrlType wird vorgewählt, ersetzt werden nur zugeordnete Objekte.";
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

            _form = new UserObjectReplacerForm(session);
            if (owner == null)
                _form.Show();
            else
                _form.Show(owner);
        }

        public void Close()
        {
            UserObjectReplacerForm form = _form;
            _form = null;
            if (form == null)
                return;

            try
            {
                form.ReleaseReferences();
            }
            catch (Exception)
            {
            }

            if (!form.IsDisposed)
            {
                try
                {
                    form.Close();
                }
                catch (Exception)
                {
                }
            }
        }

        public override string ToString()
        {
            return Title;
        }
    }
}
