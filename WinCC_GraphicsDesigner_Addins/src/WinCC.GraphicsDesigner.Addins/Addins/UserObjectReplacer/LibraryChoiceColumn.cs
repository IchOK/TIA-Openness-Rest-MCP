using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

namespace WinCC.GraphicsDesigner.Addins.UserObjectReplacer
{
    internal sealed class LibraryChoiceColumn : DataGridViewColumn
    {
        private readonly List<string> _items = new List<string>();

        public LibraryChoiceColumn()
            : base(new LibraryChoiceCell())
        {
        }

        public void SetItems(IList<string> labels)
        {
            _items.Clear();
            _items.Add(string.Empty);
            if (labels == null)
                return;

            for (int i = 0; i < labels.Count; i++)
            {
                string label = labels[i] ?? string.Empty;
                if (label.Length == 0)
                    continue;
                _items.Add(label);
            }
        }

        public IList<string> Items
        {
            get { return _items; }
        }

        public override object Clone()
        {
            LibraryChoiceColumn copy = (LibraryChoiceColumn)base.Clone();
            copy.SetItems(_items);
            return copy;
        }
    }

    internal sealed class LibraryChoiceCell : DataGridViewTextBoxCell
    {
        public override Type EditType
        {
            get { return typeof(LibraryChoiceEditingControl); }
        }

        public override Type ValueType
        {
            get { return typeof(string); }
        }

        public override object DefaultNewRowValue
        {
            get { return string.Empty; }
        }

        public override void InitializeEditingControl(int rowIndex, object initialFormattedValue, DataGridViewCellStyle dataGridViewCellStyle)
        {
            base.InitializeEditingControl(rowIndex, initialFormattedValue, dataGridViewCellStyle);
            LibraryChoiceEditingControl control = DataGridView.EditingControl as LibraryChoiceEditingControl;
            if (control == null)
                return;

            LibraryChoiceColumn column = OwningColumn as LibraryChoiceColumn;
            IList<string> items = column == null ? null : column.Items;
            string current = Convert.ToString(initialFormattedValue);
            control.BeginEdit(items, current);
        }
    }

    internal sealed class LibraryChoiceEditingControl : ComboBox, IDataGridViewEditingControl
    {
        private readonly List<string> _all = new List<string>();
        private DataGridView _grid;
        private int _rowIndex;
        private bool _valueChanged;
        private bool _applying;
        private bool _notifying;
        private int _filterGeneration;
        private string _original = string.Empty;
        private string _chosen;
        private bool _picked;

        public LibraryChoiceEditingControl()
        {
            DropDownStyle = ComboBoxStyle.DropDown;
            AutoCompleteMode = AutoCompleteMode.None;
            AutoCompleteSource = AutoCompleteSource.None;
            IntegralHeight = false;
            MaxDropDownItems = 18;
            FlatStyle = FlatStyle.Flat;
        }

        public void BeginEdit(IList<string> items, string current)
        {
            _all.Clear();
            if (items != null)
            {
                for (int i = 0; i < items.Count; i++)
                    _all.Add(items[i] ?? string.Empty);
            }

            _original = current ?? string.Empty;
            _chosen = null;
            _picked = false;
            _valueChanged = false;
            _filterGeneration++;
            ShowItems(_all, _original, _original.Length);
        }

        public DataGridView EditingControlDataGridView
        {
            get { return _grid; }
            set { _grid = value; }
        }

        public object EditingControlFormattedValue
        {
            get
            {
                CaptureSelection();
                return _chosen ?? string.Empty;
            }
            set
            {
                _applying = true;
                try
                {
                    Text = Convert.ToString(value) ?? string.Empty;
                }
                finally
                {
                    _applying = false;
                }
            }
        }

        public int EditingControlRowIndex
        {
            get { return _rowIndex; }
            set { _rowIndex = value; }
        }

        public bool EditingControlValueChanged
        {
            get { return _valueChanged; }
            set { _valueChanged = value; }
        }

        public Cursor EditingPanelCursor
        {
            get { return Cursors.Default; }
        }

        public bool RepositionEditingControlOnValueChange
        {
            get { return false; }
        }

        public void ApplyCellStyleToEditingControl(DataGridViewCellStyle dataGridViewCellStyle)
        {
            Font = dataGridViewCellStyle.Font;
            ForeColor = dataGridViewCellStyle.ForeColor;
            BackColor = dataGridViewCellStyle.BackColor;
        }

        public bool EditingControlWantsInputKey(Keys keyData, bool dataGridViewWantsInputKey)
        {
            Keys key = keyData & Keys.KeyCode;
            bool navigation = key == Keys.Up || key == Keys.Down || key == Keys.Left || key == Keys.Right
                || key == Keys.PageUp || key == Keys.PageDown || key == Keys.Home || key == Keys.End
                || key == Keys.Enter;
            if (navigation)
                return DroppedDown;
            return !dataGridViewWantsInputKey;
        }

        public object GetEditingControlFormattedValue(DataGridViewDataErrorContexts context)
        {
            CaptureSelection();
            return _chosen ?? string.Empty;
        }

        public void PrepareEditingControlForEdit(bool selectAll)
        {
            if (selectAll)
                SelectAll();
            else
            {
                SelectionStart = Text.Length;
                SelectionLength = 0;
            }
        }

        private void CommitSoon()
        {
            if (_grid == null || IsDisposed)
                return;

            BeginInvoke(new MethodInvoker(delegate
            {
                if (IsDisposed || _grid == null || !_grid.IsCurrentCellInEditMode)
                    return;
                if (_grid.EditingControl != this)
                    return;
                try
                {
                    _grid.CommitEdit(DataGridViewDataErrorContexts.Commit);
                    _grid.EndEdit();
                }
                catch (Exception)
                {
                }
            }));
        }

        protected override void OnTextUpdate(EventArgs e)
        {
            base.OnTextUpdate(e);
            if (_applying)
                return;

            _chosen = null;
            _picked = false;
            _filterGeneration++;
            int generation = _filterGeneration;
            string text = Text;
            int caret = SelectionStart;
            BeginInvoke(new MethodInvoker(delegate
            {
                if (IsDisposed || generation != _filterGeneration || !ContainsFocus)
                    return;
                ApplyFilter(text, caret);
            }));
        }

        protected override void OnSelectionChangeCommitted(EventArgs e)
        {
            _filterGeneration++;
            base.OnSelectionChangeCommitted(e);
            if (_applying)
                return;

            string selected = SelectedItem as string;
            if (string.IsNullOrEmpty(selected))
                selected = Text ?? string.Empty;
            string resolved = Resolve(selected);
            if (!string.IsNullOrEmpty(resolved))
            {
                _chosen = resolved;
                _picked = true;
                _valueChanged = true;
                _applying = true;
                try
                {
                    Text = resolved;
                }
                finally
                {
                    _applying = false;
                }
            }

            CommitSoon();
        }

        protected override void OnTextChanged(EventArgs e)
        {
            base.OnTextChanged(e);
            if (_applying || _notifying || _grid == null)
                return;

            _valueChanged = true;
            _notifying = true;
            try
            {
                _grid.NotifyCurrentCellDirty(true);
            }
            catch (Exception)
            {
            }
            finally
            {
                _notifying = false;
            }
        }

        protected override void OnValidating(System.ComponentModel.CancelEventArgs e)
        {
            CaptureSelection();
            base.OnValidating(e);
        }

        private void ApplyFilter(string text, int caret)
        {
            string typed = text ?? string.Empty;
            List<string> matches = new List<string>();
            if (typed.Trim().Length == 0)
            {
                matches.AddRange(_all);
            }
            else
            {
                for (int i = 0; i < _all.Count; i++)
                {
                    string item = _all[i];
                    if (item.Length == 0)
                        continue;
                    if (item.IndexOf(typed, StringComparison.OrdinalIgnoreCase) >= 0)
                        matches.Add(item);
                }
            }

            ShowItems(matches, typed, caret);
            if (!DroppedDown)
                DroppedDown = true;
            Cursor.Current = Cursors.Default;
        }

        private void ShowItems(IList<string> items, string text, int caret)
        {
            _applying = true;
            try
            {
                BeginUpdate();
                Items.Clear();
                int width = Width;
                for (int i = 0; i < items.Count; i++)
                {
                    string item = items[i] ?? string.Empty;
                    Items.Add(item);
                    int itemWidth = TextRenderer.MeasureText(item, Font).Width + 24;
                    if (itemWidth > width)
                        width = itemWidth;
                }

                DropDownWidth = Math.Min(width, 640);
                Text = text ?? string.Empty;
                int bounded = caret;
                if (bounded < 0)
                    bounded = 0;
                if (bounded > Text.Length)
                    bounded = Text.Length;
                SelectionStart = bounded;
                SelectionLength = 0;
            }
            finally
            {
                EndUpdate();
                _applying = false;
            }
        }

        private void CaptureSelection()
        {
            if (_picked)
                return;

            string selected = SelectedItem as string;
            if (!string.IsNullOrEmpty(selected))
            {
                string resolved = Resolve(selected);
                if (!string.IsNullOrEmpty(resolved))
                {
                    _chosen = resolved;
                    return;
                }
            }

            if (_chosen == null)
                _chosen = Resolve(Text);
        }

        private string Resolve(string text)
        {
            string trimmed = (text ?? string.Empty).Trim();
            if (trimmed.Length == 0)
                return string.Empty;

            string ignoreCase = null;
            string onlyMatch = null;
            int matchCount = 0;
            for (int i = 0; i < _all.Count; i++)
            {
                string item = _all[i];
                if (item.Length == 0)
                    continue;
                if (string.Equals(item, trimmed, StringComparison.Ordinal))
                    return item;
                if (ignoreCase == null && string.Equals(item, trimmed, StringComparison.OrdinalIgnoreCase))
                    ignoreCase = item;
                if (item.IndexOf(trimmed, StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    matchCount++;
                    onlyMatch = item;
                }
            }

            if (ignoreCase != null)
                return ignoreCase;
            if (matchCount == 1)
                return onlyMatch;
            return _original ?? string.Empty;
        }

    }
}
