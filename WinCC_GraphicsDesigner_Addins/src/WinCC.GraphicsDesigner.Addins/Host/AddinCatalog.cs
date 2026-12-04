using WinCC.GraphicsDesigner.Addins.TemplateLibrary;
using WinCC.GraphicsDesigner.Addins.UserObjectReplacer;

namespace WinCC.GraphicsDesigner.Addins.Host
{
    internal static class AddinCatalog
    {
        private static readonly IGraphicsAddin[] Addins = new IGraphicsAddin[]
        {
            new UserObjectReplacerAddin(),
            new TemplateLibraryAddin()
        };

        public static IGraphicsAddin[] All
        {
            get { return Addins; }
        }

        public static IGraphicsAddin Find(string id)
        {
            if (string.IsNullOrEmpty(id))
                return null;

            for (int i = 0; i < Addins.Length; i++)
            {
                if (string.Equals(Addins[i].Id, id, System.StringComparison.OrdinalIgnoreCase))
                    return Addins[i];
            }

            return null;
        }
    }
}
