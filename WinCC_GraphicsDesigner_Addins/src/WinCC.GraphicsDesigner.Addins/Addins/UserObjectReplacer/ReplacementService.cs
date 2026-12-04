using System;
using System.Collections.Generic;
using System.Text;
using GRAFEXELib;
using WinCC.GraphicsDesigner.Addins.Host;

namespace WinCC.GraphicsDesigner.Addins.UserObjectReplacer
{
    internal sealed class ReplaceResult
    {
        public ReplaceResult(int replaced, int keptBecauseSize, int failed, string logPath)
        {
            Replaced = replaced;
            KeptBecauseSize = keptBecauseSize;
            Failed = failed;
            LogPath = logPath ?? string.Empty;
        }

        public int Replaced { get; private set; }

        public int KeptBecauseSize { get; private set; }

        public int Failed { get; private set; }

        public string LogPath { get; private set; }
    }

    internal static class ReplacementService
    {
        public static ReplaceResult Replace(
            GraphicsSession session,
            IList<UserObjectRow> rows,
            IList<LibraryChoice> choices,
            IList<int> languageIds,
            Action<string> progress,
            Func<UserObjectRow, int, int, int, int, bool> replaceDespiteSize)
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

            int replaced = 0;
            int kept = 0;
            int failed = 0;
            using (ReplaceLog log = ReplaceLog.Create(projectName))
            {
                log.Note("Sprachen: " + JoinLanguages(languageIds));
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

                try
                {
                    for (int i = 0; i < rows.Count; i++)
                    {
                        UserObjectRow row = rows[i];
                        if (progress != null)
                            progress("Ersetze " + (i + 1) + " von " + rows.Count + ": " + row.ObjectName);

                        try
                        {
                            ReplaceOne(application, choices, languageIds, row, log, replaceDespiteSize, ref replaced, ref kept, ref failed);
                        }
                        catch (Exception exception)
                        {
                            failed++;
                            log.Error(row, exception.Message);
                        }
                    }
                }
                finally
                {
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

                return new ReplaceResult(replaced, kept, failed, log.Path);
            }
        }

        private static string JoinLanguages(IList<int> languageIds)
        {
            if (languageIds == null || languageIds.Count == 0)
                return "aktuelle Datensprache";

            StringBuilder text = new StringBuilder();
            for (int i = 0; i < languageIds.Count; i++)
            {
                if (i > 0)
                    text.Append(", ");
                text.Append(languageIds[i]);
            }

            return text.ToString();
        }

        private static void ReplaceOne(
            Application application,
            IList<LibraryChoice> choices,
            IList<int> languageIds,
            UserObjectRow row,
            ReplaceLog log,
            Func<UserObjectRow, int, int, int, int, bool> replaceDespiteSize,
            ref int replaced,
            ref int kept,
            ref int failed)
        {
            Document document = null;
            HMIObject original = null;
            HMIObject created = null;
            try
            {
                document = FindDocument(application, row.PictureName, row.PicturePath);
                if (document == null)
                {
                    failed++;
                    log.Error(row, "Das Bild ist nicht mehr geöffnet.");
                    return;
                }

                original = FindObject(document, row.ObjectName);
                if (original == null)
                {
                    failed++;
                    log.Error(row, "Das Objekt ist nicht mehr im Bild.");
                    return;
                }

                if (!ComValues.IsCustomizedObject(original))
                {
                    failed++;
                    log.Error(row, "Das Objekt ist kein Anwenderobjekt.");
                    return;
                }

                if (string.IsNullOrEmpty(row.LibraryChoice))
                    return;

                LibraryHit hit = LibraryIndex.FindChoice(choices, row.LibraryChoice);
                if (hit == null)
                {
                    failed++;
                    log.Error(row, "Bibliothekselement \"" + row.LibraryChoice + "\" wurde in der Projektbibliothek nicht gefunden.");
                    return;
                }

                HashSet<string> namesBefore = SnapshotNames(document);
                try
                {
                    hit.Item.CopyToClipboard();
                }
                catch (Exception exception)
                {
                    failed++;
                    log.Error(row, "Zwischenablage: " + exception.Message);
                    return;
                }

                try
                {
                    document.PasteClipboard();
                }
                catch (Exception exception)
                {
                    failed++;
                    log.Error(row, "Einfügen: " + exception.Message);
                    return;
                }

                created = FindPasted(document, namesBefore);
                if (created == null)
                {
                    failed++;
                    log.Error(row, "Das eingefügte Bibliotheksobjekt wurde nicht erkannt. Bibliothek: " + hit.LibraryName);
                    return;
                }

                int originalWidth;
                int originalHeight;
                int libraryWidth;
                int libraryHeight;
                try
                {
                    originalWidth = ReadPixels(original, "Width");
                    originalHeight = ReadPixels(original, "Height");
                    libraryWidth = ReadPixels(created, "Width");
                    libraryHeight = ReadPixels(created, "Height");
                }
                catch (Exception exception)
                {
                    failed++;
                    log.Error(row, "Größe: " + exception.Message);
                    DiscardPasted(created, row, log);
                    return;
                }

                bool sameSize = originalWidth == libraryWidth && originalHeight == libraryHeight;
                if (!sameSize)
                {
                    bool replace = false;
                    try
                    {
                        if (replaceDespiteSize != null)
                            replace = replaceDespiteSize(row, originalWidth, originalHeight, libraryWidth, libraryHeight);
                    }
                    catch (Exception exception)
                    {
                        failed++;
                        log.Error(row, "Größenabfrage: " + exception.Message);
                        DiscardPasted(created, row, log);
                        return;
                    }

                    if (!replace)
                    {
                        try
                        {
                            created.Delete();
                        }
                        catch (Exception exception)
                        {
                            failed++;
                            log.Error(row, "Das eingefügte Bibliotheksobjekt konnte nicht entfernt werden: " + exception.Message);
                            return;
                        }

                        log.SizeMismatch(row, originalWidth, originalHeight, libraryWidth, libraryHeight, "nicht ersetzt");
                        kept++;
                        return;
                    }
                }

                List<string> warnings;
                try
                {
                    warnings = PropertyCopier.Copy(application, original, created, languageIds, !sameSize);
                }
                catch (Exception exception)
                {
                    failed++;
                    log.Error(row, "Eigenschaften: " + exception.Message);
                    return;
                }

                for (int i = 0; i < warnings.Count; i++)
                    log.Warn(row, warnings[i]);

                string originalName;
                try
                {
                    originalName = ComValues.ObjectName(original);
                }
                catch (Exception exception)
                {
                    failed++;
                    log.Error(row, "Objektname: " + exception.Message);
                    return;
                }

                if (string.IsNullOrEmpty(originalName))
                    originalName = row.ObjectName ?? string.Empty;

                try
                {
                    original.Delete();
                }
                catch (Exception exception)
                {
                    failed++;
                    log.Error(row, "Original konnte nicht gelöscht werden: " + exception.Message);
                    return;
                }

                try
                {
                    HMIProperty nameProperty = null;
                    try
                    {
                        nameProperty = created.ObjectName;
                        nameProperty.value = originalName;
                    }
                    finally
                    {
                        ComValues.Release(nameProperty);
                    }
                }
                catch (Exception exception)
                {
                    failed++;
                    log.Error(row, "Das Original wurde gelöscht, der Name konnte nicht übernommen werden: " + exception.Message);
                    return;
                }

                if (!sameSize)
                    log.SizeMismatch(row, originalWidth, originalHeight, libraryWidth, libraryHeight, "ersetzt");
                replaced++;
            }
            finally
            {
                ComValues.Release(created);
                ComValues.Release(original);
                ComValues.Release(document);
            }
        }

        private static int ReadPixels(HMIObject obj, string propertyName)
        {
            HMIProperty property = null;
            try
            {
                property = string.Equals(propertyName, "Width", StringComparison.Ordinal) ? obj.Width : obj.Height;
                return ComValues.Pixels(property.value);
            }
            finally
            {
                ComValues.Release(property);
            }
        }

        private static void DiscardPasted(HMIObject created, UserObjectRow row, ReplaceLog log)
        {
            if (created == null)
                return;

            try
            {
                created.Delete();
            }
            catch (Exception exception)
            {
                log.Error(row, "Eingefügtes Objekt nach Fehler nicht entfernt: " + exception.Message);
            }
        }

        private static Document FindDocument(Application application, string name, string path)
        {
            Document nameMatch = null;
            Documents documents = null;
            try
            {
                documents = application.Documents;
                int count = documents.Count;
                for (int i = 1; i <= count; i++)
                {
                    Document document = null;
                    bool keep = false;
                    try
                    {
                        document = documents[i];
                        string documentName = document.Name ?? string.Empty;
                        if (!string.Equals(documentName, name, StringComparison.OrdinalIgnoreCase))
                            continue;

                        string documentPath = string.Empty;
                        try
                        {
                            documentPath = document.Path ?? string.Empty;
                        }
                        catch (Exception)
                        {
                            documentPath = string.Empty;
                        }

                        if (!string.IsNullOrEmpty(path) && string.Equals(documentPath, path, StringComparison.OrdinalIgnoreCase))
                        {
                            ComValues.Release(nameMatch);
                            nameMatch = null;
                            keep = true;
                            return document;
                        }

                        if (nameMatch == null)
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
            }
            finally
            {
                ComValues.Release(documents);
            }

            return nameMatch;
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
                        if (!string.Equals(ComValues.ObjectName(obj), objectName, StringComparison.Ordinal))
                            continue;
                        keep = true;
                        return obj;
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

        private static HashSet<string> SnapshotNames(Document document)
        {
            HashSet<string> names = new HashSet<string>(StringComparer.Ordinal);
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
                        names.Add(ComValues.ObjectName(obj));
                    }
                    catch (Exception)
                    {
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

            return names;
        }

        private static HMIObject FindPasted(Document document, HashSet<string> namesBefore)
        {
            HMISelectedObjects selection = null;
            try
            {
                selection = document.Selection;
                if (selection.Count >= 1)
                {
                    HMIObject selected = null;
                    try
                    {
                        selected = selection[1];
                        if (!namesBefore.Contains(ComValues.ObjectName(selected)))
                        {
                            HMIObject found = selected;
                            selected = null;
                            return found;
                        }
                    }
                    catch (Exception)
                    {
                    }
                    finally
                    {
                        ComValues.Release(selected);
                    }
                }
            }
            catch (Exception)
            {
            }
            finally
            {
                ComValues.Release(selection);
            }

            HMIObject lastNew = null;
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
                        if (namesBefore.Contains(ComValues.ObjectName(obj)))
                            continue;
                        ComValues.Release(lastNew);
                        lastNew = obj;
                        keep = true;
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

            return lastNew;
        }

        private static string MakeUnique(Document document, string baseName)
        {
            HashSet<string> names = SnapshotNames(document);
            if (!names.Contains(baseName))
                return baseName;

            for (int i = 2; i < 10000; i++)
            {
                string candidate = baseName + i;
                if (!names.Contains(candidate))
                    return candidate;
            }

            return baseName + DateTime.Now.ToString("HHmmss");
        }
    }
}
