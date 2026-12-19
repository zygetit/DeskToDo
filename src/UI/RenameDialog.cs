using System.Drawing;
using System.Windows.Forms;

namespace DeskToDo
{
    internal sealed class RenameDialog : Form
    {
        private readonly TextBox name;

        public string EntryName { get { return name.Text; } }

        public RenameDialog(string currentName, Font font)
        {
            Text = "重命名条目";
            Font = font;
            AutoScaleMode = AutoScaleMode.Font;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            StartPosition = FormStartPosition.CenterParent;
            ShowInTaskbar = false;
            MinimizeBox = false;
            MaximizeBox = false;
            ClientSize = new Size(370, 114);

            var layout = new TableLayoutPanel
            {
                Dock = DockStyle.Fill, Padding = new Padding(12), ColumnCount = 1, RowCount = 3
            };
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            Controls.Add(layout);

            layout.Controls.Add(new Label { Text = "显示名称", AutoSize = true }, 0, 0);
            name = new TextBox { Text = currentName, Dock = DockStyle.Top, AccessibleName = "显示名称" };
            layout.Controls.Add(name, 0, 1);

            var buttons = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.RightToLeft };
            var cancel = new Button { Text = "取消", DialogResult = DialogResult.Cancel, AutoSize = true };
            var save = new Button { Text = "保存", DialogResult = DialogResult.OK, AutoSize = true };
            buttons.Controls.AddRange(new Control[] { cancel, save });
            layout.Controls.Add(buttons, 0, 2);

            name.TextChanged += delegate { save.Enabled = !string.IsNullOrWhiteSpace(name.Text); };
            AcceptButton = save;
            CancelButton = cancel;
            ActiveControl = name;
            name.SelectAll();
        }
    }
}
