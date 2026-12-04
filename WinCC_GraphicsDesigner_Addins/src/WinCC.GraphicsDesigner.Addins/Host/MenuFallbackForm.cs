using System.Drawing;
using System.Windows.Forms;

namespace WinCC.GraphicsDesigner.Addins.Host
{
    internal sealed class MenuFallbackForm : Form
    {
        public MenuFallbackForm(MenuInstallResult result)
        {
            Text = "Menü im Graphics Designer";
            StartPosition = FormStartPosition.CenterParent;
            Font = new Font("Segoe UI", 9f);
            ClientSize = new Size(720, 460);
            MinimizeBox = false;
            MaximizeBox = false;
            ShowInTaskbar = false;

            Label info = new Label();
            info.Dock = DockStyle.Top;
            info.Height = 96;
            info.Padding = new Padding(12);
            info.Text = BuildIntro(result);

            TextBox macro = new TextBox();
            macro.Dock = DockStyle.Fill;
            macro.Multiline = true;
            macro.ReadOnly = true;
            macro.ScrollBars = ScrollBars.Both;
            macro.WordWrap = false;
            macro.Font = new Font("Consolas", 9f);
            macro.Text = result.MacroSource;

            Button close = new Button();
            close.Text = "Schließen";
            close.DialogResult = DialogResult.OK;
            close.Anchor = AnchorStyles.Right;
            close.Width = 110;
            close.Height = 30;
            close.Location = new Point(12, 10);

            Panel bottom = new Panel();
            bottom.Dock = DockStyle.Bottom;
            bottom.Height = 52;
            bottom.Controls.Add(close);
            bottom.Resize += delegate
            {
                close.Left = bottom.ClientSize.Width - close.Width - 12;
            };
            close.Left = bottom.ClientSize.Width - close.Width - 12;

            AcceptButton = close;
            CancelButton = close;
            Controls.Add(macro);
            Controls.Add(bottom);
            Controls.Add(info);
        }

        private static string BuildIntro(MenuInstallResult result)
        {
            string status;
            if (result.MenuCreated)
                status = "Das Menü Add-Ins wurde angelegt. Das VBA-Makro konnte nicht geschrieben werden.";
            else if (result.MacroCreated)
                status = "Das VBA-Makro wurde geschrieben. Das Menü konnte nicht angelegt werden.";
            else
                status = "Menü und VBA-Makro konnten nicht automatisch angelegt werden.";

            if (string.IsNullOrEmpty(result.Details))
                return status + "\r\nMakro zum manuellen Einfügen:";
            return status + "\r\n" + result.Details + "\r\n\r\nMakro zum manuellen Einfügen:";
        }
    }
}
