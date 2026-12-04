using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;
using WinCC.GraphicsDesigner.Addins.Host;

namespace WinCC.GraphicsDesigner.Addins.TemplateLibrary
{
    internal sealed class TemplateLibraryForm : Form
    {
        private readonly GraphicsSession _session;
        private readonly Label _status;
        private readonly Label _logPath;
        private readonly DataGridView _grid;
        private readonly BindingSource _rowsSource = new BindingSource();
        private readonly Button _copyButton;
        private readonly CheckBox _overwrite;
        private List<TemplateRow> _rows = new List<TemplateRow>();
        private bool _busy;

        public TemplateLibraryForm(GraphicsSession session)
        {
            _session = session;
            Text = "Vorlagen in Projektbibliothek";
            StartPosition = FormStartPosition.CenterScreen;
            Font = new Font("Segoe UI", 9f);
            ClientSize = new Size(980, 560);
            MinimumSize = new Size(760, 420);

            _status = new Label();
            _status.Dock = DockStyle.Top;
            _status.Height = 48;
            _status.Padding = new Padding(12, 12, 12, 0);
            _status.Text = "Geöffnete Bilder werden gelesen.";

            Label note = new Label();
            note.Dock = DockStyle.Top;
            note.Height = 44;
            note.Padding = new Padding(12, 0, 12, 8);
            note.ForeColor = Color.DimGray;
            note.Text = "Je TopCtrlType wird ein Anwenderobjekt ins Stammverzeichnis der Projektbibliothek kopiert. Ist ein Bild mit @@ im Namen geöffnet, wird dieses verwendet, sonst das zuerst gefundene. Vorhandene Einträge werden nur ersetzt, wenn das Überschreiben angehakt ist.";

            _grid = new DataGridView();
            _grid.Dock = DockStyle.Fill;
            _grid.AllowUserToAddRows = false;
            _grid.AllowUserToDeleteRows = false;
            _grid.AllowUserToResizeRows = false;
            _grid.RowHeadersVisible = false;
            _grid.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
            _grid.MultiSelect = false;
            _grid.AutoGenerateColumns = false;
            _grid.BackgroundColor = SystemColors.Window;
            _grid.BorderStyle = BorderStyle.None;
            _grid.CurrentCellDirtyStateChanged += delegate
            {
                if (_grid.IsCurrentCellDirty && _grid.CurrentCell is DataGridViewCheckBoxCell)
                    _grid.CommitEdit(DataGridViewDataErrorContexts.Commit);
            };

            AddCheckColumn("Selected", "Auswahl", 70);
            AddTextColumn("TemplateName", "Vorlage", 220);
            AddTextColumn("PictureName", "Bild", 280);
            AddTextColumn("ObjectName", "Objekt", 180);
            AddTextColumn("Status", "Status", 140);
            _grid.DataSource = _rowsSource;

            Panel bottom = new Panel();
            bottom.Dock = DockStyle.Bottom;
            bottom.Height = 88;

            Button refreshButton = CreateButton("Aktualisieren", 12, delegate { LoadRows(); });
            Button newButton = CreateButton("Alle neuen", 132, delegate { SetSelection(true, false); });
            Button allButton = CreateButton("Alle", 252, delegate { SetSelection(true, true); });
            Button noneButton = CreateButton("Keines", 372, delegate { SetSelection(false, false); });
            _copyButton = CreateButton("Kopieren", 492, delegate { CopySelected(); });
            _copyButton.Width = 110;

            _overwrite = new CheckBox();
            _overwrite.Text = "Vorhandene überschreiben";
            _overwrite.AutoSize = true;
            _overwrite.Location = new Point(616, 14);

            _logPath = new Label();
            _logPath.AutoSize = false;
            _logPath.Location = new Point(12, 48);
            _logPath.Size = new Size(940, 32);
            _logPath.Anchor = AnchorStyles.Left | AnchorStyles.Top | AnchorStyles.Right;
            _logPath.Text = string.Empty;

            bottom.Controls.Add(refreshButton);
            bottom.Controls.Add(newButton);
            bottom.Controls.Add(allButton);
            bottom.Controls.Add(noneButton);
            bottom.Controls.Add(_copyButton);
            bottom.Controls.Add(_overwrite);
            bottom.Controls.Add(_logPath);

            Controls.Add(_grid);
            Controls.Add(bottom);
            Controls.Add(note);
            Controls.Add(_status);

            Shown += delegate { LoadRows(); };
        }

        private void LoadRows()
        {
            if (_busy)
                return;

            _busy = true;
            UseWaitCursor = true;
            _copyButton.Enabled = false;
            _status.Text = "Geöffnete Bilder werden gelesen.";
            _status.Update();
            try
            {
                List<string> warnings = new List<string>();
                _rows = TemplateLibraryService.Scan(_session, warnings);
                _rowsSource.DataSource = _rows;
                int fresh = 0;
                for (int i = 0; i < _rows.Count; i++)
                {
                    if (!_rows[i].AlreadyExists)
                        fresh++;
                }

                string text = _rows.Count + " Vorlagen, davon " + fresh + " noch nicht in der Projektbibliothek.";
                if (warnings.Count > 0)
                    text += " " + warnings[0];
                _status.Text = text;
            }
            catch (Exception exception)
            {
                _rows = new List<TemplateRow>();
                _rowsSource.DataSource = _rows;
                _status.Text = exception.Message;
            }
            finally
            {
                UseWaitCursor = false;
                _copyButton.Enabled = true;
                _busy = false;
            }
        }

        private void CopySelected()
        {
            if (_busy)
                return;

            _grid.EndEdit();
            int selected = 0;
            int replaceCount = 0;
            for (int i = 0; i < _rows.Count; i++)
            {
                if (!_rows[i].Selected)
                    continue;
                selected++;
                if (_rows[i].AlreadyExists)
                    replaceCount++;
            }

            if (selected == 0)
            {
                MessageBox.Show(
                    this,
                    "Keine Vorlage ausgewählt.",
                    Text,
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Information);
                return;
            }

            string prompt = selected + " Vorlagen ins Stammverzeichnis der Projektbibliothek kopieren?\r\n\r\n";
            if (_overwrite.Checked)
                prompt += replaceCount + " vorhandene Einträge werden ersetzt. Die geöffneten Bilder bleiben unverändert.";
            else
                prompt += "Vorhandene Einträge werden nicht überschrieben. Die geöffneten Bilder bleiben unverändert.";

            DialogResult answer = MessageBox.Show(
                this,
                prompt,
                Text,
                MessageBoxButtons.OKCancel,
                MessageBoxIcon.Question);
            if (answer != DialogResult.OK)
                return;

            _busy = true;
            UseWaitCursor = true;
            _copyButton.Enabled = false;
            try
            {
                TemplateCopyResult result = TemplateLibraryService.Copy(_session, _rows, _overwrite.Checked, UpdateStatus);
                _logPath.Text = "Protokoll: " + result.LogPath;
                _status.Text = "Neu: " + result.Copied + ", überschrieben: " + result.Overwritten + ", übersprungen: " + result.Skipped + ", Fehler: " + result.Failed + ".";
                LoadRowsAfterCopy();
                MessageBox.Show(
                    this,
                    _status.Text + "\r\n\r\n" + result.LogPath,
                    Text,
                    MessageBoxButtons.OK,
                    result.Failed == 0 ? MessageBoxIcon.Information : MessageBoxIcon.Warning);
            }
            catch (Exception exception)
            {
                _status.Text = exception.Message;
                MessageBox.Show(this, exception.Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
            finally
            {
                UseWaitCursor = false;
                _copyButton.Enabled = true;
                _busy = false;
            }
        }

        private void LoadRowsAfterCopy()
        {
            try
            {
                List<string> warnings = new List<string>();
                _rows = TemplateLibraryService.Scan(_session, warnings);
                _rowsSource.DataSource = _rows;
            }
            catch (Exception)
            {
            }
        }

        private void UpdateStatus(string text)
        {
            _status.Text = text;
            _status.Update();
        }

        private void SetSelection(bool selected, bool includeExisting)
        {
            _grid.EndEdit();
            for (int i = 0; i < _rows.Count; i++)
            {
                if (selected && _rows[i].AlreadyExists && !includeExisting)
                    _rows[i].Selected = false;
                else
                    _rows[i].Selected = selected;
            }

            _rowsSource.ResetBindings(false);
        }

        private Button CreateButton(string text, int left, EventHandler click)
        {
            Button button = new Button();
            button.Text = text;
            button.Location = new Point(left, 10);
            button.Size = new Size(110, 28);
            button.Click += click;
            return button;
        }

        private void AddCheckColumn(string property, string header, int width)
        {
            DataGridViewCheckBoxColumn column = new DataGridViewCheckBoxColumn();
            column.DataPropertyName = property;
            column.HeaderText = header;
            column.Name = property;
            column.Width = width;
            _grid.Columns.Add(column);
        }

        private void AddTextColumn(string property, string header, int width)
        {
            DataGridViewTextBoxColumn column = new DataGridViewTextBoxColumn();
            column.DataPropertyName = property;
            column.HeaderText = header;
            column.Name = property;
            column.Width = width;
            column.ReadOnly = true;
            _grid.Columns.Add(column);
        }
    }
}
