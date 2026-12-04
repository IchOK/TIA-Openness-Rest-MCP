using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using GRAFEXELib;

namespace WinCC.GraphicsDesigner.Addins.UserObjectReplacer
{
    internal sealed class LibraryHit
    {
        public LibraryHit(string libraryName, HMIFolderItem item)
        {
            LibraryName = libraryName ?? string.Empty;
            Item = item;
        }

        public string LibraryName { get; private set; }

        public HMIFolderItem Item { get; private set; }

        public void Release()
        {
            HMIFolderItem item = Item;
            Item = null;
            if (item == null || !Marshal.IsComObject(item))
                return;
            try
            {
                Marshal.FinalReleaseComObject(item);
            }
            catch (Exception)
            {
            }
        }
    }

    internal sealed class LibraryChoice
    {
        public string Label { get; set; }

        public string Name { get; set; }

        public string DisplayName { get; set; }

        public LibraryHit Hit { get; set; }
    }

    internal static class LibraryIndex
    {
        public static void Release(IList<LibraryChoice> choices)
        {
            if (choices == null)
                return;

            for (int i = 0; i < choices.Count; i++)
            {
                LibraryChoice choice = choices[i];
                if (choice == null || choice.Hit == null)
                    continue;
                choice.Hit.Release();
                choice.Hit = null;
            }

            choices.Clear();
        }

        public static List<LibraryChoice> ListProjectItems(Application application)
        {
            List<LibraryChoice> choices = new List<LibraryChoice>();
            HashSet<string> labels = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            int libraryCount;
            try
            {
                libraryCount = application.SymbolLibraries.Count;
            }
            catch (Exception)
            {
                return choices;
            }

            for (int libraryIndex = 1; libraryIndex <= libraryCount; libraryIndex++)
            {
                HMISymbolLibrary library;
                try
                {
                    library = application.SymbolLibraries[libraryIndex];
                }
                catch (Exception)
                {
                    continue;
                }

                string libraryName = ReadLibraryName(library);
                if (!IsProjectLibrary(libraryName))
                    continue;

                try
                {
                    CollectItems(
                        library.FolderItems,
                        libraryName,
                        choices,
                        labels,
                        new HashSet<string>(StringComparer.OrdinalIgnoreCase));
                }
                catch (Exception)
                {
                }
            }

            choices.Sort(CompareChoices);
            return choices;
        }

        public static LibraryChoice Match(IList<LibraryChoice> choices, string value)
        {
            if (choices == null || string.IsNullOrEmpty(value))
                return null;

            string trimmed = value.Trim();
            if (trimmed.Length == 0)
                return null;

            LibraryChoice loose = null;
            for (int i = 0; i < choices.Count; i++)
            {
                LibraryChoice choice = choices[i];
                if (Exact(choice, trimmed))
                    return choice;
                if (loose == null && Loose(choice, trimmed))
                    loose = choice;
            }

            return loose;
        }

        public static LibraryHit FindChoice(IList<LibraryChoice> choices, string label)
        {
            if (choices == null || string.IsNullOrEmpty(label))
                return null;

            for (int i = 0; i < choices.Count; i++)
            {
                if (string.Equals(choices[i].Label, label, StringComparison.Ordinal))
                    return choices[i].Hit;
            }

            return null;
        }

        public static LibraryHit Find(Application application, string typeName)
        {
            if (string.IsNullOrEmpty(typeName))
                return null;

            List<LibraryHit> hits = new List<LibraryHit>();
            int libraryCount = application.SymbolLibraries.Count;
            for (int libraryIndex = 1; libraryIndex <= libraryCount; libraryIndex++)
            {
                HMISymbolLibrary library;
                try
                {
                    library = application.SymbolLibraries[libraryIndex];
                }
                catch (Exception)
                {
                    continue;
                }

                string libraryName = string.Empty;
                try
                {
                    libraryName = library.Name ?? string.Empty;
                }
                catch (Exception)
                {
                    libraryName = string.Empty;
                }

                try
                {
                    Walk(library.FolderItems, libraryName, typeName, hits, new HashSet<string>(StringComparer.OrdinalIgnoreCase));
                }
                catch (Exception)
                {
                }
            }

            if (hits.Count == 0)
                return null;

            for (int i = 0; i < hits.Count; i++)
            {
                if (hits[i].LibraryName.IndexOf("Projekt", StringComparison.OrdinalIgnoreCase) >= 0)
                    return hits[i];
            }

            return hits[0];
        }

        private static void Walk(
            HMIFolderItems items,
            string libraryName,
            string typeName,
            List<LibraryHit> hits,
            HashSet<string> seen)
        {
            if (items == null)
                return;

            int count = items.Count;
            for (int i = 1; i <= count; i++)
            {
                HMIFolderItem item;
                try
                {
                    item = items[i];
                }
                catch (Exception)
                {
                    continue;
                }

                if (item.Type == HMIFolderItemType.hmiFolderItemTypeFolder)
                {
                    string path = FolderKey(libraryName, item);
                    if (seen.Add(path))
                    {
                        try
                        {
                            Walk(item.Folder, libraryName, typeName, hits, seen);
                        }
                        catch (Exception)
                        {
                        }
                    }
                }
                else if (item.Type == HMIFolderItemType.hmiFolderItemTypeItem)
                {
                    if (NameEquals(item, typeName))
                        hits.Add(new LibraryHit(libraryName, item));
                }
            }
        }

        private static void CollectItems(
            HMIFolderItems items,
            string libraryName,
            List<LibraryChoice> choices,
            HashSet<string> labels,
            HashSet<string> seen)
        {
            if (items == null)
                return;

            int count = items.Count;
            for (int i = 1; i <= count; i++)
            {
                HMIFolderItem item;
                try
                {
                    item = items[i];
                }
                catch (Exception)
                {
                    continue;
                }

                if (item.Type == HMIFolderItemType.hmiFolderItemTypeFolder)
                {
                    string path = FolderKey(libraryName, item);
                    if (seen.Add(path))
                    {
                        try
                        {
                            CollectItems(item.Folder, libraryName, choices, labels, seen);
                        }
                        catch (Exception)
                        {
                        }
                    }
                }
                else if (item.Type == HMIFolderItemType.hmiFolderItemTypeItem)
                {
                    AddChoice(libraryName, item, choices, labels);
                }
            }
        }

        private static void AddChoice(
            string libraryName,
            HMIFolderItem item,
            List<LibraryChoice> choices,
            HashSet<string> labels)
        {
            string name = ReadItemName(item);
            string displayName = ReadDisplayName(item);
            string label = string.IsNullOrEmpty(displayName) ? name : displayName;
            if (string.IsNullOrEmpty(label))
                return;

            if (!labels.Add(label))
            {
                string path = string.Empty;
                try
                {
                    path = item.PathName ?? string.Empty;
                }
                catch (Exception)
                {
                    path = string.Empty;
                }

                string unique = string.IsNullOrEmpty(path) ? label + " (" + libraryName + ")" : label + " (" + path + ")";
                int suffix = 2;
                while (!labels.Add(unique))
                {
                    unique = label + " (" + suffix + ")";
                    suffix++;
                }

                label = unique;
            }

            LibraryChoice choice = new LibraryChoice();
            choice.Label = label;
            choice.Name = name;
            choice.DisplayName = displayName;
            choice.Hit = new LibraryHit(libraryName, item);
            choices.Add(choice);
        }

        private static bool Exact(LibraryChoice choice, string value)
        {
            return string.Equals(choice.Name, value, StringComparison.Ordinal)
                || string.Equals(choice.DisplayName, value, StringComparison.Ordinal)
                || string.Equals(choice.Label, value, StringComparison.Ordinal);
        }

        private static bool Loose(LibraryChoice choice, string value)
        {
            return string.Equals(choice.Name, value, StringComparison.OrdinalIgnoreCase)
                || string.Equals(choice.DisplayName, value, StringComparison.OrdinalIgnoreCase)
                || string.Equals(choice.Label, value, StringComparison.OrdinalIgnoreCase);
        }

        private static int CompareChoices(LibraryChoice left, LibraryChoice right)
        {
            return string.Compare(left.Label, right.Label, StringComparison.OrdinalIgnoreCase);
        }

        private static bool IsProjectLibrary(string libraryName)
        {
            if (string.IsNullOrEmpty(libraryName))
                return false;
            return libraryName.IndexOf("Projekt", StringComparison.OrdinalIgnoreCase) >= 0
                || libraryName.IndexOf("Project", StringComparison.OrdinalIgnoreCase) >= 0;
        }

        private static string ReadLibraryName(HMISymbolLibrary library)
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

        private static bool NameEquals(HMIFolderItem item, string typeName)
        {
            string name = string.Empty;
            string displayName = string.Empty;
            try
            {
                name = item.Name ?? string.Empty;
            }
            catch (Exception)
            {
                name = string.Empty;
            }

            try
            {
                displayName = item.DisplayName ?? string.Empty;
            }
            catch (Exception)
            {
                displayName = string.Empty;
            }

            return string.Equals(name, typeName, StringComparison.Ordinal)
                || string.Equals(displayName, typeName, StringComparison.Ordinal);
        }

        private static string FolderKey(string libraryName, HMIFolderItem item)
        {
            string path = string.Empty;
            try
            {
                path = item.PathName ?? string.Empty;
            }
            catch (Exception)
            {
                path = string.Empty;
            }

            if (string.IsNullOrEmpty(path))
            {
                try
                {
                    path = item.Name ?? string.Empty;
                }
                catch (Exception)
                {
                    path = string.Empty;
                }
            }

            return libraryName + "|" + path;
        }
    }
}
