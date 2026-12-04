using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;
using GRAFEXELib;

namespace WinCC.GraphicsDesigner.Addins.Host
{
    internal sealed class ProjectLanguage
    {
        public int Id { get; set; }

        public string Name { get; set; }

        public override string ToString()
        {
            if (string.IsNullOrEmpty(Name))
                return Id.ToString();
            return Name + " (" + Id + ")";
        }
    }

    internal sealed class ProjectLanguageSelection
    {
        private ProjectLanguageSelection(bool cancelled, List<int> ids, string description)
        {
            Cancelled = cancelled;
            Ids = ids ?? new List<int>();
            Description = description ?? string.Empty;
        }

        public bool Cancelled { get; private set; }

        public List<int> Ids { get; private set; }

        public string Description { get; private set; }

        public static ProjectLanguageSelection Cancel()
        {
            return new ProjectLanguageSelection(true, new List<int>(), string.Empty);
        }

        public static ProjectLanguageSelection Chosen(List<int> ids, string description)
        {
            return new ProjectLanguageSelection(false, ids, description);
        }
    }

    internal static class ProjectLanguages
    {
        public static ProjectLanguageSelection Select(IWin32Window owner, GRAFEXELib.Application application, bool forceDialog)
        {
            List<ProjectLanguage> available = List(application);
            string project = ProjectKey(application);
            List<int> saved = Load(project);
            if (!forceDialog && saved != null)
            {
                List<int> known = KeepKnown(available, saved);
                if (known.Count > 0)
                    return ProjectLanguageSelection.Chosen(known, Describe(available, known));
            }

            if (available.Count == 0)
            {
                MessageBox.Show(
                    owner,
                    "Der Graphics Designer hat keine Sprachen geliefert. Es wird die aktuelle Datensprache verwendet.",
                    "Projektsprachen",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Information);
                return ProjectLanguageSelection.Chosen(new List<int>(), "aktuelle Datensprache");
            }

            List<int> initial = KeepKnown(available, saved);
            if (initial.Count == 0)
                initial = CurrentOnly(application, available);

            using (ProjectLanguageForm dialog = new ProjectLanguageForm(available, initial))
            {
                if (dialog.ShowDialog(owner) != DialogResult.OK)
                    return ProjectLanguageSelection.Cancel();

                List<int> chosen = dialog.SelectedIds();
                Save(project, chosen);
                return ProjectLanguageSelection.Chosen(chosen, Describe(available, chosen));
            }
        }

        private static List<ProjectLanguage> List(GRAFEXELib.Application application)
        {
            List<ProjectLanguage> choices = new List<ProjectLanguage>();
            if (application == null)
                return choices;

            HMIDataLanguages languages = null;
            try
            {
                languages = application.AvailableDataLanguages;
                int count = languages.Count;
                for (int i = 1; i <= count; i++)
                {
                    HMIDataLanguage language = null;
                    try
                    {
                        language = languages[i];
                        ProjectLanguage choice = new ProjectLanguage();
                        choice.Id = language.LanguageID;
                        try
                        {
                            choice.Name = language.LanguageName ?? string.Empty;
                        }
                        catch (Exception)
                        {
                            choice.Name = string.Empty;
                        }

                        if (choice.Id != 0)
                            choices.Add(choice);
                    }
                    catch (Exception)
                    {
                    }
                    finally
                    {
                        Release(language);
                    }
                }
            }
            catch (Exception)
            {
            }
            finally
            {
                Release(languages);
            }

            choices.Sort(Compare);
            return choices;
        }

        private static string ProjectKey(GRAFEXELib.Application application)
        {
            string name = string.Empty;
            try
            {
                if (application != null)
                    name = application.ProjectName ?? string.Empty;
            }
            catch (Exception)
            {
                name = string.Empty;
            }

            name = name.Trim();
            if (name.Length == 0)
                return "_projekt";

            try
            {
                string file = Path.GetFileNameWithoutExtension(name);
                if (!string.IsNullOrEmpty(file))
                    name = file;
            }
            catch (Exception)
            {
            }

            return name;
        }

        private static List<int> KeepKnown(IList<ProjectLanguage> available, IList<int> saved)
        {
            HashSet<int> known = new HashSet<int>();
            if (available != null)
            {
                for (int i = 0; i < available.Count; i++)
                    known.Add(available[i].Id);
            }

            List<int> result = new List<int>();
            if (saved == null)
                return result;

            for (int i = 0; i < saved.Count; i++)
            {
                int id = saved[i];
                if (known.Contains(id) && !result.Contains(id))
                    result.Add(id);
            }

            return result;
        }

        private static List<int> CurrentOnly(GRAFEXELib.Application application, IList<ProjectLanguage> available)
        {
            List<int> result = new List<int>();
            int current = 0;
            try
            {
                if (application != null)
                    current = application.CurrentDataLanguage;
            }
            catch (Exception)
            {
                current = 0;
            }

            if (available != null)
            {
                for (int i = 0; i < available.Count; i++)
                {
                    if (available[i].Id == current)
                    {
                        result.Add(current);
                        return result;
                    }
                }
            }

            return result;
        }

        private static string Describe(IList<ProjectLanguage> available, IList<int> ids)
        {
            StringBuilder text = new StringBuilder();
            if (ids == null)
                return string.Empty;

            for (int i = 0; i < ids.Count; i++)
            {
                if (text.Length > 0)
                    text.Append(", ");
                text.Append(FindName(available, ids[i]));
            }

            return text.ToString();
        }

        private static string FindName(IList<ProjectLanguage> available, int id)
        {
            if (available != null)
            {
                for (int i = 0; i < available.Count; i++)
                {
                    if (available[i].Id == id && !string.IsNullOrEmpty(available[i].Name))
                        return available[i].Name;
                }
            }

            return id.ToString();
        }

        private static int Compare(ProjectLanguage left, ProjectLanguage right)
        {
            int name = string.Compare(left.Name, right.Name, StringComparison.CurrentCultureIgnoreCase);
            if (name != 0)
                return name;
            return left.Id.CompareTo(right.Id);
        }

        private static List<int> Load(string projectKey)
        {
            string path = FilePath(projectKey);
            if (!File.Exists(path))
                return null;

            List<int> ids = new List<int>();
            string[] lines = File.ReadAllLines(path, Encoding.UTF8);
            for (int i = 0; i < lines.Length; i++)
            {
                string line = (lines[i] ?? string.Empty).Trim();
                if (line.Length == 0 || line.StartsWith("#", StringComparison.Ordinal))
                    continue;
                int id;
                if (int.TryParse(line, out id) && id != 0 && !ids.Contains(id))
                    ids.Add(id);
            }

            return ids;
        }

        private static void Save(string projectKey, IList<int> ids)
        {
            string path = FilePath(projectKey);
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            List<string> lines = new List<string>();
            lines.Add("# Projektsprachen für " + (projectKey ?? string.Empty));
            if (ids != null)
            {
                for (int i = 0; i < ids.Count; i++)
                    lines.Add(ids[i].ToString());
            }

            File.WriteAllLines(path, lines.ToArray(), new UTF8Encoding(true));
        }

        private static string FilePath(string projectKey)
        {
            string directory = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),
                "WinCC-GraphicsAddins",
                "Sprachen");
            return Path.Combine(directory, SafeName(projectKey) + ".txt");
        }

        private static string SafeName(string projectKey)
        {
            string name = string.IsNullOrEmpty(projectKey) ? "_projekt" : projectKey.Trim();
            if (name.Length == 0)
                name = "_projekt";
            char[] invalid = Path.GetInvalidFileNameChars();
            StringBuilder builder = new StringBuilder(name.Length);
            for (int i = 0; i < name.Length && builder.Length < 80; i++)
            {
                char character = name[i];
                bool skip = false;
                for (int j = 0; j < invalid.Length; j++)
                {
                    if (character == invalid[j])
                    {
                        skip = true;
                        break;
                    }
                }

                builder.Append(skip ? '_' : character);
            }

            if (builder.Length == 0)
                return "_projekt";
            return builder.ToString();
        }

        private static void Release(object comObject)
        {
            if (comObject == null)
                return;

            try
            {
                Marshal.FinalReleaseComObject(comObject);
            }
            catch (Exception)
            {
            }
        }
    }

    internal sealed class ProjectLanguageForm : Form
    {
        private readonly CheckedListBox _languages;

        public ProjectLanguageForm(IList<ProjectLanguage> languages, IList<int> selected)
        {
            Text = "Projektsprachen";
            StartPosition = FormStartPosition.CenterParent;
            Font = new System.Drawing.Font("Segoe UI", 9f);
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            ShowInTaskbar = false;
            ClientSize = new System.Drawing.Size(460, 420);

            Label hint = new Label();
            hint.Dock = DockStyle.Top;
            hint.Height = 58;
            hint.Padding = new Padding(12, 10, 12, 4);
            hint.Text = "Die für die Projektierung aktivierten Sprachen kann der Graphics Designer nicht liefern. Nur angehakte Sprachen werden verwendet. Die Auswahl gilt für alle Add-ins und bleibt nach dem Schließen erhalten.";

            Panel buttons = new Panel();
            buttons.Dock = DockStyle.Bottom;
            buttons.Height = 46;

            Button all = new Button();
            all.Text = "Alle";
            all.Location = new System.Drawing.Point(12, 8);
            all.Size = new System.Drawing.Size(80, 28);
            all.Click += delegate { SetAll(true); };

            Button none = new Button();
            none.Text = "Keine";
            none.Location = new System.Drawing.Point(98, 8);
            none.Size = new System.Drawing.Size(80, 28);
            none.Click += delegate { SetAll(false); };

            Button ok = new Button();
            ok.Text = "OK";
            ok.Location = new System.Drawing.Point(268, 8);
            ok.Size = new System.Drawing.Size(84, 28);
            ok.Click += delegate { Accept(); };

            Button cancel = new Button();
            cancel.Text = "Abbrechen";
            cancel.Location = new System.Drawing.Point(360, 8);
            cancel.Size = new System.Drawing.Size(88, 28);
            cancel.DialogResult = DialogResult.Cancel;

            buttons.Controls.Add(all);
            buttons.Controls.Add(none);
            buttons.Controls.Add(ok);
            buttons.Controls.Add(cancel);

            _languages = new CheckedListBox();
            _languages.Dock = DockStyle.Fill;
            _languages.CheckOnClick = true;
            _languages.IntegralHeight = false;
            if (languages != null)
            {
                for (int i = 0; i < languages.Count; i++)
                {
                    int index = _languages.Items.Add(languages[i]);
                    _languages.SetItemChecked(index, Contains(selected, languages[i].Id));
                }
            }

            Controls.Add(_languages);
            Controls.Add(buttons);
            Controls.Add(hint);
            CancelButton = cancel;
            AcceptButton = ok;
        }

        public List<int> SelectedIds()
        {
            List<int> ids = new List<int>();
            for (int i = 0; i < _languages.Items.Count; i++)
            {
                if (!_languages.GetItemChecked(i))
                    continue;
                ProjectLanguage choice = _languages.Items[i] as ProjectLanguage;
                if (choice != null && !ids.Contains(choice.Id))
                    ids.Add(choice.Id);
            }

            return ids;
        }

        private void Accept()
        {
            if (SelectedIds().Count == 0)
            {
                MessageBox.Show(
                    this,
                    "Mindestens eine Sprache auswählen.",
                    Text,
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Information);
                return;
            }

            DialogResult = DialogResult.OK;
            Close();
        }

        private void SetAll(bool check)
        {
            for (int i = 0; i < _languages.Items.Count; i++)
                _languages.SetItemChecked(i, check);
        }

        private static bool Contains(IList<int> ids, int id)
        {
            if (ids == null)
                return false;
            for (int i = 0; i < ids.Count; i++)
            {
                if (ids[i] == id)
                    return true;
            }

            return false;
        }
    }
}
