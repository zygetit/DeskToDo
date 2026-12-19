using System.Linq;
using System;
using System.Drawing;
using System.Windows.Forms;

namespace DeskToDo
{
    internal sealed class RecentlyDeletedDialog : Form
    {
        private const int FileNameColumn = 1;
        private const int DeletedDateColumn = 2;
        private readonly EntryService service;
        private readonly DataGridView grid;
        private readonly Button open;
        private readonly Button restore;
        private readonly Button purge;

        private int SelectedIndex
        {
            get { return grid.SelectedRows.Count == 1 ? grid.SelectedRows[0].Index : -1; }
        }

        public RecentlyDeletedDialog(EntryService service, Font font, bool allowMultiSelect = false)
        {
            this.service = service;
            Text = "最近删除";
            Font = font;
            AutoScaleMode = AutoScaleMode.Font;
            StartPosition = FormStartPosition.Manual;
            ShowInTaskbar = false;
            MinimizeBox = false;
            ClientSize = new Size(540, 360);
            MinimumSize = new Size(410, 240);

            var layout = new TableLayoutPanel
            {
                Dock = DockStyle.Fill, Padding = new Padding(12), ColumnCount = 1, RowCount = 2
            };
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            Controls.Add(layout);

            grid = new DataGridView
            {
                Dock = DockStyle.Fill, ReadOnly = true, MultiSelect = allowMultiSelect && service.CanMultiSelect, RowHeadersVisible = false,
                AllowUserToAddRows = false, AllowUserToDeleteRows = false, AllowUserToResizeRows = false,
                SelectionMode = DataGridViewSelectionMode.FullRowSelect, BackgroundColor = Color.White,
                ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.DisableResizing,
                AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill, AccessibleName = "最近删除记录"
            };
            grid.EnableHeadersVisualStyles = false;
            grid.ColumnHeadersDefaultCellStyle.BackColor = Color.FromArgb(232, 239, 246);
            grid.ColumnHeadersDefaultCellStyle.SelectionBackColor = grid.ColumnHeadersDefaultCellStyle.BackColor;
            grid.ColumnHeadersDefaultCellStyle.SelectionForeColor = grid.ColumnHeadersDefaultCellStyle.ForeColor;
            grid.ColumnHeadersDefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleLeft;
            grid.ColumnHeadersDefaultCellStyle.Padding = new Padding(8, 5, 8, 5);
            grid.RowTemplate.Height = TextRenderer.MeasureText("最近删除", Font).Height + 12;
            grid.Columns.Add(ListControls.MakeRowNumberColumn());
            grid.Columns.Add(ListControls.MakeColumn("文件名", 65, 150));
            grid.Columns.Add(ListControls.MakeColumn("删除日期", 35, 110));
            grid.SelectionChanged += delegate { UpdateButtons(); };
            grid.CellDoubleClick += delegate(object sender, DataGridViewCellEventArgs e)
            {
                if (e.RowIndex >= 0 && e.ColumnIndex >= 0 && SelectedIndex == e.RowIndex)
                    OpenEntry(e.RowIndex);
            };
            layout.Controls.Add(grid, 0, 0);

            var toolbar = new FlowLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, WrapContents = false };
            open = ListControls.MakeButton("打开", delegate { OpenEntry(SelectedIndex); });
            restore = ListControls.MakeButton("还原", RestoreSelected);
            purge = ListControls.MakeButton("永久删除", ConfirmAndPurge);
            Button close = ListControls.MakeButton("关闭", Close);
            toolbar.Controls.AddRange(new Control[] { open, restore, purge, close });
            layout.Controls.Add(toolbar, 0, 1);
            CancelButton = close;
            RefreshRows();
            ActiveControl = close;
        }

        protected override void OnLoad(EventArgs e)
        {
            grid.ColumnHeadersHeight = Math.Max(grid.Columns[FileNameColumn].HeaderCell.PreferredSize.Height,
                grid.Columns[DeletedDateColumn].HeaderCell.PreferredSize.Height);
            Rectangle workArea = Screen.FromControl(Owner ?? this).WorkingArea;
            Rectangle anchor = Owner == null ? workArea : Owner.Bounds;
            int x = anchor.Left + (anchor.Width - Width) / 2;
            int y = anchor.Top + (anchor.Height - Height) / 2;
            Location = new Point(
                Math.Max(workArea.Left, Math.Min(x, workArea.Right - Width)),
                Math.Max(workArea.Top, Math.Min(y, workArea.Bottom - Height)));
            base.OnLoad(e);
        }

        protected override void OnShown(EventArgs e)
        {
            ClearRowSelection();
            base.OnShown(e);
        }

        private void RefreshRows()
        {
            grid.Rows.Clear();
            foreach (DeletedEntry item in service.Deleted)
            {
                string fileName = item.Entry.FileName;
                int row = grid.Rows.Add(grid.Rows.Count + 1, fileName, item.DeletedDate);
                grid.Rows[row].Tag = item.Entry.Id;
                grid.Rows[row].Cells[FileNameColumn].ToolTipText = fileName;
            }
            grid.Columns[ListControls.RowNumberColumn].Visible = grid.Rows.Count > 0;

            ClearRowSelection();
        }

        private void ClearRowSelection()
        {
            grid.CurrentCell = null;
            grid.ClearSelection();
            UpdateButtons();
        }

        private void UpdateButtons()
        {
            open.Enabled = restore.Enabled = SelectedIndex >= 0;
            purge.Enabled = grid.SelectedRows.Count > 0;
        }

        private void OpenEntry(int index)
        {
            if (index < 0)
                return;
            RunAction("无法打开快捷方式。", delegate
            {
                Guid id = (Guid)grid.Rows[index].Tag;
                service.OpenDeleted(id);
                RunAction("已发出打开请求，但无法保存文件名。", delegate
                {
                    service.RecordDeletedOpened(id);
                    string fileName = service.Deleted.First(x => x.Entry.Id == id).Entry.FileName;
                    grid.Rows[index].Cells[FileNameColumn].Value = fileName;
                    grid.Rows[index].Cells[FileNameColumn].ToolTipText = fileName;
                });
            });
        }

        private void RestoreSelected()
        {
            int index = SelectedIndex;
            if (index < 0)
                return;

            RunAction("无法还原条目。", delegate
            {
                if (service.Restore((Guid)grid.Rows[index].Tag))
                    RefreshRows();
                else
                    ListControls.ShowListFull(this);
            });
        }

        private void ConfirmAndPurge()
        {
            Guid[] ids = ListControls.GetDeletionSelection(grid, this);
            if (ids.Length == 0)
                return;

            string target = ids.Length == 1
                ? "“" + service.Deleted.First(x => x.Entry.Id == ids[0]).Entry.FileName + "”"
                : "选中的 " + ids.Length + " 条记录";
            string message = "将从最近删除中永久移除" + target + "。\n\n此操作无法撤销，源文件会保留。";
            DialogResult result = MessageBox.Show(this, message, "确认永久删除",
                MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2);
            if (result != DialogResult.Yes)
                return;

            RunAction("无法永久删除记录。", delegate
            {
                bool cleaned = service.PermanentlyRemove(ids);
                RefreshRows();
                if (!cleaned)
                    MessageBox.Show(this, "记录已移除，但应用保存的快捷方式未能清理。", Text,
                        MessageBoxButtons.OK, MessageBoxIcon.Warning);
            });
        }

        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            if (keyData == Keys.Delete)
            {
                ConfirmAndPurge();
                return true;
            }
            if (keyData == Keys.Enter && grid.ContainsFocus)
            {
                OpenEntry(SelectedIndex);
                return true;
            }
            return base.ProcessCmdKey(ref msg, keyData);
        }

        private void RunAction(string message, Action action)
        {
            try { action(); }
            catch (Exception error)
            {
                MessageBox.Show(this, message + "\n\n" + error.Message, Text,
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }
    }
}
