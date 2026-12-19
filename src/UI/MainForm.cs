using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace DeskToDo
{
    internal sealed class MainForm : Form
    {
        private const int NameColumn = 1;
        private const int SourcePathColumn = 3;
        private const int SetCueBanner = 0x1501;
        private static readonly Color Accent = Color.FromArgb(24, 88, 142);
        private static readonly Color Ink = Color.FromArgb(29, 43, 57);
        private static readonly Color Muted = Color.FromArgb(82, 101, 118);
        private static readonly Color Canvas = Color.FromArgb(244, 247, 250);

        private readonly EntryService service;
        private readonly DataGridView grid;
        private readonly TextBox searchBox;
        private readonly Label status;
        private readonly Button dismissStatus;
        private readonly Button open;
        private readonly Button rename;
        private readonly Button remove;
        private readonly Timer scrollTimer;

        private Rectangle dragBounds;
        private int pressedRow = -1;
        private Guid draggedId;
        private int dropIndex = -1;
        private int pendingExpiredCount;

        [DllImport("user32.dll", EntryPoint = "SendMessageW", CharSet = CharSet.Unicode)]
        private static extern IntPtr SendMessage(IntPtr handle, int message, IntPtr parameter, string text);

        private bool IsFiltering { get { return !string.IsNullOrWhiteSpace(searchBox.Text); } }

        private int SelectedIndex
        {
            get { return grid.SelectedRows.Count == 1 && grid.SelectedRows[0].Tag is Guid ? grid.SelectedRows[0].Index : -1; }
        }

        private Guid SelectedId
        {
            get { return SelectedIndex < 0 ? Guid.Empty : (Guid)grid.Rows[SelectedIndex].Tag; }
        }

        public MainForm(EntryService service)
        {
            this.service = service;
            Text = Program.DisplayName + (service.CanMultiSelect ? " · 批量管理预览" : "");
            StartPosition = FormStartPosition.CenterScreen;
            ClientSize = new Size(720, 470);
            MinimumSize = new Size(460, 300);
            Font = new Font("Microsoft YaHei UI", 9F);
            AutoScaleMode = AutoScaleMode.Font;
            BackColor = Canvas;
            ForeColor = Ink;

            var layout = new TableLayoutPanel
            {
                Dock = DockStyle.Fill, Padding = new Padding(18, 14, 18, 10),
                ColumnCount = 1, RowCount = 4
            };
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            Controls.Add(layout);

            var introduction = new Label
            {
                Text = "一款轻量级的桌面ToDoList小工具", AutoSize = true, Margin = new Padding(0, 0, 0, 8),
                Anchor = AnchorStyles.Left, TextAlign = ContentAlignment.MiddleLeft, ForeColor = Muted
            };
            layout.Controls.Add(introduction, 0, 0);

            var toolbar = new FlowLayoutPanel
            {
                WrapContents = false, Margin = Padding.Empty
            };
            open = ListControls.MakeButton("打开", OpenSelected);
            rename = ListControls.MakeButton("重命名", RenameSelected);
            remove = ListControls.MakeButton("删除条目", RemoveSelected);
            Button recent = ListControls.MakeButton("最近删除", ShowRecentlyDeleted);
            toolbar.Controls.AddRange(new Control[] { open, rename, remove, recent });
            if (service.CanMultiSelect)
            {
                var batch = new CheckBox
                {
                    Text = "批量管理", Appearance = Appearance.Button, TextAlign = ContentAlignment.MiddleCenter,
                    AutoSize = true, Margin = new Padding(0, 0, 6, 0),
                    AccessibleDescription = "开启或关闭两个列表的批量管理"
                };
                batch.CheckedChanged += delegate { SetBatchSelection(batch.Checked); };
                toolbar.Controls.Add(batch);
            }
            foreach (ButtonBase button in toolbar.Controls)
            {
                button.MinimumSize = new Size(0, 30);
                button.Padding = new Padding(4, 0, 4, 0);
                var actionButton = button as Button;
                if (actionButton != null)
                    actionButton.AutoSizeMode = AutoSizeMode.GrowAndShrink;
            }

            var toolbarHost = new Panel { Dock = DockStyle.Top, Height = 30, Margin = new Padding(0, 0, 0, 8) };
            searchBox = new TextBox { Dock = DockStyle.Fill, AccessibleName = "查找文件名" };
            searchBox.HandleCreated += delegate { SendMessage(searchBox.Handle, SetCueBanner, new IntPtr(1), "查找文件名"); };
            var clearSearch = new Button { Text = "×", AccessibleName = "清空搜索", Dock = DockStyle.Right, Width = 25, Visible = false };
            clearSearch.Click += delegate { searchBox.Clear(); searchBox.Focus(); };
            var searchBar = new Panel { MaximumSize = new Size(200, 0) };
            searchBar.Controls.Add(searchBox);
            searchBar.Controls.Add(clearSearch);
            toolbarHost.Controls.Add(toolbar);
            toolbarHost.Controls.Add(searchBar);
            toolbarHost.Layout += delegate
            {
                Size buttons = toolbar.GetPreferredSize(Size.Empty);
                toolbar.SetBounds(0, 0, buttons.Width, toolbarHost.ClientSize.Height);
                int available = Math.Max(0, toolbarHost.ClientSize.Width - buttons.Width);
                int width = Math.Min(searchBar.MaximumSize.Width, available);
                int textHeight = searchBox.PreferredHeight;
                searchBar.SetBounds(toolbarHost.ClientSize.Width - width, Math.Max(0, (toolbarHost.ClientSize.Height - textHeight) / 2), width, textHeight);
                int oneCharacter = TextRenderer.MeasureText("查", searchBox.Font, Size.Empty, TextFormatFlags.NoPadding).Width + 6;
                clearSearch.Visible = searchBox.TextLength > 0 && width >= oneCharacter + clearSearch.Width;
            };
            layout.Controls.Add(toolbarHost, 0, 1);

            grid = new DataGridView
            {
                Dock = DockStyle.Fill, Margin = Padding.Empty, ReadOnly = true, MultiSelect = false,
                AllowUserToAddRows = false, AllowUserToDeleteRows = false, AllowUserToOrderColumns = false,
                AllowUserToResizeRows = false, RowHeadersVisible = false, BackgroundColor = Color.White,
                BorderStyle = BorderStyle.FixedSingle, CellBorderStyle = DataGridViewCellBorderStyle.SingleHorizontal,
                GridColor = Color.FromArgb(226, 232, 238), SelectionMode = DataGridViewSelectionMode.FullRowSelect,
                AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
                AccessibleName = "桌面文件清单"
            };
            grid.RowTemplate.Height = TextRenderer.MeasureText("名称", Font).Height + 12;
            grid.ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.AutoSize;
            grid.EnableHeadersVisualStyles = false;
            grid.ColumnHeadersDefaultCellStyle.BackColor = Color.FromArgb(232, 239, 246);
            grid.ColumnHeadersDefaultCellStyle.ForeColor = Ink;
            grid.ColumnHeadersDefaultCellStyle.SelectionBackColor = grid.ColumnHeadersDefaultCellStyle.BackColor;
            grid.DefaultCellStyle.SelectionBackColor = Color.FromArgb(215, 233, 248);
            grid.DefaultCellStyle.SelectionForeColor = Ink;
            grid.DefaultCellStyle.Padding = new Padding(6, 0, 4, 0);
            grid.Columns.Add(ListControls.MakeRowNumberColumn());
            grid.Columns.Add(ListControls.MakeColumn("名称", 31, 100));
            grid.Columns.Add(ListControls.MakeColumn("更新时间", 19, 105));
            grid.Columns.Add(ListControls.MakeColumn("原始位置", 50, 150));
            grid.SelectionChanged += delegate { UpdateButtons(); };
            grid.CellDoubleClick += delegate(object sender, DataGridViewCellEventArgs e)
            {
                if (e.RowIndex >= 0 && e.ColumnIndex >= 0)
                    OpenSelected();
            };
            grid.KeyDown += GridKeyDown;
            grid.MouseDown += GridMouseDown;
            grid.MouseMove += GridMouseMove;
            grid.MouseUp += delegate { pressedRow = -1; };
            grid.DragLeave += delegate { ClearDropPosition(); };
            grid.Paint += PaintGrid;
            layout.Controls.Add(grid, 0, 2);

            var statusBar = new FlowLayoutPanel
            {
                AutoSize = true, Dock = DockStyle.Fill, WrapContents = false, Margin = new Padding(0, 8, 0, 0)
            };
            status = new Label { AutoSize = true, ForeColor = Muted, Anchor = AnchorStyles.Left, Margin = Padding.Empty };
            dismissStatus = new Button
            {
                Text = "×", AccessibleName = "关闭提示", Visible = false,
                Size = new Size(24, 22), Margin = new Padding(6, 0, 0, 0)
            };
            dismissStatus.Click += delegate
            {
                pendingExpiredCount = 0;
                UpdateStatus();
            };
            statusBar.Controls.AddRange(new Control[] { status, dismissStatus });
            layout.Controls.Add(statusBar, 0, 3);
            searchBox.TextChanged += delegate
            {
                toolbarHost.PerformLayout();
                RefreshRows(SelectedId, -1);
            };

            scrollTimer = new Timer { Interval = 120 };
            scrollTimer.Tick += ScrollWhileDragging;
            RegisterDropTargets(this);
            RefreshRows(Guid.Empty, 0);
        }

        private void RefreshRows(Guid selected, int firstVisible)
        {
            grid.Rows.Clear();
            string query = searchBox.Text.Trim();
            int selectedRow = -1;
            for (int index = 0; index < service.Entries.Count; index++)
            {
                Entry entry = service.Entries[index];
                if (!SearchService.Matches(entry, query))
                    continue;
                int row = grid.Rows.Add(index + 1, entry.Name, entry.UpdatedDate, entry.SourcePath);
                grid.Rows[row].Tag = entry.Id;
                if (selected == entry.Id)
                    selectedRow = row;
                grid.Rows[row].Cells[NameColumn].ToolTipText = entry.Name;
                grid.Rows[row].Cells[SourcePathColumn].ToolTipText = entry.SourcePath;
            }
            grid.Columns[ListControls.RowNumberColumn].Visible = grid.Rows.Count > 0;

            if (selectedRow >= 0)
            {
                grid.CurrentCell = grid.Rows[selectedRow].Cells[NameColumn];
                grid.Rows[selectedRow].Selected = true;
                if (firstVisible >= 0 && firstVisible < grid.RowCount && selectedRow >= firstVisible
                    && selectedRow - firstVisible < grid.DisplayedRowCount(false))
                    grid.FirstDisplayedScrollingRowIndex = firstVisible;
            }
            else
            {
                grid.CurrentCell = null;
                grid.ClearSelection();
            }
            UpdateStatus();
            UpdateButtons();
            grid.Invalidate();
        }

        private void SetBatchSelection(bool enabled)
        {
            if (!enabled && grid.SelectedRows.Count > 1)
                grid.ClearSelection();
            grid.MultiSelect = enabled && service.CanMultiSelect;
            UpdateButtons();
            UpdateStatus();
        }

        private void UpdateStatus()
        {
            dismissStatus.Visible = pendingExpiredCount > 0;
            if (pendingExpiredCount > 0)
            {
                status.Text = string.Format("最近删除已满，已移除最早的 {0} 条记录", pendingExpiredCount);
                return;
            }
            if (IsFiltering)
                status.Text = string.Format("找到 {0} 项  ·  清空搜索后可拖动排序", grid.RowCount);
            else if (grid.MultiSelect)
                status.Text = string.Format("{0} 项  ·  批量管理已开启  ·  Ctrl / Shift 选行", grid.RowCount);
            else
                status.Text = grid.RowCount == 0 ? "可一次拖入多个文件或文件夹"
                    : string.Format("{0} 项  ·  可拖动排序  ·  F2 重命名", grid.RowCount);
        }

        private void UpdateButtons()
        {
            open.Enabled = rename.Enabled = SelectedIndex >= 0;
            remove.Enabled = grid.SelectedRows.Count > 0;
        }

        protected override bool ProcessCmdKey(ref Message message, Keys keys)
        {
            if (keys == (Keys.Control | Keys.F))
            {
                searchBox.Focus();
                searchBox.SelectAll();
                return true;
            }
            if (keys == Keys.Escape && searchBox.TextLength > 0)
            {
                searchBox.Clear();
                return true;
            }
            return base.ProcessCmdKey(ref message, keys);
        }

        private void GridKeyDown(object sender, KeyEventArgs e)
        {
            switch (e.KeyData)
            {
                case Keys.Enter: OpenSelected(); break;
                case Keys.F2: RenameSelected(); break;
                case Keys.Delete: RemoveSelected(); break;
                default: return;
            }
            e.SuppressKeyPress = true;
        }

        private void OpenSelected()
        {
            Guid id = SelectedId;
            if (id == Guid.Empty)
                return;

            RunAction("无法打开快捷方式。请检查目标是否仍可访问。", delegate
            {
                service.Open(id);
                RunAction("已发出打开请求，但无法保存条目更新。", delegate
                {
                    service.RecordOpened(id);
                    RefreshRows(id, grid.FirstDisplayedScrollingRowIndex);
                });
            });
        }

        private void RenameSelected()
        {
            Guid id = SelectedId;
            if (id == Guid.Empty)
                return;

            using (var dialog = new RenameDialog(service.Entries.First(x => x.Id == id).Name, Font))
            {
                if (dialog.ShowDialog(this) == DialogResult.OK)
                {
                    RunAction("无法保存名称。", delegate
                    {
                        service.Rename(id, dialog.EntryName);
                        RefreshRows(id, grid.FirstDisplayedScrollingRowIndex);
                    });
                }
            }
            grid.Focus();
        }

        private void RemoveSelected()
        {
            int first = grid.SelectedRows.Cast<DataGridViewRow>().Select(r => r.Index).DefaultIfEmpty(0).Min();
            Guid[] ids = ListControls.GetDeletionSelection(grid, this);
            if (ids.Length == 0)
                return;

            RunAction("无法删除条目。", delegate
            {
                int firstVisible = grid.FirstDisplayedScrollingRowIndex;
                int expiredCount = service.Remove(ids);
                if (expiredCount > 0)
                    pendingExpiredCount = expiredCount;
                var visible = service.Entries.Where(x => SearchService.Matches(x, searchBox.Text.Trim())).ToList();
                RefreshRows(visible.Count == 0 ? Guid.Empty : visible[Math.Min(first, visible.Count - 1)].Id, firstVisible);
                grid.Focus();
            });
        }

        private void ShowRecentlyDeleted()
        {
            int previousCount = service.Entries.Count;
            using (var dialog = new RecentlyDeletedDialog(service, Font, grid.MultiSelect))
                dialog.ShowDialog(this);

            if (service.Entries.Count > previousCount)
            {
                RefreshRows(service.Entries[previousCount].Id, -1);
                grid.Focus();
            }
        }

        private void RegisterDropTargets(Control control)
        {
            control.AllowDrop = true;
            control.DragEnter += DragOverTarget;
            control.DragOver += DragOverTarget;
            control.DragDrop += DropOnTarget;
            foreach (Control child in control.Controls)
                RegisterDropTargets(child);
        }

        private void GridMouseDown(object sender, MouseEventArgs e)
        {
            pressedRow = -1;
            if (IsFiltering || e.Button != MouseButtons.Left || (grid.MultiSelect && (ModifierKeys & (Keys.Control | Keys.Shift)) != 0))
                return;

            int row = grid.HitTest(e.X, e.Y).RowIndex;
            if (row < 0)
                return;

            pressedRow = row;
            Size size = SystemInformation.DragSize;
            dragBounds = new Rectangle(e.X - size.Width / 2, e.Y - size.Height / 2, size.Width, size.Height);
        }

        private void GridMouseMove(object sender, MouseEventArgs e)
        {
            if (pressedRow < 0 || e.Button != MouseButtons.Left || dragBounds.Contains(e.Location))
                return;
            if (grid.MultiSelect && SelectedIndex < 0)
                return;

            draggedId = (Guid)grid.Rows[pressedRow].Tag;
            pressedRow = -1;
            try
            {
                grid.DoDragDrop(new DataObject("DeskToDo.ListRow", "move"), DragDropEffects.Move);
            }
            finally
            {
                draggedId = Guid.Empty;
                ClearDropPosition();
            }
        }

        private void DragOverTarget(object sender, DragEventArgs e)
        {
            e.Effect = DragDropEffects.None;
            if (e.Data == null)
                return;

            if (!IsFiltering && draggedId != Guid.Empty && sender == grid && e.Data.GetDataPresent("DeskToDo.ListRow"))
            {
                Point point = grid.PointToClient(new Point(e.X, e.Y));
                SetDropPosition(GetInsertionIndex(point));
                if (dropIndex >= 0)
                {
                    e.Effect = DragDropEffects.Move;
                    scrollTimer.Start();
                }
            }
            else if (e.Data.GetDataPresent(DataFormats.FileDrop) && (e.AllowedEffect & DragDropEffects.Copy) != 0)
            {
                e.Effect = DragDropEffects.Copy;
            }
        }

        private void DropOnTarget(object sender, DragEventArgs e)
        {
            if (e.Data == null)
                return;

            if (!IsFiltering && draggedId != Guid.Empty && sender == grid && e.Data.GetDataPresent("DeskToDo.ListRow"))
            {
                int insertion = GetInsertionIndex(grid.PointToClient(new Point(e.X, e.Y)));
                ClearDropPosition();
                if (insertion >= 0)
                {
                    RunAction("无法保存排序。", delegate
                    {
                        int firstVisible = grid.FirstDisplayedScrollingRowIndex;
                        Guid id = draggedId;
                        Guid? before = insertion == grid.RowCount ? (Guid?)null : (Guid)grid.Rows[insertion].Tag;
                        service.Move(id, before);
                        RefreshRows(id, firstVisible);
                    });
                }
                return;
            }

            var paths = e.Data.GetData(DataFormats.FileDrop) as string[];
            if (paths == null || (e.AllowedEffect & DragDropEffects.Copy) == 0)
                return;

            RunAction("无法保存拖入的项目。", delegate
            {
                int firstAdded = service.Entries.Count;
                var failures = new List<string>();
                bool limitReached;
                int added = service.Import(ProductRules.DefaultSheetId, paths, failures, out limitReached);
                if (limitReached)
                {
                    if (paths.Length > 1)
                        MessageBox.Show(this, "列表可用空间不足，请减少选取文件数！", Text, MessageBoxButtons.OK, MessageBoxIcon.Information);
                    else
                        ListControls.ShowListFull(this);
                    return;
                }
                if (added > 0)
                {
                    RefreshRows(service.Entries[firstAdded].Id, -1);
                    grid.Focus();
                }
                if (failures.Count > 0)
                {
                    string summary = string.Format("{0} 项未能添加。\n\n{1}", failures.Count,
                        string.Join("\n\n", failures.GetRange(0, Math.Min(3, failures.Count))));
                    MessageBox.Show(this, summary, Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
                }
            });
        }

        private int GetInsertionIndex(Point point)
        {
            var hit = grid.HitTest(point.X, point.Y);
            if (hit.Type == DataGridViewHitTestType.Cell)
            {
                Rectangle row = grid.GetRowDisplayRectangle(hit.RowIndex, false);
                return point.Y < row.Top + row.Height / 2 ? hit.RowIndex : hit.RowIndex + 1;
            }

            if (point.Y >= grid.ColumnHeadersHeight && grid.ClientRectangle.Contains(point)
                && hit.Type == DataGridViewHitTestType.None)
                return grid.RowCount;
            return -1;
        }

        private void SetDropPosition(int index)
        {
            if (dropIndex == index)
                return;
            dropIndex = index;
            grid.Invalidate();
        }

        private void ClearDropPosition()
        {
            scrollTimer.Stop();
            SetDropPosition(-1);
        }

        private void ScrollWhileDragging(object sender, EventArgs e)
        {
            Point point = grid.PointToClient(Cursor.Position);
            int first = grid.FirstDisplayedScrollingRowIndex;
            if (!grid.ClientRectangle.Contains(point) || first < 0 || point.Y < grid.ColumnHeadersHeight)
                return;

            const int edge = 20;
            int next = first;
            if (point.Y < grid.ColumnHeadersHeight + edge && first > 0)
                next--;
            else if (point.Y >= grid.ClientSize.Height - edge && first + grid.DisplayedRowCount(false) < grid.RowCount)
                next++;

            if (next != first)
            {
                grid.FirstDisplayedScrollingRowIndex = next;
                SetDropPosition(GetInsertionIndex(point));
                grid.Invalidate();
            }
        }

        private void PaintGrid(object sender, PaintEventArgs e)
        {
            if (grid.RowCount == 0)
            {
                Rectangle area = grid.ClientRectangle;
                area.Y += grid.ColumnHeadersHeight;
                area.Height -= grid.ColumnHeadersHeight;
                TextRenderer.DrawText(e.Graphics, IsFiltering ? "未找到匹配的文件" : "把桌面文件拖到这里", Font, area, Muted,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
            }
            else if (dropIndex >= 0)
            {
                bool afterLast = dropIndex == grid.RowCount;
                Rectangle row = grid.GetRowDisplayRectangle(afterLast ? dropIndex - 1 : dropIndex, false);
                int y = afterLast ? row.Bottom : row.Top;
                if (y >= grid.ColumnHeadersHeight && y <= grid.ClientSize.Height)
                {
                    using (var pen = new Pen(Accent, 2))
                        e.Graphics.DrawLine(pen, 1, y, row.Right - 1, y);
                }
            }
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

        protected override void Dispose(bool disposing)
        {
            if (disposing && scrollTimer != null)
                scrollTimer.Dispose();
            base.Dispose(disposing);
        }
    }
}
