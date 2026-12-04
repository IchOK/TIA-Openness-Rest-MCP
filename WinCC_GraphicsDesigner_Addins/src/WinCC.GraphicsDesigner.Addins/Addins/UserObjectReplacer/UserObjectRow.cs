using System.Collections.Generic;

namespace WinCC.GraphicsDesigner.Addins.UserObjectReplacer
{
    public sealed class UserObjectRow
    {
        private readonly HashSet<string> _propertyNames = new HashSet<string>(System.StringComparer.OrdinalIgnoreCase);

        public bool Selected { get; set; }

        public string PictureName { get; set; }

        public string PicturePath { get; set; }

        public string ObjectName { get; set; }

        public string TypeName { get; set; }

        public string TopCtrlType { get; set; }

        private string _libraryChoice = string.Empty;

        public string LibraryChoice
        {
            get { return _libraryChoice ?? string.Empty; }
            set { _libraryChoice = value ?? string.Empty; }
        }

        public int Width { get; set; }

        public int Height { get; set; }

        public HashSet<string> PropertyNames
        {
            get { return _propertyNames; }
        }
    }

    internal sealed class PictureRow
    {
        public bool Selected { get; set; }

        public string PictureName { get; set; }

        public string PicturePath { get; set; }

        public string Key
        {
            get { return (PictureName ?? string.Empty) + "|" + (PicturePath ?? string.Empty); }
        }
    }
}
