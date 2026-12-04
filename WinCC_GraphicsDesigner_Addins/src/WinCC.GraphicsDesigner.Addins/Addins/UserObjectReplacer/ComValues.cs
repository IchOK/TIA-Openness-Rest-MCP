using System;
using System.Collections.Generic;
using System.Globalization;
using System.Runtime.InteropServices;
using GRAFEXELib;

namespace WinCC.GraphicsDesigner.Addins.UserObjectReplacer
{
    internal static class ComValues
    {
        public static void Release(object com)
        {
            if (com == null)
                return;

            try
            {
                if (Marshal.IsComObject(com))
                    Marshal.ReleaseComObject(com);
            }
            catch (Exception)
            {
            }
        }

        public static string ObjectName(HMIObject obj)
        {
            HMIProperty property = null;
            try
            {
                property = obj.ObjectName;
                return Text(property.value);
            }
            finally
            {
                Release(property);
            }
        }

        public static string Text(object value)
        {
            if (value == null || value is DBNull)
                return string.Empty;
            return Convert.ToString(value) ?? string.Empty;
        }

        public static int Pixels(object value)
        {
            if (value == null || value is DBNull)
                return 0;

            string text = value as string;
            if (text != null)
            {
                double parsed;
                text = text.Trim();
                if (double.TryParse(text, NumberStyles.Float, CultureInfo.CurrentCulture, out parsed)
                    || double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out parsed))
                {
                    return Round(parsed);
                }

                return 0;
            }

            return Round(Convert.ToDouble(value, CultureInfo.InvariantCulture));
        }

        public static bool IsCustomizedObject(HMIObject obj)
        {
            object children = null;
            try
            {
                dynamic late = obj;
                children = late.HMIUdoObjects;
                return children != null;
            }
            catch (Exception)
            {
                return false;
            }
            finally
            {
                Release(children);
            }
        }

        public static string PropertyText(HMIObject obj, string name, out bool found)
        {
            found = false;
            int count;
            try
            {
                count = obj.Properties.Count;
            }
            catch (Exception)
            {
                return string.Empty;
            }

            for (int i = 1; i <= count; i++)
            {
                HMIProperty property = null;
                try
                {
                    property = obj.Properties[i];
                    if (!string.Equals(property.Name, name, StringComparison.OrdinalIgnoreCase))
                        continue;
                    found = true;
                    return Text(property.value).Trim();
                }
                catch (Exception)
                {
                }
                finally
                {
                    Release(property);
                }
            }

            return string.Empty;
        }

        public static void CollectPropertyNames(HMIObject obj, HashSet<string> names)
        {
            int count;
            try
            {
                count = obj.Properties.Count;
            }
            catch (Exception)
            {
                return;
            }

            for (int i = 1; i <= count; i++)
            {
                HMIProperty property = null;
                try
                {
                    property = obj.Properties[i];
                    if (!string.IsNullOrEmpty(property.Name))
                        names.Add(property.Name);
                }
                catch (Exception)
                {
                }
                finally
                {
                    Release(property);
                }
            }
        }

        private static int Round(double value)
        {
            return (int)Math.Round(value, MidpointRounding.AwayFromZero);
        }
    }
}
