using System;
using System.Runtime.InteropServices;
using System.Text;
using GRAFEXELib;

namespace WinCC.GraphicsDesigner.Addins.Host
{
    internal sealed class MenuInstallResult
    {
        public MenuInstallResult(bool menuCreated, bool macroCreated, string macroSource, string details)
        {
            MenuCreated = menuCreated;
            MacroCreated = macroCreated;
            MacroSource = macroSource ?? string.Empty;
            Details = details ?? string.Empty;
        }

        public bool MenuCreated { get; private set; }

        public bool MacroCreated { get; private set; }

        public string MacroSource { get; private set; }

        public string Details { get; private set; }
    }

    internal static class MenuInstaller
    {
        public const string MenuKey = "AddinCollection";
        public const string ItemKey = "ReplaceUserObjects";
        public const string TemplateItemKey = "CopyTemplatesToLibrary";
        public const string MacroName = "Addin_UserObjectReplacer";
        private const string ModuleName = "WinCCGraphicsAddins";

        public static MenuInstallResult Install(Application application)
        {
            string exePath = System.Windows.Forms.Application.ExecutablePath;
            string macro = MacroSource(exePath);
            StringBuilder details = new StringBuilder();
            bool menuCreated = false;
            bool macroCreated = false;

            try
            {
                EnsureMenu(application);
                menuCreated = true;
            }
            catch (Exception exception)
            {
                details.AppendLine("Menü: " + exception.Message);
            }

            try
            {
                EnsureMacro(application, macro);
                macroCreated = true;
            }
            catch (Exception exception)
            {
                details.AppendLine("VBA: " + exception.Message);
                details.AppendLine("Das Makro kann im VBA-Editor (Alt+F11) in ein Standardmodul eingefügt werden.");
            }

            return new MenuInstallResult(menuCreated, macroCreated, macro, details.ToString().Trim());
        }

        public static string MacroSource(string exePath)
        {
            string cmd = (exePath ?? string.Empty).Replace("\"", "\"\"");
            return
                "Option Explicit\r\n" +
                "\r\n" +
                "Public Sub " + MacroName + "()\r\n" +
                "    Dim cmd As String\r\n" +
                "    cmd = \"" + cmd + "\"\r\n" +
                "    Shell \"\"\"\" & cmd & \"\"\" --addin UserObjectReplacer\", vbNormalFocus\r\n" +
                "End Sub\r\n";
        }

        private static void EnsureMenu(Application application)
        {
            HMIMenus menus = null;
            HMIMenu menu = null;
            try
            {
                menus = application.CustomMenus;
                menu = FindMenu(menus, MenuKey, "Add-Ins");
                if (menu == null)
                    menu = InsertMenu(menus, MenuKey, "Add-Ins");

                menu.Label = "Add-Ins";
                menu.Visible = true;
                menu.Enabled = true;

                EnsureItem(menu, ItemKey, "Anwenderobjekte ersetzen");
                EnsureItem(menu, TemplateItemKey, "Vorlagen in Projektbibliothek");
                RemoveItem(menu, "TestWindow", "Testfenster");
                RemoveItem(menu, "ListUserObjectProperties", "Eigenschaften auflisten");
                RemoveItem(menu, "SearchPicture", "Bild durchsuchen");
            }
            finally
            {
                ReleaseCom(menu);
                ReleaseCom(menus);
            }
        }

        private static void RemoveItem(HMIMenu menu, string key, string label)
        {
            HMIMenuItems items = null;
            HMIMenuItem item = null;
            try
            {
                items = menu.MenuItems;
                item = FindItem(items, key, label);
                if (item == null)
                    return;

                try
                {
                    ((IHMIMenuItem)item).Delete();
                }
                catch (Exception)
                {
                    try
                    {
                        item.Visible = false;
                        item.Enabled = false;
                    }
                    catch (Exception)
                    {
                    }
                }
            }
            finally
            {
                ReleaseCom(item);
                ReleaseCom(items);
            }
        }

        private static void EnsureItem(HMIMenu menu, string key, string label)
        {
            HMIMenuItems items = null;
            HMIMenuItem item = null;
            try
            {
                items = menu.MenuItems;
                item = FindItem(items, key, label);
                if (item == null)
                    item = InsertMenuItem(items, key, label);

                item.Label = label;
                item.Visible = true;
                item.Enabled = true;
            }
            finally
            {
                ReleaseCom(item);
                ReleaseCom(items);
            }
        }

        public static void EnsureDesignerMenu(Application application)
        {
            EnsureMenu(application);
        }

        private static HMIMenu InsertMenu(HMIMenus menus, string key, string label)
        {
            int count = SafeCount(menus);
            return InsertFirst(count, delegate(int position) { return menus.InsertMenu(position, key, label); });
        }

        private static HMIMenuItem InsertMenuItem(HMIMenuItems items, string key, string label)
        {
            int count = SafeCount(items);
            return InsertFirst(count, delegate(int position) { return items.InsertMenuItem(position, key, label); });
        }

        private static T InsertFirst<T>(int count, Func<int, T> insert)
        {
            int[] positions = count <= 0 ? new int[] { 1, 0 } : new int[] { 1, count, 0 };
            Exception last = null;
            for (int i = 0; i < positions.Length; i++)
            {
                try
                {
                    return insert(positions[i]);
                }
                catch (Exception exception)
                {
                    last = exception;
                }
            }

            if (last != null)
                throw last;
            throw new InvalidOperationException("Menüeintrag konnte nicht angelegt werden.");
        }

        private static int SafeCount(object collection)
        {
            try
            {
                return (int)((dynamic)collection).Count;
            }
            catch (Exception)
            {
                return 0;
            }
        }

        private static HMIMenu FindMenu(HMIMenus menus, string key, string label)
        {
            int count = SafeCount(menus);
            for (int i = 1; i <= count; i++)
            {
                HMIMenu menu;
                try
                {
                    menu = menus[i];
                }
                catch (Exception)
                {
                    break;
                }

                if (SameKey(menu.Key, key) || SameText(menu.Label, label))
                    return menu;

                ReleaseCom(menu);
            }

            return null;
        }

        private static HMIMenuItem FindItem(HMIMenuItems items, string key, string label)
        {
            int count = SafeCount(items);
            for (int i = 1; i <= count; i++)
            {
                HMIMenuItem item;
                try
                {
                    item = items[i];
                }
                catch (Exception)
                {
                    break;
                }

                if (SameKey(item.Key, key) || SameText(item.Label, label))
                    return item;

                ReleaseCom(item);
            }

            return null;
        }

        private static void ReleaseCom(object com)
        {
            if (com == null || !Marshal.IsComObject(com))
                return;

            try
            {
                Marshal.ReleaseComObject(com);
            }
            catch (Exception)
            {
            }
        }

        private static bool SameKey(object key, string expected)
        {
            return string.Equals(Convert.ToString(key), expected, StringComparison.Ordinal);
        }

        private static bool SameText(string value, string expected)
        {
            return string.Equals(value ?? string.Empty, expected, StringComparison.OrdinalIgnoreCase);
        }

        private static void EnsureMacro(Application application, string macro)
        {
            dynamic vbe = application.VBE;
            if (vbe == null)
                throw new InvalidOperationException("Der VBA-Editor ist nicht erreichbar.");

            dynamic project = vbe.ActiveVBProject;
            if (project == null)
                throw new InvalidOperationException("Es ist kein VBA-Projekt geöffnet.");

            dynamic components = project.VBComponents;
            dynamic module = FindModule(components);
            if (module == null)
            {
                module = components.Add(1);
                module.Name = ModuleName;
            }

            dynamic code = module.CodeModule;
            int lines = 0;
            try
            {
                lines = (int)code.CountOfLines;
            }
            catch (Exception)
            {
                lines = 0;
            }

            if (lines > 0)
                code.DeleteLines(1, lines);
            code.AddFromString(macro);
        }

        private static dynamic FindModule(dynamic components)
        {
            int count = (int)components.Count;
            for (int i = 1; i <= count; i++)
            {
                dynamic component = components.Item(i);
                string name = (string)component.Name;
                if (string.Equals(name, ModuleName, StringComparison.Ordinal))
                    return component;
            }

            return null;
        }
    }
}
