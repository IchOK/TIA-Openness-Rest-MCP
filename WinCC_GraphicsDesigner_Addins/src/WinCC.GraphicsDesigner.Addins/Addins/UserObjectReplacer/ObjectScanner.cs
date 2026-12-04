using System;
using System.Collections.Generic;
using GRAFEXELib;
using WinCC.GraphicsDesigner.Addins.Host;

namespace WinCC.GraphicsDesigner.Addins.UserObjectReplacer
{
    internal static class ObjectScanner
    {
        public static List<PictureRow> ListPictures(GraphicsSession session, List<string> warnings)
        {
            List<PictureRow> pictures = new List<PictureRow>();
            Application application = session.Application;
            int documentCount;
            try
            {
                documentCount = application.Documents.Count;
            }
            catch (Exception exception)
            {
                warnings.Add(exception.Message);
                return pictures;
            }

            for (int documentIndex = 1; documentIndex <= documentCount; documentIndex++)
            {
                Document document;
                try
                {
                    document = application.Documents[documentIndex];
                }
                catch (Exception exception)
                {
                    warnings.Add("Bild " + documentIndex + ": " + exception.Message);
                    continue;
                }

                PictureRow picture = new PictureRow();
                try
                {
                    picture.PictureName = document.Name ?? string.Empty;
                }
                catch (Exception)
                {
                    picture.PictureName = string.Empty;
                }

                try
                {
                    picture.PicturePath = document.Path ?? string.Empty;
                }
                catch (Exception)
                {
                    picture.PicturePath = string.Empty;
                }

                if (IsPictureTemplate(picture.PictureName, picture.PicturePath))
                    continue;

                picture.Selected = true;
                pictures.Add(picture);
            }

            pictures.Sort(ComparePictures);
            return pictures;
        }

        public static List<UserObjectRow> Scan(GraphicsSession session, IList<PictureRow> pictures, List<string> warnings)
        {
            List<UserObjectRow> rows = new List<UserObjectRow>();
            List<PictureRow> selected = new List<PictureRow>();
            if (pictures != null)
            {
                for (int i = 0; i < pictures.Count; i++)
                {
                    if (pictures[i] != null && pictures[i].Selected)
                        selected.Add(pictures[i]);
                }
            }

            Application application = session.Application;
            int documentCount;
            try
            {
                documentCount = application.Documents.Count;
            }
            catch (Exception exception)
            {
                warnings.Add(exception.Message);
                return rows;
            }

            HashSet<string> seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            for (int documentIndex = 1; documentIndex <= documentCount; documentIndex++)
            {
                Document document;
                try
                {
                    document = application.Documents[documentIndex];
                }
                catch (Exception exception)
                {
                    warnings.Add("Bild " + documentIndex + ": " + exception.Message);
                    continue;
                }

                string pictureName = string.Empty;
                string picturePath = string.Empty;
                try
                {
                    pictureName = document.Name ?? string.Empty;
                }
                catch (Exception)
                {
                    pictureName = string.Empty;
                }

                try
                {
                    picturePath = document.Path ?? string.Empty;
                }
                catch (Exception)
                {
                    picturePath = string.Empty;
                }

                if (FindPicture(selected, pictureName, picturePath) == null)
                    continue;

                seen.Add(PictureKey(pictureName, picturePath));
                ScanDocument(document, rows, warnings);
            }

            for (int i = 0; i < selected.Count; i++)
            {
                if (!seen.Contains(selected[i].Key))
                    warnings.Add("Bild " + selected[i].PictureName + " ist nicht mehr geöffnet.");
            }

            rows.Sort(CompareRows);
            return rows;
        }

        private static PictureRow FindPicture(List<PictureRow> pictures, string name, string path)
        {
            string key = PictureKey(name, path);
            for (int i = 0; i < pictures.Count; i++)
            {
                if (string.Equals(pictures[i].Key, key, StringComparison.OrdinalIgnoreCase))
                    return pictures[i];
            }

            return null;
        }

        private static bool IsPictureTemplate(string name, string path)
        {
            return HasExtension(name, ".pdt") || HasExtension(path, ".pdt");
        }

        private static bool HasExtension(string value, string extension)
        {
            if (string.IsNullOrEmpty(value))
                return false;
            return value.Trim().EndsWith(extension, StringComparison.OrdinalIgnoreCase);
        }

        private static string PictureKey(string name, string path)
        {
            return (name ?? string.Empty) + "|" + (path ?? string.Empty);
        }

        private static int ComparePictures(PictureRow left, PictureRow right)
        {
            int name = string.Compare(left.PictureName, right.PictureName, StringComparison.OrdinalIgnoreCase);
            if (name != 0)
                return name;
            return string.Compare(left.PicturePath, right.PicturePath, StringComparison.OrdinalIgnoreCase);
        }

        private static void ScanDocument(Document document, List<UserObjectRow> rows, List<string> warnings)
        {
            string pictureName = string.Empty;
            string picturePath = string.Empty;
            try
            {
                pictureName = document.Name ?? string.Empty;
            }
            catch (Exception)
            {
                pictureName = string.Empty;
            }

            try
            {
                picturePath = document.Path ?? string.Empty;
            }
            catch (Exception)
            {
                picturePath = string.Empty;
            }

            int objectCount;
            try
            {
                objectCount = document.HMIObjects.Count;
            }
            catch (Exception exception)
            {
                warnings.Add("Bild " + pictureName + ": " + exception.Message);
                return;
            }

            for (int objectIndex = 1; objectIndex <= objectCount; objectIndex++)
            {
                try
                {
                    HMIObject obj = document.HMIObjects[objectIndex];
                    if (!ComValues.IsCustomizedObject(obj))
                        continue;

                    UserObjectRow row = new UserObjectRow();
                    row.PictureName = pictureName;
                    row.PicturePath = picturePath;
                    row.ObjectName = ComValues.ObjectName(obj);
                    row.TypeName = obj.Type ?? string.Empty;
                    bool hasTopCtrlType;
                    row.TopCtrlType = ComValues.PropertyText(obj, "TopCtrlType", out hasTopCtrlType);
                    row.Width = ComValues.Pixels(obj.Width.value);
                    row.Height = ComValues.Pixels(obj.Height.value);
                    ComValues.CollectPropertyNames(obj, row.PropertyNames);
                    rows.Add(row);
                }
                catch (Exception exception)
                {
                    warnings.Add("Bild " + pictureName + ", Objekt " + objectIndex + ": " + exception.Message);
                }
            }
        }

        private static int CompareRows(UserObjectRow left, UserObjectRow right)
        {
            int picture = string.Compare(left.PictureName, right.PictureName, StringComparison.OrdinalIgnoreCase);
            if (picture != 0)
                return picture;
            return string.Compare(left.ObjectName, right.ObjectName, StringComparison.OrdinalIgnoreCase);
        }
    }
}
