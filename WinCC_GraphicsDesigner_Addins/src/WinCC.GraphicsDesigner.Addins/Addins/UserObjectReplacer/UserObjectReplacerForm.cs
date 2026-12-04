using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Windows.Forms;
using WinCC.GraphicsDesigner.Addins.Host;

namespace WinCC.GraphicsDesigner.Addins.UserObjectReplacer
{
    internal sealed class UserObjectReplacerForm : Form
    {
        private GraphicsSession _session;
        private readonly DataGridView _pictures;
        private readonly DataGridView _grid;
        private readonly CheckedListBox _properties;
        private readonly Label _status;
        private readonly Label _logPath;
        private readonly Button _replaceButton;
        private readonly Button _refreshButton;
        private readonly Button _loadButton;
        private readonly Button _openLogButton;
        private readonly SplitContainer _split;
        private readonly List<PictureRow> _pictureRows = new List<PictureRow>();
        private readonly List<UserObjectRow> _rows = new List<UserObjectRow>();
        private readonly Dictionary<string, HashSet<string>> _columnFilters = new Dictionary<string, HashSet<string>>(StringComparer.OrdinalIgnoreCase);
        private List<LibraryChoice> _libraryChoices = new List<LibraryChoice>();
        private bool? _sizeAnswerForAll;
        private bool _updatingProperties;
        private string _logFile;

        public void ReleaseReferences()
        {
            try
            {
                LibraryIndex.Release(_libraryChoices);
            }
            catch (Exception)
            {
            }

            _libraryChoices = new List<LibraryChoice>();
            if (_session != null)
            {
                try
                {
                    _session.Release();
                }
                catch (Exception)
                {
                }
            }

            _session = null;
        }

        public UserObjectReplacerForm(GraphicsSession session)
        {
            _session = session;
            Text = "Anwenderobjekte ersetzen";
            StartPosition = FormStartPosition.CenterParent;
            Font = new Font("Segoe UI", 9f);
            ClientSize = new Size(1100, 760);
            MinimumSize = new Size(860, 620);

            Panel top = new Panel();
            top.Dock = DockStyle.Top;
            top.Height = 44;

            _refreshButton = new Button();
            _refreshButton.Text = "Bilder aktualisieren";
            _refreshButton.Location = new Point(12, 8);
            _refreshButton.Size = new Size(150, 28);
            _refreshButton.Click += delegate { LoadPictures(); };

            _status = new Label();
            _status.AutoSize = false;
            _status.Location = new Point(174, 12);
            _status.Size = new Size(800, 22);
            _status.Anchor = AnchorStyles.Left | AnchorStyles.Top | AnchorStyles.Right;
            _status.Text = "Bereit.";

            top.Controls.Add(_refreshButton);
            top.Controls.Add(_status);

            _pictures = CreateGrid();
            _pictures.Dock = DockStyle.Fill;
            ConfigureGrid(_pictures, "Selected");
            AddCheckColumn(_pictures, "Selected", "Auswahl", 70);
            AddTextColumn(_pictures, "PictureName", "Bild");
            AddTextColumn(_pictures, "PicturePath", "Pfad");

            Panel pictureButtons = new Panel();
            pictureButtons.Dock = DockStyle.Bottom;
            pictureButtons.Height = 40;

            Button allPictures = new Button();
            allPictures.Text = "Alle Bilder";
            allPictures.Location = new Point(12, 6);
            allPictures.Size = new Size(110, 28);
            allPictures.Click += delegate { SetPictureSelection(true); };

            Button noPictures = new Button();
            noPictures.Text = "Keine Bilder";
            noPictures.Location = new Point(128, 6);
            noPictures.Size = new Size(110, 28);
            noPictures.Click += delegate { SetPictureSelection(false); };

            _loadButton = new Button();
            _loadButton.Text = "Objekte laden";
            _loadButton.Location = new Point(248, 6);
            _loadButton.Size = new Size(140, 28);
            _loadButton.Click += delegate { LoadObjects(); };

            pictureButtons.Controls.Add(allPictures);
            pictureButtons.Controls.Add(noPictures);
            pictureButtons.Controls.Add(_loadButton);

            Panel picturePane = new Panel();
            picturePane.Dock = DockStyle.Fill;
            picturePane.Controls.Add(_pictures);
            picturePane.Controls.Add(pictureButtons);

            Panel filterPane = new Panel();
            filterPane.Dock = DockStyle.Top;
            filterPane.Height = 148;

            Label filterLabel = new Label();
            filterLabel.AutoSize = false;
            filterLabel.Location = new Point(12, 6);
            filterLabel.Size = new Size(940, 32);
            filterLabel.Anchor = AnchorStyles.Left | AnchorStyles.Top | AnchorStyles.Right;
            filterLabel.Text = "Eigenschaften (Name, nicht Wert). Mehrere Namen: das Objekt muss jede gewählte Eigenschaft besitzen. Ohne Auswahl werden alle geladenen Anwenderobjekte gezeigt.";

            _properties = new CheckedListBox();
            _properties.Location = new Point(12, 40);
            _properties.Size = new Size(780, 96);
            _properties.Anchor = AnchorStyles.Left | AnchorStyles.Top | AnchorStyles.Right | AnchorStyles.Bottom;
            _properties.CheckOnClick = true;
            _properties.ItemCheck += OnPropertyCheck;

            Button clearFilter = new Button();
            clearFilter.Text = "Filter leeren";
            clearFilter.Location = new Point(804, 40);
            clearFilter.Size = new Size(150, 28);
            clearFilter.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            clearFilter.Click += delegate { ClearPropertyFilter(); };

            filterPane.Controls.Add(filterLabel);
            filterPane.Controls.Add(_properties);
            filterPane.Controls.Add(clearFilter);

            _grid = CreateGrid();
            _grid.Dock = DockStyle.Fill;
            ConfigureGrid(_grid, "Selected");
            _grid.CurrentCellDirtyStateChanged += delegate
            {
                if (!_grid.IsCurrentCellDirty)
                    return;
                if (_grid.CurrentCell is DataGridViewCheckBoxCell)
                    _grid.CommitEdit(DataGridViewDataErrorContexts.Commit);
            };
            _grid.CellEndEdit += OnGridEndEdit;
            _grid.DataError += delegate(object sender, DataGridViewDataErrorEventArgs args)
            {
                args.ThrowException = false;
            };
            AddCheckColumn(_grid, "Selected", "Auswahl", 70);
            AddTextColumn(_grid, "PictureName", "Bild");
            AddTextColumn(_grid, "ObjectName", "Name");
            AddTextColumn(_grid, "TopCtrlType", "TopCtrlType", 140);
            AddLibraryColumn();
            AddTextColumn(_grid, "Width", "Breite", 80);
            AddTextColumn(_grid, "Height", "Höhe", 80);
            for (int i = 0; i < _grid.Columns.Count; i++)
            {
                _grid.Columns[i].Tag = _grid.Columns[i].HeaderText;
                _grid.Columns[i].HeaderCell.ToolTipText = "Klicken filtert diese Spalte. Leere Zellen stehen als (Leer) zur Auswahl.";
            }

            _grid.ColumnHeaderMouseClick += OnObjectColumnHeaderClick;
            RefreshColumnFilterMarks();

            Panel objectPane = new Panel();
            objectPane.Dock = DockStyle.Fill;
            objectPane.Controls.Add(_grid);
            objectPane.Controls.Add(filterPane);

            _split = new SplitContainer();
            _split.Dock = DockStyle.Fill;
            _split.Orientation = Orientation.Horizontal;
            _split.Panel1.Controls.Add(picturePane);
            _split.Panel2.Controls.Add(objectPane);

            Panel bottom = new Panel();
            bottom.Dock = DockStyle.Bottom;
            bottom.Height = 118;

            Button allButton = new Button();
            allButton.Text = "Alle";
            allButton.Location = new Point(12, 10);
            allButton.Size = new Size(90, 28);
            allButton.Click += delegate { SetVisibleSelection(true); };

            Button noneButton = new Button();
            noneButton.Text = "Keines";
            noneButton.Location = new Point(108, 10);
            noneButton.Size = new Size(90, 28);
            noneButton.Click += delegate { SetVisibleSelection(false); };

            _replaceButton = new Button();
            _replaceButton.Text = "Ersetzen";
            _replaceButton.Location = new Point(210, 10);
            _replaceButton.Size = new Size(120, 28);
            _replaceButton.Click += delegate { ReplaceSelected(); };

            Button languagesButton = new Button();
            languagesButton.Text = "Sprachen";
            languagesButton.Location = new Point(340, 10);
            languagesButton.Size = new Size(110, 28);
            languagesButton.Click += delegate { EditLanguages(); };

            Button assignButton = new Button();
            assignButton.Text = "Gefilterte zuweisen";
            assignButton.Location = new Point(460, 10);
            assignButton.Size = new Size(150, 28);
            assignButton.Click += delegate { AssignFilteredLibrary(); };

            Label note = new Label();
            note.AutoSize = false;
            note.Location = new Point(620, 8);
            note.Size = new Size(450, 36);
            note.Anchor = AnchorStyles.Left | AnchorStyles.Top | AnchorStyles.Right;
            note.Text = "Leertaste schaltet die Auswahl um. In der Liste Ersetzen wirken die Pfeiltasten nur bei geöffneter Liste, Enter übernimmt den Eintrag.";

            _logPath = new Label();
            _logPath.AutoSize = false;
            _logPath.Location = new Point(12, 48);
            _logPath.Size = new Size(800, 36);
            _logPath.Anchor = AnchorStyles.Left | AnchorStyles.Top | AnchorStyles.Right;
            _logPath.Text = "Protokoll: noch keines.";

            _openLogButton = new Button();
            _openLogButton.Text = "Ordner öffnen";
            _openLogButton.Location = new Point(820, 48);
            _openLogButton.Size = new Size(134, 28);
            _openLogButton.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            _openLogButton.Enabled = false;
            _openLogButton.Click += delegate { OpenLogFolder(); };

            bottom.Controls.Add(allButton);
            bottom.Controls.Add(noneButton);
            bottom.Controls.Add(_replaceButton);
            bottom.Controls.Add(languagesButton);
            bottom.Controls.Add(assignButton);
            bottom.Controls.Add(note);
            bottom.Controls.Add(_logPath);
            bottom.Controls.Add(_openLogButton);

            Controls.Add(_split);
            Controls.Add(bottom);
            Controls.Add(top);
            _replaceButton.Enabled = false;
        }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            PlaceSplitter();
            LoadPictures();
        }

        private void PlaceSplitter()
        {
            int available = _split.Height - _split.SplitterWidth;
            if (available < 80)
                return;

            int distance = available / 3;
            if (distance < 25)
                distance = 25;
            if (distance > available - 25)
                distance = available - 25;

            try
            {
                _split.SplitterDistance = distance;
            }
            catch (InvalidOperationException)
            {
            }
        }

        private void LoadPictures()
        {
            if (_session == null)
                return;

            _refreshButton.Enabled = false;
            _loadButton.Enabled = false;
            UseWaitCursor = true;
            try
            {
                HashSet<string> previous = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                bool hadPictures = _pictureRows.Count > 0;
                for (int i = 0; i < _pictureRows.Count; i++)
                {
                    if (_pictureRows[i].Selected)
                        previous.Add(_pictureRows[i].Key);
                }

                List<string> warnings = new List<string>();
                List<PictureRow> pictures = ObjectScanner.ListPictures(_session, warnings);
                for (int i = 0; i < pictures.Count; i++)
                    pictures[i].Selected = !hadPictures || previous.Contains(pictures[i].Key);

                _pictureRows.Clear();
                _pictureRows.AddRange(pictures);
                _pictures.DataSource = null;
                _pictures.DataSource = _pictureRows;
                ClearObjects();
                int chosen = CountChosenPictures();
                _status.Text = pictures.Count + " offene Bilder, " + chosen + " ausgewählt. Objekte werden nach der Bestätigung geladen.";
                if (warnings.Count > 0)
                    _status.Text += " Hinweise: " + warnings.Count + ".";
            }
            catch (Exception exception)
            {
                _status.Text = exception.Message;
                MessageBox.Show(this, exception.Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
            finally
            {
                UseWaitCursor = false;
                _refreshButton.Enabled = true;
                _loadButton.Enabled = true;
            }
        }

        private void LoadObjects()
        {
            if (_session == null)
                return;
            if (_pictures.IsCurrentCellDirty)
                _pictures.EndEdit();

            if (CountChosenPictures() == 0)
            {
                MessageBox.Show(
                    this,
                    "Keine Bilder ausgewählt.",
                    Text,
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Information);
                return;
            }

            _refreshButton.Enabled = false;
            _loadButton.Enabled = false;
            _replaceButton.Enabled = false;
            UseWaitCursor = true;
            try
            {
                List<string> warnings = new List<string>();
                _libraryChoices = LibraryIndex.ListProjectItems(_session.Application);
                FillLibraryColumn();
                List<UserObjectRow> rows = ObjectScanner.Scan(_session, _pictureRows, warnings);
                AssignLibraryChoices(rows);
                _rows.Clear();
                _rows.AddRange(rows);
                FillPropertyList();
                ApplyFilter();
                int pictures = CountPictures(rows);
                int assigned = CountAssigned(rows);
                _status.Text = rows.Count + " Anwenderobjekte in " + pictures + " Bildern, "
                    + assigned + " mit Bibliothekselement, "
                    + _libraryChoices.Count + " Elemente in der Projektbibliothek.";
                if (warnings.Count > 0)
                    _status.Text += " Hinweise: " + warnings.Count + ".";
            }
            catch (Exception exception)
            {
                _status.Text = exception.Message;
                MessageBox.Show(this, exception.Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
            finally
            {
                UseWaitCursor = false;
                _refreshButton.Enabled = true;
                _loadButton.Enabled = true;
                _replaceButton.Enabled = _rows.Count > 0;
            }
        }

        private void ClearObjects()
        {
            if (_grid.IsCurrentCellDirty)
                _grid.EndEdit();
            _rows.Clear();
            _columnFilters.Clear();
            RefreshColumnFilterMarks();
            _grid.DataSource = null;
            _updatingProperties = true;
            try
            {
                _properties.Items.Clear();
            }
            finally
            {
                _updatingProperties = false;
            }

            _replaceButton.Enabled = false;
        }

        private void FillPropertyList()
        {
            HashSet<string> names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < _rows.Count; i++)
            {
                foreach (string name in _rows[i].PropertyNames)
                    names.Add(name);
            }

            List<string> sorted = new List<string>(names);
            sorted.Sort(StringComparer.OrdinalIgnoreCase);

            _updatingProperties = true;
            try
            {
                _properties.Items.Clear();
                for (int i = 0; i < sorted.Count; i++)
                    _properties.Items.Add(sorted[i], false);
            }
            finally
            {
                _updatingProperties = false;
            }
        }

        private void OnPropertyCheck(object sender, ItemCheckEventArgs e)
        {
            if (_updatingProperties)
                return;
            BeginInvoke(new Action(ApplyFilter));
        }

        private void ClearPropertyFilter()
        {
            _updatingProperties = true;
            try
            {
                for (int i = 0; i < _properties.Items.Count; i++)
                    _properties.SetItemChecked(i, false);
            }
            finally
            {
                _updatingProperties = false;
            }

            ApplyFilter();
        }

        private void ApplyFilter()
        {
            if (_grid.IsCurrentCellDirty)
                _grid.EndEdit();

            List<string> required = SelectedPropertyNames();
            List<UserObjectRow> visible = new List<UserObjectRow>();
            for (int i = 0; i < _rows.Count; i++)
            {
                if (PassesFilter(_rows[i], required) && PassesColumnFilters(_rows[i]))
                    visible.Add(_rows[i]);
            }

            _grid.DataSource = null;
            _grid.DataSource = visible;
        }

        private bool PassesFilter(UserObjectRow row, List<string> required)
        {
            for (int i = 0; i < required.Count; i++)
            {
                if (!row.PropertyNames.Contains(required[i]))
                    return false;
            }

            return true;
        }

        private bool PassesColumnFilters(UserObjectRow row)
        {
            foreach (KeyValuePair<string, HashSet<string>> filter in _columnFilters)
            {
                string value = ColumnFilterValue(row, filter.Key);
                if (!filter.Value.Contains(value))
                    return false;
            }

            return true;
        }

        private void OnObjectColumnHeaderClick(object sender, DataGridViewCellMouseEventArgs e)
        {
            if (e.ColumnIndex < 0 || e.Button != MouseButtons.Left)
                return;

            DataGridViewColumn column = _grid.Columns[e.ColumnIndex];
            string title = column.Tag as string;
            if (string.IsNullOrEmpty(title))
                return;

            if (_grid.IsCurrentCellInEditMode)
                _grid.EndEdit();

            bool includeEmpty = IsTextFilterColumn(column.Name);
            List<string> values = CollectColumnValues(column.Name, includeEmpty);
            HashSet<string> current;
            _columnFilters.TryGetValue(column.Name, out current);
            Rectangle header = _grid.GetCellDisplayRectangle(e.ColumnIndex, -1, true);
            Point screen = _grid.PointToScreen(new Point(header.Left, header.Bottom));
            HashSet<string> chosen = ColumnFilterForm.Ask(this, title, values, current, screen);
            if (chosen == null)
                return;

            if (chosen.Count >= values.Count)
                _columnFilters.Remove(column.Name);
            else
                _columnFilters[column.Name] = chosen;

            RefreshColumnFilterMarks();
            ApplyFilter();
        }

        private static bool IsTextFilterColumn(string columnName)
        {
            return columnName == "PictureName"
                || columnName == "ObjectName"
                || columnName == "TopCtrlType"
                || columnName == "LibraryChoice";
        }

        private List<string> CollectColumnValues(string columnName, bool includeEmpty)
        {
            HashSet<string> found = new HashSet<string>(StringComparer.Ordinal);
            if (includeEmpty)
                found.Add(string.Empty);

            List<string> required = SelectedPropertyNames();
            for (int i = 0; i < _rows.Count; i++)
            {
                if (!PassesFilter(_rows[i], required))
                    continue;
                found.Add(ColumnFilterValue(_rows[i], columnName));
            }

            List<string> values = new List<string>(found);
            values.Sort(delegate(string left, string right) { return CompareFilterValues(columnName, left, right); });
            return values;
        }

        private static int CompareFilterValues(string columnName, string left, string right)
        {
            if (left.Length == 0 && right.Length != 0)
                return -1;
            if (right.Length == 0 && left.Length != 0)
                return 1;

            int leftNumber;
            int rightNumber;
            if ((columnName == "Width" || columnName == "Height")
                && int.TryParse(left, out leftNumber)
                && int.TryParse(right, out rightNumber))
                return leftNumber.CompareTo(rightNumber);

            return string.Compare(left, right, StringComparison.OrdinalIgnoreCase);
        }

        private static string ColumnFilterValue(UserObjectRow row, string columnName)
        {
            if (columnName == "Selected")
                return row.Selected ? "Ja" : "Nein";
            if (columnName == "PictureName")
                return NormalizeFilterText(row.PictureName);
            if (columnName == "ObjectName")
                return NormalizeFilterText(row.ObjectName);
            if (columnName == "TopCtrlType")
                return NormalizeFilterText(row.TopCtrlType);
            if (columnName == "LibraryChoice")
                return NormalizeFilterText(row.LibraryChoice);
            if (columnName == "Width")
                return row.Width.ToString();
            if (columnName == "Height")
                return row.Height.ToString();
            return string.Empty;
        }

        private static string NormalizeFilterText(string value)
        {
            if (string.IsNullOrEmpty(value))
                return string.Empty;
            string trimmed = value.Trim();
            return trimmed.Length == 0 ? string.Empty : trimmed;
        }

        private void RefreshColumnFilterMarks()
        {
            if (_grid == null)
                return;

            for (int i = 0; i < _grid.Columns.Count; i++)
            {
                DataGridViewColumn column = _grid.Columns[i];
                string title = column.Tag as string;
                if (string.IsNullOrEmpty(title))
                    continue;
                bool active = _columnFilters.ContainsKey(column.Name);
                column.HeaderText = active ? title + " ▼" : title + " ▾";
            }
        }

        private List<string> SelectedPropertyNames()
        {
            List<string> names = new List<string>();
            foreach (object item in _properties.CheckedItems)
                names.Add(Convert.ToString(item));
            return names;
        }

        private void AssignFilteredLibrary()
        {
            if (_grid.IsCurrentCellDirty)
                _grid.EndEdit();

            List<UserObjectRow> visible = new List<UserObjectRow>();
            for (int i = 0; i < _grid.Rows.Count; i++)
            {
                UserObjectRow row = _grid.Rows[i].DataBoundItem as UserObjectRow;
                if (row != null)
                    visible.Add(row);
            }

            if (visible.Count == 0)
            {
                MessageBox.Show(this, "Keine gefilterten Objekte.", Text, MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            if (_libraryChoices.Count == 0)
            {
                MessageBox.Show(
                    this,
                    "Die Projektbibliothek ist noch nicht geladen.",
                    Text,
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Information);
                return;
            }

            List<string> labels = new List<string>();
            labels.Add(string.Empty);
            for (int i = 0; i < _libraryChoices.Count; i++)
            {
                string label = _libraryChoices[i].Label ?? string.Empty;
                if (label.Length > 0 && !labels.Contains(label))
                    labels.Add(label);
            }

            string chosen = AssignLibraryForm.Ask(this, visible.Count, labels);
            if (chosen == null)
                return;

            for (int i = 0; i < visible.Count; i++)
            {
                visible[i].LibraryChoice = chosen;
                visible[i].Selected = chosen.Length > 0;
            }

            ApplyFilter();
            if (chosen.Length == 0)
                _status.Text = visible.Count + " gefilterte Objekte: Ersetzen geleert.";
            else
                _status.Text = visible.Count + " gefilterte Objekte: Ersetzen = " + chosen + ".";
        }

        private void SetVisibleSelection(bool selected)
        {
            if (_grid.DataSource == null)
                return;
            if (_grid.IsCurrentCellDirty)
                _grid.EndEdit();

            CurrencyManager manager = BindingContext[_grid.DataSource] as CurrencyManager;
            if (manager != null)
                manager.SuspendBinding();

            for (int i = 0; i < _grid.Rows.Count; i++)
            {
                UserObjectRow row = _grid.Rows[i].DataBoundItem as UserObjectRow;
                if (row == null)
                    continue;
                bool mark = selected && !string.IsNullOrEmpty(row.LibraryChoice);
                row.Selected = mark;
                _grid.Rows[i].Cells["Selected"].Value = mark;
            }

            if (manager != null)
                manager.ResumeBinding();
            _grid.Refresh();
        }

        private void EditLanguages()
        {
            if (_session == null)
                return;

            ProjectLanguageSelection selection = ProjectLanguages.Select(this, _session.Application, true);
            if (selection.Cancelled)
                return;

            _status.Text = selection.Ids.Count + " Sprachen gespeichert: " + selection.Description + ".";
        }

        private void ReplaceSelected()
        {
            if (_grid.IsCurrentCellDirty)
                _grid.EndEdit();

            List<UserObjectRow> targets = new List<UserObjectRow>();
            for (int i = 0; i < _grid.Rows.Count; i++)
            {
                UserObjectRow row = _grid.Rows[i].DataBoundItem as UserObjectRow;
                if (row != null && row.Selected && !string.IsNullOrEmpty(row.LibraryChoice))
                    targets.Add(row);
            }

            if (targets.Count == 0)
            {
                MessageBox.Show(
                    this,
                    "Keine sichtbaren Objekte mit zugeordnetem Bibliothekselement ausgewählt.",
                    Text,
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Information);
                return;
            }

            ProjectLanguageSelection selection = ProjectLanguages.Select(this, _session.Application, false);
            if (selection.Cancelled)
                return;

            DialogResult confirm = MessageBox.Show(
                this,
                targets.Count + " Objekte in " + CountPictures(targets) + " Bildern durch Bibliotheksobjekte ersetzen?\r\n\r\n" +
                "Sprachen: " + selection.Description + "\r\n\r\n" +
                "Bei gleicher Größe wird das Original gelöscht. Bei abweichender Größe wird nachgefragt, die Bibliotheksgröße bleibt erhalten. Bilder werden nicht gespeichert.",
                Text,
                MessageBoxButtons.OKCancel,
                MessageBoxIcon.Warning);
            if (confirm != DialogResult.OK)
                return;

            _sizeAnswerForAll = null;
            _refreshButton.Enabled = false;
            _replaceButton.Enabled = false;
            UseWaitCursor = true;
            try
            {
                ReplaceResult result = ReplacementService.Replace(_session, targets, _libraryChoices, selection.Ids, UpdateStatus, AskReplaceDespiteSize);
                _logFile = result.LogPath;
                _logPath.Text = "Protokoll: " + result.LogPath;
                _openLogButton.Enabled = File.Exists(result.LogPath);
                _status.Text = "Fertig. Ersetzt: " + result.Replaced
                    + ", wegen Größe nicht ersetzt: " + result.KeptBecauseSize
                    + ", fehlerhaft: " + result.Failed + ".";
                MessageBox.Show(
                    this,
                    "Ersetzt: " + result.Replaced + "\r\n" +
                    "Wegen Größe nicht ersetzt: " + result.KeptBecauseSize + "\r\n" +
                    "Fehlerhaft: " + result.Failed + "\r\n\r\n" +
                    result.LogPath,
                    Text,
                    MessageBoxButtons.OK,
                    result.Failed == 0 ? MessageBoxIcon.Information : MessageBoxIcon.Warning);
                LoadObjects();
                _status.Text = "Fertig. Ersetzt: " + result.Replaced
                    + ", wegen Größe nicht ersetzt: " + result.KeptBecauseSize
                    + ", fehlerhaft: " + result.Failed + ".";
            }
            catch (Exception exception)
            {
                _status.Text = exception.Message;
                MessageBox.Show(this, exception.Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
            finally
            {
                UseWaitCursor = false;
                _refreshButton.Enabled = true;
                _loadButton.Enabled = true;
                _replaceButton.Enabled = _rows.Count > 0;
            }
        }

        private bool AskReplaceDespiteSize(UserObjectRow row, int originalWidth, int originalHeight, int libraryWidth, int libraryHeight)
        {
            if (_sizeAnswerForAll.HasValue)
                return _sizeAnswerForAll.Value;

            bool previousWait = UseWaitCursor;
            UseWaitCursor = false;
            Cursor previous = Cursor.Current;
            Cursor.Current = Cursors.Default;
            try
            {
                SizeDecision decision = SizeDecisionForm.Ask(this, row, originalWidth, originalHeight, libraryWidth, libraryHeight);
                if (decision == SizeDecision.ReplaceAll)
                {
                    _sizeAnswerForAll = true;
                    return true;
                }

                if (decision == SizeDecision.KeepAll)
                {
                    _sizeAnswerForAll = false;
                    return false;
                }

                return decision == SizeDecision.Replace;
            }
            finally
            {
                Cursor.Current = previous;
                UseWaitCursor = previousWait;
            }
        }

        private void UpdateStatus(string text)
        {
            _status.Text = text;
            _status.Update();
        }

        private void OpenLogFolder()
        {
            if (string.IsNullOrEmpty(_logFile) || !File.Exists(_logFile))
                return;

            Process.Start("explorer.exe", "/select,\"" + _logFile + "\"");
        }

        private void AssignLibraryChoices(List<UserObjectRow> rows)
        {
            for (int i = 0; i < rows.Count; i++)
            {
                UserObjectRow row = rows[i];
                LibraryChoice match = LibraryIndex.Match(_libraryChoices, row.TopCtrlType);
                if (match == null)
                {
                    row.LibraryChoice = string.Empty;
                    row.Selected = false;
                    continue;
                }

                row.LibraryChoice = match.Label;
                row.Selected = true;
            }
        }

        private void OnGridEndEdit(object sender, DataGridViewCellEventArgs e)
        {
            if (e.RowIndex < 0 || e.ColumnIndex < 0)
                return;
            if (_grid.Columns[e.ColumnIndex].Name != "LibraryChoice")
                return;

            UserObjectRow row = _grid.Rows[e.RowIndex].DataBoundItem as UserObjectRow;
            if (row == null)
                return;

            bool assigned = !string.IsNullOrEmpty(row.LibraryChoice);
            row.Selected = assigned;
            _grid.Rows[e.RowIndex].Cells["Selected"].Value = assigned;
        }

        private void FillLibraryColumn()
        {
            LibraryChoiceColumn column = _grid.Columns["LibraryChoice"] as LibraryChoiceColumn;
            if (column == null)
                return;

            _grid.DataSource = null;
            List<string> labels = new List<string>();
            for (int i = 0; i < _libraryChoices.Count; i++)
                labels.Add(_libraryChoices[i].Label);
            column.SetItems(labels);
        }

        private static DataGridView CreateGrid()
        {
            DataGridView grid = new DataGridView();
            grid.AllowUserToAddRows = false;
            grid.AllowUserToDeleteRows = false;
            grid.AllowUserToResizeRows = false;
            grid.RowHeadersVisible = false;
            grid.SelectionMode = DataGridViewSelectionMode.CellSelect;
            grid.MultiSelect = true;
            grid.ClipboardCopyMode = DataGridViewClipboardCopyMode.Disable;
            grid.EditMode = DataGridViewEditMode.EditOnKeystrokeOrF2;
            grid.AutoGenerateColumns = false;
            grid.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;
            grid.BackgroundColor = SystemColors.Window;
            grid.BorderStyle = BorderStyle.None;
            return grid;
        }

        private void ConfigureGrid(DataGridView grid, string checkColumn)
        {
            grid.KeyDown += delegate(object sender, KeyEventArgs e)
            {
                if (e.KeyCode != Keys.Space || e.Control || e.Alt)
                    return;
                if (grid.IsCurrentCellInEditMode)
                    return;
                if (grid.CurrentCell != null && grid.CurrentCell.OwningColumn.Name == checkColumn)
                    return;
                ToggleCheck(grid, checkColumn);
                e.Handled = true;
                e.SuppressKeyPress = true;
            };
        }

        private void ToggleCheck(DataGridView grid, string checkColumn)
        {
            if (grid.CurrentCell == null)
                return;
            DataGridViewRow gridRow = grid.Rows[grid.CurrentCell.RowIndex];
            DataGridViewCell cell = gridRow.Cells[checkColumn];
            object current = cell.Value;
            bool selected = current is bool && (bool)current;
            bool next = !selected;
            UserObjectRow objectRow = gridRow.DataBoundItem as UserObjectRow;
            if (objectRow != null && next && string.IsNullOrEmpty(objectRow.LibraryChoice))
                next = false;
            cell.Value = next;
        }

        private void SetPictureSelection(bool selected)
        {
            if (_pictures.IsCurrentCellDirty)
                _pictures.EndEdit();

            for (int i = 0; i < _pictures.Rows.Count; i++)
            {
                PictureRow row = _pictures.Rows[i].DataBoundItem as PictureRow;
                if (row == null)
                    continue;
                row.Selected = selected;
                _pictures.Rows[i].Cells["Selected"].Value = selected;
            }

            int chosen = CountChosenPictures();
            _status.Text = _pictureRows.Count + " offene Bilder, " + chosen + " ausgewählt.";
        }

        private int CountChosenPictures()
        {
            int count = 0;
            for (int i = 0; i < _pictureRows.Count; i++)
            {
                if (_pictureRows[i].Selected)
                    count++;
            }

            return count;
        }

        private void AddLibraryColumn()
        {
            LibraryChoiceColumn column = new LibraryChoiceColumn();
            column.DataPropertyName = "LibraryChoice";
            column.HeaderText = "Ersetzen";
            column.Name = "LibraryChoice";
            column.MinimumWidth = 180;
            column.SortMode = DataGridViewColumnSortMode.NotSortable;
            column.AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill;
            _grid.Columns.Add(column);
        }

        private static int CountAssigned(List<UserObjectRow> rows)
        {
            int count = 0;
            for (int i = 0; i < rows.Count; i++)
            {
                if (!string.IsNullOrEmpty(rows[i].LibraryChoice))
                    count++;
            }

            return count;
        }

        private static void AddCheckColumn(DataGridView grid, string property, string header, int width)
        {
            DataGridViewCheckBoxColumn column = new DataGridViewCheckBoxColumn();
            column.DataPropertyName = property;
            column.HeaderText = header;
            column.Name = property;
            column.Width = width;
            column.MinimumWidth = width;
            column.SortMode = DataGridViewColumnSortMode.NotSortable;
            column.AutoSizeMode = DataGridViewAutoSizeColumnMode.None;
            grid.Columns.Add(column);
        }

        private static void AddTextColumn(DataGridView grid, string property, string header)
        {
            AddTextColumn(grid, property, header, 80);
            grid.Columns[grid.Columns.Count - 1].AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill;
        }

        private static void AddTextColumn(DataGridView grid, string property, string header, int width)
        {
            DataGridViewTextBoxColumn column = new DataGridViewTextBoxColumn();
            column.DataPropertyName = property;
            column.HeaderText = header;
            column.Name = property;
            column.ReadOnly = true;
            column.SortMode = DataGridViewColumnSortMode.NotSortable;
            column.Width = width;
            column.MinimumWidth = width;
            column.AutoSizeMode = DataGridViewAutoSizeColumnMode.None;
            grid.Columns.Add(column);
        }

        private static int CountPictures(List<UserObjectRow> rows)
        {
            HashSet<string> pictures = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < rows.Count; i++)
                pictures.Add((rows[i].PicturePath ?? string.Empty) + "|" + (rows[i].PictureName ?? string.Empty));
            return pictures.Count;
        }
    }

    internal sealed class ColumnFilterForm : Form
    {
        private readonly CheckedListBox _values;
        private readonly TextBox _search;
        private readonly List<string> _all;
        private readonly List<string> _shown = new List<string>();
        private readonly Dictionary<string, bool> _checks = new Dictionary<string, bool>(StringComparer.Ordinal);
        private bool _updating;

        private ColumnFilterForm(string title, List<string> values, HashSet<string> selected)
        {
            Text = "Filter: " + title;
            StartPosition = FormStartPosition.Manual;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            ShowInTaskbar = false;
            Font = new Font("Segoe UI", 9f);
            ClientSize = new Size(300, 420);
            _all = values ?? new List<string>();
            bool unrestricted = selected == null;
            for (int i = 0; i < _all.Count; i++)
            {
                bool check = unrestricted || (selected != null && selected.Contains(_all[i]));
                _checks[_all[i]] = check;
            }

            Panel top = new Panel();
            top.Dock = DockStyle.Top;
            top.Height = 64;

            Label hint = new Label();
            hint.AutoSize = false;
            hint.Location = new Point(8, 6);
            hint.Size = new Size(284, 28);
            hint.Text = "Mehrere Werte möglich. (Leer) sind Zellen ohne Inhalt.";

            _search = new TextBox();
            _search.Location = new Point(8, 34);
            _search.Size = new Size(284, 22);
            _search.TextChanged += delegate { ShowMatches(); };
            top.Controls.Add(hint);
            top.Controls.Add(_search);

            Panel buttons = new Panel();
            buttons.Dock = DockStyle.Bottom;
            buttons.Height = 42;

            Button all = new Button();
            all.Text = "Alle";
            all.Location = new Point(8, 8);
            all.Size = new Size(60, 26);
            all.Click += delegate { SetShown(true); };

            Button none = new Button();
            none.Text = "Keine";
            none.Location = new Point(72, 8);
            none.Size = new Size(64, 26);
            none.Click += delegate { SetShown(false); };

            Button ok = new Button();
            ok.Text = "OK";
            ok.Location = new Point(168, 8);
            ok.Size = new Size(56, 26);
            ok.DialogResult = DialogResult.OK;

            Button cancel = new Button();
            cancel.Text = "Abbrechen";
            cancel.Location = new Point(228, 8);
            cancel.Size = new Size(64, 26);
            cancel.DialogResult = DialogResult.Cancel;

            buttons.Controls.Add(all);
            buttons.Controls.Add(none);
            buttons.Controls.Add(ok);
            buttons.Controls.Add(cancel);

            _values = new CheckedListBox();
            _values.Dock = DockStyle.Fill;
            _values.CheckOnClick = true;
            _values.IntegralHeight = false;
            _values.ItemCheck += OnItemCheck;

            Controls.Add(_values);
            Controls.Add(buttons);
            Controls.Add(top);
            AcceptButton = ok;
            CancelButton = cancel;
            ShowMatches();
        }

        public static HashSet<string> Ask(IWin32Window owner, string title, List<string> values, HashSet<string> selected, Point screen)
        {
            using (ColumnFilterForm dialog = new ColumnFilterForm(title, values, selected))
            {
                dialog.Place(screen);
                if (dialog.ShowDialog(owner) != DialogResult.OK)
                    return null;
                return dialog.CheckedValues();
            }
        }

        private void Place(Point screen)
        {
            Rectangle area = Screen.FromPoint(screen).WorkingArea;
            int x = screen.X;
            int y = screen.Y;
            if (x + Width > area.Right)
                x = area.Right - Width;
            if (x < area.Left)
                x = area.Left;
            if (y + Height > area.Bottom)
                y = screen.Y - Height - 24;
            if (y < area.Top)
                y = area.Top;
            Location = new Point(x, y);
        }

        private HashSet<string> CheckedValues()
        {
            HashSet<string> chosen = new HashSet<string>(StringComparer.Ordinal);
            for (int i = 0; i < _all.Count; i++)
            {
                bool check;
                if (_checks.TryGetValue(_all[i], out check) && check)
                    chosen.Add(_all[i]);
            }

            return chosen;
        }

        private void ShowMatches()
        {
            string text = _search.Text ?? string.Empty;
            text = text.Trim();
            _updating = true;
            _values.BeginUpdate();
            try
            {
                _values.Items.Clear();
                _shown.Clear();
                for (int i = 0; i < _all.Count; i++)
                {
                    string raw = _all[i];
                    string display = DisplayValue(raw);
                    if (text.Length > 0 && display.IndexOf(text, StringComparison.OrdinalIgnoreCase) < 0)
                        continue;
                    _shown.Add(raw);
                    int index = _values.Items.Add(display);
                    bool check;
                    _values.SetItemChecked(index, _checks.TryGetValue(raw, out check) && check);
                }
            }
            finally
            {
                _values.EndUpdate();
                _updating = false;
            }
        }

        private void OnItemCheck(object sender, ItemCheckEventArgs e)
        {
            if (_updating || e.Index < 0 || e.Index >= _shown.Count)
                return;
            _checks[_shown[e.Index]] = e.NewValue == CheckState.Checked;
        }

        private void SetShown(bool check)
        {
            for (int i = 0; i < _shown.Count; i++)
                _checks[_shown[i]] = check;
            ShowMatches();
        }

        private static string DisplayValue(string value)
        {
            if (string.IsNullOrEmpty(value))
                return "(Leer)";
            return value;
        }
    }

    internal sealed class AssignLibraryForm : Form
    {
        private readonly ListBox _list;
        private readonly TextBox _search;
        private readonly List<string> _labels;
        private readonly List<string> _shown = new List<string>();

        private AssignLibraryForm(int count, List<string> labels)
        {
            Text = "Ersetzen zuweisen";
            StartPosition = FormStartPosition.CenterParent;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            ShowInTaskbar = false;
            Font = new Font("Segoe UI", 9f);
            ClientSize = new Size(460, 440);
            _labels = labels ?? new List<string>();

            Label hint = new Label();
            hint.Dock = DockStyle.Top;
            hint.Height = 48;
            hint.Padding = new Padding(12, 8, 12, 0);
            hint.Text = "Das Bibliothekselement wird für alle " + count + " gefilterten Objekte gesetzt. (Leer) entfernt die Zuordnung.";

            Panel searchPane = new Panel();
            searchPane.Dock = DockStyle.Top;
            searchPane.Height = 32;
            _search = new TextBox();
            _search.Location = new Point(12, 4);
            _search.Size = new Size(436, 22);
            _search.Anchor = AnchorStyles.Left | AnchorStyles.Top | AnchorStyles.Right;
            _search.TextChanged += delegate { ShowMatches(); };
            searchPane.Controls.Add(_search);

            Panel buttons = new Panel();
            buttons.Dock = DockStyle.Bottom;
            buttons.Height = 46;

            Button ok = new Button();
            ok.Text = "Zuweisen";
            ok.Location = new Point(268, 8);
            ok.Size = new Size(84, 28);
            ok.Click += delegate { Accept(); };

            Button cancel = new Button();
            cancel.Text = "Abbrechen";
            cancel.Location = new Point(360, 8);
            cancel.Size = new Size(88, 28);
            cancel.DialogResult = DialogResult.Cancel;

            buttons.Controls.Add(ok);
            buttons.Controls.Add(cancel);

            _list = new ListBox();
            _list.Dock = DockStyle.Fill;
            _list.IntegralHeight = false;
            _list.DoubleClick += delegate { Accept(); };

            Controls.Add(_list);
            Controls.Add(buttons);
            Controls.Add(searchPane);
            Controls.Add(hint);
            CancelButton = cancel;
            AcceptButton = ok;
            ShowMatches();
        }

        public static string Ask(IWin32Window owner, int count, List<string> labels)
        {
            using (AssignLibraryForm dialog = new AssignLibraryForm(count, labels))
            {
                if (dialog.ShowDialog(owner) != DialogResult.OK)
                    return null;
                return dialog.SelectedLabel();
            }
        }

        private string SelectedLabel()
        {
            if (_list.SelectedIndex < 0 || _list.SelectedIndex >= _shown.Count)
                return string.Empty;
            return _shown[_list.SelectedIndex] ?? string.Empty;
        }

        private void Accept()
        {
            if (_list.SelectedIndex < 0)
            {
                MessageBox.Show(this, "Ein Bibliothekselement auswählen.", Text, MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            DialogResult = DialogResult.OK;
            Close();
        }

        private void ShowMatches()
        {
            string text = (_search.Text ?? string.Empty).Trim();
            bool hadSelection = _list.SelectedIndex >= 0;
            string previous = hadSelection ? SelectedLabel() : null;
            _list.BeginUpdate();
            try
            {
                _list.Items.Clear();
                _shown.Clear();
                for (int i = 0; i < _labels.Count; i++)
                {
                    string label = _labels[i] ?? string.Empty;
                    string display = label.Length == 0 ? "(Leer)" : label;
                    if (text.Length > 0 && display.IndexOf(text, StringComparison.OrdinalIgnoreCase) < 0)
                        continue;
                    _shown.Add(label);
                    _list.Items.Add(display);
                }
            }
            finally
            {
                _list.EndUpdate();
            }

            if (!hadSelection)
                return;

            for (int i = 0; i < _shown.Count; i++)
            {
                if (string.Equals(_shown[i], previous, StringComparison.Ordinal))
                {
                    _list.SelectedIndex = i;
                    return;
                }
            }
        }
    }

    internal enum SizeDecision
    {
        Keep,
        Replace,
        KeepAll,
        ReplaceAll
    }

    internal sealed class SizeDecisionForm : Form
    {
        private SizeDecision _decision = SizeDecision.Keep;

        private SizeDecisionForm(UserObjectRow row, int originalWidth, int originalHeight, int libraryWidth, int libraryHeight)
        {
            Text = "Abweichende Größe";
            StartPosition = FormStartPosition.CenterParent;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            ShowInTaskbar = false;
            Font = new Font("Segoe UI", 9f);
            ClientSize = new Size(640, 210);

            Label message = new Label();
            message.AutoSize = false;
            message.Location = new Point(16, 16);
            message.Size = new Size(608, 120);
            message.Text = (row.PictureName ?? string.Empty) + "\r\n"
                + (row.ObjectName ?? string.Empty) + "\r\n\r\n"
                + "Original: " + originalWidth + " x " + originalHeight + "\r\n"
                + "Bibliothek: " + libraryWidth + " x " + libraryHeight + "\r\n\r\n"
                + "Soll das Objekt trotzdem ersetzt werden? Das Original wird gelöscht, Breite und Höhe bleiben die des Bibliotheksobjekts. Sonst bleibt das Original unverändert.";
            Controls.Add(message);

            Button replaceButton = CreateButton("Ersetzen", 16, 120, new EventHandler(OnReplace));
            Button keepButton = CreateButton("Nicht ersetzen", 144, 140, new EventHandler(OnKeep));
            Button replaceAllButton = CreateButton("Alle ersetzen", 292, 140, new EventHandler(OnReplaceAll));
            Button keepAllButton = CreateButton("Keine weiteren", 440, 184, new EventHandler(OnKeepAll));
            Controls.Add(replaceButton);
            Controls.Add(keepButton);
            Controls.Add(replaceAllButton);
            Controls.Add(keepAllButton);
            AcceptButton = replaceButton;
            CancelButton = keepButton;
        }

        public static SizeDecision Ask(IWin32Window owner, UserObjectRow row, int originalWidth, int originalHeight, int libraryWidth, int libraryHeight)
        {
            using (SizeDecisionForm dialog = new SizeDecisionForm(row, originalWidth, originalHeight, libraryWidth, libraryHeight))
            {
                dialog.ShowDialog(owner);
                return dialog._decision;
            }
        }

        private Button CreateButton(string text, int left, int width, EventHandler click)
        {
            Button button = new Button();
            button.Text = text;
            button.Location = new Point(left, 160);
            button.Size = new Size(width, 30);
            button.Click += click;
            return button;
        }

        private void OnReplace(object sender, EventArgs e)
        {
            _decision = SizeDecision.Replace;
            DialogResult = DialogResult.OK;
            Close();
        }

        private void OnKeep(object sender, EventArgs e)
        {
            _decision = SizeDecision.Keep;
            DialogResult = DialogResult.Cancel;
            Close();
        }

        private void OnReplaceAll(object sender, EventArgs e)
        {
            _decision = SizeDecision.ReplaceAll;
            DialogResult = DialogResult.OK;
            Close();
        }

        private void OnKeepAll(object sender, EventArgs e)
        {
            _decision = SizeDecision.KeepAll;
            DialogResult = DialogResult.Cancel;
            Close();
        }
    }
}
