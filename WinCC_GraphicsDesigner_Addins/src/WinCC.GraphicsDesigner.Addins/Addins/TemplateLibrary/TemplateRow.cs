namespace WinCC.GraphicsDesigner.Addins.TemplateLibrary
{
    internal sealed class TemplateRow
    {
        public bool Selected { get; set; }

        public string TemplateName { get; set; }

        public string PictureName { get; set; }

        public string PicturePath { get; set; }

        public string ObjectName { get; set; }

        public bool AlreadyExists { get; set; }

        public string Status
        {
            get { return AlreadyExists ? "bereits vorhanden" : "neu"; }
        }

        public bool PreferTemplatePicture { get; set; }
    }
}
