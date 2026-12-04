using System;
using System.Drawing;
using System.Windows.Forms;

namespace WinCC.GraphicsDesigner.Addins.Host
{
    internal sealed class MainForm : Form
    {
        private readonly Label _status;
        private readonly Label _description;
        private readonly ListBox _list;
        private readonly string _initialAddinId;
        private GraphicsSession _session;

        public MainForm(string initialAddinId)
        {
            _initialAddinId = initialAddinId;
            Text = "WinCC Graphics Designer Add-ins";
            StartPosition = FormStartPosition.CenterScreen;
            Font = new Font("Segoe UI", 9f);
            ClientSize = new Size(720, 460);
            MinimumSize = new Size(560, 380);

            _status = new Label();
            _status.Dock = DockStyle.Top;
            _status.Height = 52;
            _status.Padding = new Padding(12, 12, 12, 0);
            _status.Text = "Nicht verbunden.";

            _description = new Label();
            _description.Dock = DockStyle.Top;
            _description.Height = 44;
            _description.Padding = new Padding(12, 0, 12, 8);
            _description.ForeColor = Color.DimGray;

            _list = new ListBox();
            _list.Dock = DockStyle.Fill;
            _list.IntegralHeight = false;
            _list.SelectedIndexChanged += delegate { UpdateDescription(); };
            _list.DoubleClick += delegate { OpenSelected(); };

            FlowLayoutPanel buttons = new FlowLayoutPanel();
            buttons.Dock = DockStyle.Bottom;
            buttons.Height = 52;
            buttons.Padding = new Padding(8);
            buttons.FlowDirection = FlowDirection.LeftToRight;
            buttons.WrapContents = false;

            Button openButton = CreateButton("Öffnen", delegate { OpenSelected(); });
            Button connectButton = CreateButton("Verbinden", delegate { TryConnect(true); });
            Button menuButton = CreateButton("Menü im Graphics Designer anlegen", delegate { InstallMenu(); });
            buttons.Controls.Add(openButton);
            buttons.Controls.Add(connectButton);
            buttons.Controls.Add(menuButton);

            IGraphicsAddin[] addins = AddinCatalog.All;
            for (int i = 0; i < addins.Length; i++)
                _list.Items.Add(addins[i]);
            if (_list.Items.Count > 0)
                _list.SelectedIndex = 0;

            Controls.Add(_list);
            Controls.Add(buttons);
            Controls.Add(_description);
            Controls.Add(_status);
        }

        public void RequestOpenAddin(string id)
        {
            if (IsDisposed)
                return;
            if (InvokeRequired)
            {
                BeginInvoke(new Action<string>(RequestOpenAddin), id);
                return;
            }

            Activate();
            if (!string.IsNullOrEmpty(id))
                OpenAddin(id, true);
        }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            TryConnect(false);
            if (!string.IsNullOrEmpty(_initialAddinId))
                OpenAddin(_initialAddinId, true);
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            SingleInstance.Shutdown();
            base.OnFormClosing(e);
        }

        private void TryConnect(bool showError)
        {
            try
            {
                _session = GraphicsSession.Connect();
                _status.Text = _session.Describe();
            }
            catch (Exception exception)
            {
                _session = null;
                _status.Text = exception.Message;
                if (showError)
                {
                    MessageBox.Show(
                        this,
                        exception.Message,
                        Text,
                        MessageBoxButtons.OK,
                        MessageBoxIcon.Information);
                }
            }
        }

        private void OpenSelected()
        {
            IGraphicsAddin addin = _list.SelectedItem as IGraphicsAddin;
            if (addin == null)
                return;
            OpenAddin(addin.Id, true);
        }

        private void OpenAddin(string id, bool showMissing)
        {
            IGraphicsAddin addin = AddinCatalog.Find(id);
            if (addin == null)
            {
                if (showMissing)
                {
                    MessageBox.Show(
                        this,
                        "Unbekanntes Add-in: " + id,
                        Text,
                        MessageBoxButtons.OK,
                        MessageBoxIcon.Warning);
                }
                return;
            }

            if (_session == null)
                TryConnect(false);
            if (_session == null)
            {
                MessageBox.Show(
                    this,
                    "Der Graphics Designer ist nicht geöffnet.",
                    Text,
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Information);
                return;
            }

            try
            {
                addin.Run(this, _session);
            }
            catch (Exception exception)
            {
                MessageBox.Show(
                    this,
                    exception.Message,
                    addin.Title,
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Error);
            }
        }

        private void InstallMenu()
        {
            if (_session == null)
                TryConnect(true);
            if (_session == null)
                return;

            try
            {
                MenuInstallResult result = MenuInstaller.Install(_session.Application);
                if (result.MenuCreated && result.MacroCreated)
                {
                    MessageBox.Show(
                        this,
                        "Das Menü Add-Ins wurde im Graphics Designer angelegt.\r\n" +
                        "Der Eintrag startet „Anwenderobjekte ersetzen“.\r\n" +
                        "Das Menü gilt für die laufende Graphics-Designer-Sitzung.",
                        Text,
                        MessageBoxButtons.OK,
                        MessageBoxIcon.Information);
                    return;
                }

                using (MenuFallbackForm dialog = new MenuFallbackForm(result))
                    dialog.ShowDialog(this);
            }
            catch (Exception exception)
            {
                MessageBox.Show(this, exception.Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void UpdateDescription()
        {
            IGraphicsAddin addin = _list.SelectedItem as IGraphicsAddin;
            _description.Text = addin == null ? string.Empty : addin.Description;
        }

        private static Button CreateButton(string text, EventHandler click)
        {
            Button button = new Button();
            button.Text = text;
            button.AutoSize = true;
            button.Height = 30;
            button.Margin = new Padding(4);
            button.Click += click;
            return button;
        }
    }
}
