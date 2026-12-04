using System;
using System.Collections.Generic;
using System.IO;
using GRAFEXELib;
using WinCC.GraphicsDesigner.Addins.Host;
using WinCC.GraphicsDesigner.Addins.UserObjectReplacer;

namespace WinCC.GraphicsDesigner.Addins.TemplateLibrary
{
    internal sealed class TemplateCopyResult
    {
        public TemplateCopyResult(int copied, int overwritten, int skipped, int failed, string logPath)
        {
            Copied = copied;
            Overwritten = overwritten;
            Skipped = skipped;
            Failed = failed;
            LogPath = logPath ?? string.Empty;
        }

        public int Copied { get; private set; }

        public int Overwritten { get; private set; }

        public int Skipped { get; private set; }

        public int Failed { get; private set; }

        public string LogPath { get; private set; }
    }

    internal static class TemplateLibraryService
    {

        public static List<TemplateRow> Scan(GraphicsSession session, List<string> warnings)
        {
            Dictionary<string, TemplateRow> byName = new Dictionary<string, TemplateRow>(StringComparer.OrdinalIgnoreCase);
            Application application = session.Application;
            Documents documents = null;
            try
            {
                documents = application.Documents;
                int count = documents.Count;
                for (int i = 1; i <= count; i++)
                {
                    Document document = null;
                    try
                    {
                        document = documents[i];
                        ScanDocument(document, byName, warnings);
                    }
                    catch (Exception exception)
                    {
                        warnings.Add("Bild " + i + ": " + exception.Message);
                    }
                    finally
                    {
                        ComValues.Release(document);
                    }
                }
            }
            catch (Exception exception)
            {
                warnings.Add(exception.Message);
            }
            finally
            {
                ComValues.Release(documents);
            }

            HashSet<string> existing = LoadExistingNames(application, warnings);
            List<TemplateRow> rows = new List<TemplateRow>(byName.Values);
            for (int i = 0; i < rows.Count; i++)
            {
                TemplateRow row = rows[i];
                row.AlreadyExists = existing.Contains(row.TemplateName ?? string.Empty);
                row.Selected = !row.AlreadyExists;
            }

            rows.Sort(CompareRows);
            return rows;
        }

        public static TemplateCopyResult Copy(GraphicsSession session, IList<TemplateRow> rows, bool overwrite, Action<string> progress)
        {
            string projectName = string.Empty;
            try
            {
                projectName = session.Application.ProjectName ?? string.Empty;
            }
            catch (Exception)
            {
                projectName = string.Empty;
            }

            int copied = 0;
            int overwritten = 0;
            int skipped = 0;
            int failed = 0;
            using (TemplateLog log = TemplateLog.Create(projectName))
            {
                Application application = session.Application;
                bool restoreEvents = false;
                bool previousEvents = false;
                try
                {
                    previousEvents = application.DisableVBAEvents;
                    application.DisableVBAEvents = true;
                    restoreEvents = true;
                }
                catch (Exception exception)
                {
                    log.Error(null, "DisableVBAEvents: " + exception.Message);
                }

                HMISymbolLibrary library = null;
                List<object> held = new List<object>();
                try
                {
                    string libraryError;
                    library = FindProjectLibrary(application, out libraryError);
                    if (library == null)
                        throw new InvalidOperationException(libraryError ?? "Projektbibliothek wurde nicht gefunden.");

                    log.Info(null, "Projektbibliothek: " + ReadName(library) + ", Ziel: Stammverzeichnis.");
                    HMIFolderItems target = OpenRoot(library, held);
                    HashSet<string> existing = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                    CollectNames(library, existing);

                    List<TemplateRow> selected = new List<TemplateRow>();
                    for (int i = 0; i < rows.Count; i++)
                    {
                        if (rows[i] != null && rows[i].Selected)
                            selected.Add(rows[i]);
                    }

                    for (int i = 0; i < selected.Count; i++)
                    {
                        TemplateRow row = selected[i];
                        if (progress != null)
                        {
                            string action = overwrite && existing.Contains(row.TemplateName) ? "Überschreibe " : "Kopiere ";
                            progress(action + (i + 1) + " von " + selected.Count + ": " + row.TemplateName);
                        }

                        try
                        {
                            CopyOne(application, library, target, existing, row, overwrite, log, ref copied, ref overwritten, ref skipped);
                        }
                        catch (Exception exception)
                        {
                            failed++;
                            log.Error(row, exception.Message);
                        }
                    }
                }
                catch (Exception exception)
                {
                    failed++;
                    log.Error(null, exception.Message);
                }
                finally
                {
                    for (int i = held.Count - 1; i >= 0; i--)
                        ComValues.Release(held[i]);
                    ComValues.Release(library);
                    if (restoreEvents)
                    {
                        try
                        {
                            application.DisableVBAEvents = previousEvents;
                        }
                        catch (Exception exception)
                        {
                            log.Error(null, "DisableVBAEvents zurücksetzen: " + exception.Message);
                        }
                    }
                }

                log.Info(null, "Neu: " + copied + ", überschrieben: " + overwritten + ", übersprungen: " + skipped + ", Fehler: " + failed);
                return new TemplateCopyResult(copied, overwritten, skipped, failed, log.Path);
            }
        }

        private static void CopyOne(
            Application application,
            HMISymbolLibrary library,
            HMIFolderItems target,
            HashSet<string> existing,
            TemplateRow row,
            bool overwrite,
            TemplateLog log,
            ref int copied,
            ref int overwritten,
            ref int skipped)
        {
            if (string.IsNullOrEmpty(row.TemplateName))
            {
                skipped++;
                log.Warn(row, "Die Vorlage hat keinen Namen und wurde nicht kopiert.");
                return;
            }

            bool replacing = existing.Contains(row.TemplateName);
            if (replacing && !overwrite)
            {
                skipped++;
                row.AlreadyExists = true;
                log.Info(row, "Bereits in der Projektbibliothek, nicht überschrieben.");
                return;
            }

            Document document = null;
            HMIObject source = null;
            HMIFolderItem created = null;
            try
            {
                document = FindDocument(application, row.PictureName, row.PicturePath);
                if (document == null)
                    throw new InvalidOperationException("Das Bild ist nicht mehr geöffnet.");

                source = FindObject(document, row.ObjectName);
                if (source == null)
                    throw new InvalidOperationException("Das Objekt wurde im Bild nicht gefunden.");

                if (!ComValues.IsCustomizedObject(source))
                    throw new InvalidOperationException("Das Objekt ist kein Anwenderobjekt.");

                int removed = 0;
                if (replacing)
                {
                    removed = DeleteMatchingItems(library, row.TemplateName);
                    existing.Remove(row.TemplateName);
                }

                try
                {
                    created = target.AddItem(row.TemplateName, source);
                }
                catch (Exception exception)
                {
                    if (replacing)
                        throw new InvalidOperationException("Der bisherige Eintrag wurde entfernt, die neue Vorlage nicht angelegt: " + exception.Message);
                    throw;
                }
                try
                {
                    created.DisplayName = row.TemplateName;
                }
                catch (Exception exception)
                {
                    log.Warn(row, "Anzeigename: " + exception.Message);
                }

                existing.Add(row.TemplateName);
                if (replacing)
                {
                    overwritten++;
                    log.Info(row, "Überschrieben, entfernte Einträge: " + removed + ".");
                }
                else
                {
                    copied++;
                    log.Info(row, "Ins Stammverzeichnis der Projektbibliothek kopiert.");
                }
            }
            finally
            {
                ComValues.Release(created);
                ComValues.Release(source);
                ComValues.Release(document);
            }
        }

        private static void ScanDocument(Document document, Dictionary<string, TemplateRow> byName, List<string> warnings)
        {
            string pictureName = ReadDocumentName(document);
            string picturePath = ReadDocumentPath(document);
            HMIObjects objects = null;
            try
            {
                objects = document.HMIObjects;
                int count = objects.Count;
                for (int i = 1; i <= count; i++)
                {
                    HMIObject obj = null;
                    try
                    {
                        obj = objects[i];
                        if (!ComValues.IsCustomizedObject(obj))
                            continue;

                        string objectName = ComValues.ObjectName(obj);
                        string templateName = ReadProperty(obj, "TopCtrlType");
                        if (string.IsNullOrEmpty(templateName))
                            templateName = objectName;
                        if (string.IsNullOrEmpty(templateName))
                            continue;

                        TemplateRow candidate = new TemplateRow();
                        candidate.TemplateName = templateName;
                        candidate.PictureName = pictureName;
                        candidate.PicturePath = picturePath;
                        candidate.ObjectName = objectName;
                        candidate.PreferTemplatePicture = IsTemplatePicture(pictureName, picturePath);
                        KeepPreferred(byName, candidate);
                    }
                    catch (Exception exception)
                    {
                        warnings.Add("Bild " + pictureName + ", Objekt " + i + ": " + exception.Message);
                    }
                    finally
                    {
                        ComValues.Release(obj);
                    }
                }
            }
            finally
            {
                ComValues.Release(objects);
            }
        }

        private static void KeepPreferred(Dictionary<string, TemplateRow> byName, TemplateRow candidate)
        {
            TemplateRow current;
            if (!byName.TryGetValue(candidate.TemplateName, out current))
            {
                byName.Add(candidate.TemplateName, candidate);
                return;
            }

            if (candidate.PreferTemplatePicture && !current.PreferTemplatePicture)
                byName[candidate.TemplateName] = candidate;
        }

        private static bool IsTemplatePicture(string pictureName, string picturePath)
        {
            return StartsWithTemplateMark(pictureName) || StartsWithTemplateMark(picturePath);
        }

        private static bool StartsWithTemplateMark(string value)
        {
            if (string.IsNullOrEmpty(value))
                return false;

            string file = Path.GetFileName(value.Trim());
            if (string.IsNullOrEmpty(file))
                file = value.Trim();
            return file.StartsWith("@@", StringComparison.Ordinal);
        }

        private static HashSet<string> LoadExistingNames(Application application, List<string> warnings)
        {
            HashSet<string> names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            HMISymbolLibrary library = null;
            try
            {
                string error;
                library = FindProjectLibrary(application, out error);
                if (library == null)
                {
                    warnings.Add(error ?? "Projektbibliothek wurde nicht gefunden.");
                    return names;
                }

                CollectNames(library, names);
            }
            catch (Exception exception)
            {
                warnings.Add("Projektbibliothek: " + exception.Message);
            }
            finally
            {
                ComValues.Release(library);
            }

            return names;
        }

        private static void CollectNames(HMISymbolLibrary library, HashSet<string> names)
        {
            HMIFolderItems items = null;
            try
            {
                items = library.FolderItems;
                CollectNames(items, names, new HashSet<string>(StringComparer.OrdinalIgnoreCase));
            }
            finally
            {
                ComValues.Release(items);
            }
        }

        private static void CollectNames(HMIFolderItems items, HashSet<string> names, HashSet<string> seen)
        {
            if (items == null)
                return;

            int count;
            try
            {
                count = items.Count;
            }
            catch (Exception)
            {
                return;
            }

            for (int i = 1; i <= count; i++)
            {
                HMIFolderItem item = null;
                try
                {
                    item = items[i];
                    AddName(names, ReadItemName(item));
                    AddName(names, ReadDisplayName(item));
                    if (item.Type != HMIFolderItemType.hmiFolderItemTypeFolder)
                        continue;

                    string key = FolderKey(item, i);
                    if (!seen.Add(key))
                        continue;

                    HMIFolderItems children = null;
                    try
                    {
                        children = item.Folder;
                        CollectNames(children, names, seen);
                    }
                    finally
                    {
                        ComValues.Release(children);
                    }
                }
                catch (Exception)
                {
                }
                finally
                {
                    ComValues.Release(item);
                }
            }
        }

        private static int DeleteMatchingItems(HMISymbolLibrary library, string templateName)
        {
            int removed = 0;
            for (int guard = 0; guard < 100; guard++)
            {
                HMIFolderItem item = FindMatchingItem(library, templateName);
                if (item == null)
                    return removed;

                try
                {
                    item.Delete();
                    removed++;
                }
                finally
                {
                    ComValues.Release(item);
                }
            }

            throw new InvalidOperationException("Der Eintrag \"" + templateName + "\" ließ sich nicht vollständig aus der Projektbibliothek entfernen.");
        }

        private static HMIFolderItem FindMatchingItem(HMISymbolLibrary library, string templateName)
        {
            HMIFolderItems items = null;
            try
            {
                items = library.FolderItems;
                return FindMatchingItem(items, templateName, new HashSet<string>(StringComparer.OrdinalIgnoreCase));
            }
            finally
            {
                ComValues.Release(items);
            }
        }

        private static HMIFolderItem FindMatchingItem(HMIFolderItems items, string templateName, HashSet<string> seen)
        {
            if (items == null)
                return null;

            int count;
            try
            {
                count = items.Count;
            }
            catch (Exception)
            {
                return null;
            }

            for (int i = 1; i <= count; i++)
            {
                HMIFolderItem item = null;
                bool keep = false;
                try
                {
                    item = items[i];
                    if (item.Type == HMIFolderItemType.hmiFolderItemTypeItem
                        && (SameName(ReadItemName(item), templateName) || SameName(ReadDisplayName(item), templateName)))
                    {
                        keep = true;
                        return item;
                    }

                    if (item.Type != HMIFolderItemType.hmiFolderItemTypeFolder)
                        continue;

                    string key = FolderKey(item, i);
                    if (!seen.Add(key))
                        continue;

                    HMIFolderItems children = null;
                    try
                    {
                        children = item.Folder;
                        HMIFolderItem found = FindMatchingItem(children, templateName, seen);
                        if (found != null)
                            return found;
                    }
                    finally
                    {
                        ComValues.Release(children);
                    }
                }
                catch (Exception)
                {
                }
                finally
                {
                    if (!keep)
                        ComValues.Release(item);
                }
            }

            return null;
        }

        private static HMIFolderItems OpenRoot(HMISymbolLibrary library, List<object> held)
        {
            HMIFolderItems root = library.FolderItems;
            held.Add(root);
            return root;
        }

        private static HMISymbolLibrary FindProjectLibrary(Application application, out string error)
        {
            error = null;
            HMISymbolLibraries libraries = null;
            try
            {
                libraries = application.SymbolLibraries;
                int count = libraries.Count;
                for (int i = 1; i <= count; i++)
                {
                    HMISymbolLibrary library = null;
                    bool keep = false;
                    try
                    {
                        library = libraries[i];
                        if (IsProjectLibrary(ReadName(library)))
                        {
                            keep = true;
                            return library;
                        }
                    }
                    catch (Exception)
                    {
                    }
                    finally
                    {
                        if (!keep)
                            ComValues.Release(library);
                    }
                }
            }
            catch (Exception exception)
            {
                error = exception.Message;
                return null;
            }
            finally
            {
                ComValues.Release(libraries);
            }

            error = "Projektbibliothek wurde nicht gefunden.";
            return null;
        }

        private static Document FindDocument(Application application, string pictureName, string picturePath)
        {
            Documents documents = null;
            try
            {
                documents = application.Documents;
                int count = documents.Count;
                Document nameMatch = null;
                for (int i = 1; i <= count; i++)
                {
                    Document document = null;
                    bool keep = false;
                    try
                    {
                        document = documents[i];
                        string name = ReadDocumentName(document);
                        string path = ReadDocumentPath(document);
                        bool pathHit = !string.IsNullOrEmpty(picturePath)
                            && string.Equals(path, picturePath, StringComparison.OrdinalIgnoreCase);
                        bool nameHit = !string.IsNullOrEmpty(pictureName)
                            && string.Equals(name, pictureName, StringComparison.OrdinalIgnoreCase);
                        if (pathHit)
                        {
                            ComValues.Release(nameMatch);
                            keep = true;
                            return document;
                        }

                        if (nameHit && nameMatch == null)
                        {
                            nameMatch = document;
                            keep = true;
                        }
                    }
                    catch (Exception)
                    {
                    }
                    finally
                    {
                        if (!keep)
                            ComValues.Release(document);
                    }
                }

                return nameMatch;
            }
            finally
            {
                ComValues.Release(documents);
            }
        }

        private static HMIObject FindObject(Document document, string objectName)
        {
            HMIObjects objects = null;
            try
            {
                objects = document.HMIObjects;
                int count = objects.Count;
                for (int i = 1; i <= count; i++)
                {
                    HMIObject obj = null;
                    bool keep = false;
                    try
                    {
                        obj = objects[i];
                        if (string.Equals(ComValues.ObjectName(obj), objectName, StringComparison.Ordinal))
                        {
                            keep = true;
                            return obj;
                        }
                    }
                    catch (Exception)
                    {
                    }
                    finally
                    {
                        if (!keep)
                            ComValues.Release(obj);
                    }
                }
            }
            finally
            {
                ComValues.Release(objects);
            }

            return null;
        }

        private static string ReadProperty(HMIObject obj, string name)
        {
            HMIProperties properties = null;
            try
            {
                properties = obj.Properties;
                int count = properties.Count;
                for (int i = 1; i <= count; i++)
                {
                    HMIProperty property = null;
                    try
                    {
                        property = properties[i];
                        if (!string.Equals(property.Name, name, StringComparison.OrdinalIgnoreCase))
                            continue;
                        return ComValues.Text(property.value).Trim();
                    }
                    catch (Exception)
                    {
                    }
                    finally
                    {
                        ComValues.Release(property);
                    }
                }
            }
            catch (Exception)
            {
            }
            finally
            {
                ComValues.Release(properties);
            }

            return string.Empty;
        }

        private static string ReadDocumentName(Document document)
        {
            try
            {
                return document.Name ?? string.Empty;
            }
            catch (Exception)
            {
                return string.Empty;
            }
        }

        private static string ReadDocumentPath(Document document)
        {
            try
            {
                return document.Path ?? string.Empty;
            }
            catch (Exception)
            {
                return string.Empty;
            }
        }

        private static string ReadName(HMISymbolLibrary library)
        {
            try
            {
                return library.Name ?? string.Empty;
            }
            catch (Exception)
            {
                return string.Empty;
            }
        }

        private static string ReadItemName(HMIFolderItem item)
        {
            try
            {
                return item.Name ?? string.Empty;
            }
            catch (Exception)
            {
                return string.Empty;
            }
        }

        private static string ReadDisplayName(HMIFolderItem item)
        {
            try
            {
                return item.DisplayName ?? string.Empty;
            }
            catch (Exception)
            {
                return string.Empty;
            }
        }

        private static string FolderKey(HMIFolderItem item, int index)
        {
            try
            {
                if (!string.IsNullOrEmpty(item.PathName))
                    return item.PathName;
            }
            catch (Exception)
            {
            }

            string name = ReadItemName(item);
            if (!string.IsNullOrEmpty(name))
                return name;
            return index.ToString();
        }

        private static void AddName(HashSet<string> names, string value)
        {
            if (!string.IsNullOrEmpty(value))
                names.Add(value.Trim());
        }

        private static bool SameName(string left, string right)
        {
            if (string.IsNullOrEmpty(left) || string.IsNullOrEmpty(right))
                return false;
            return string.Equals(left.Trim(), right.Trim(), StringComparison.OrdinalIgnoreCase);
        }

        private static bool IsProjectLibrary(string libraryName)
        {
            if (string.IsNullOrEmpty(libraryName))
                return false;
            return libraryName.IndexOf("Projekt", StringComparison.OrdinalIgnoreCase) >= 0
                || libraryName.IndexOf("Project", StringComparison.OrdinalIgnoreCase) >= 0;
        }

        private static int CompareRows(TemplateRow left, TemplateRow right)
        {
            return string.Compare(left.TemplateName, right.TemplateName, StringComparison.OrdinalIgnoreCase);
        }
    }
}
