using System;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace DeskToDo
{
    internal static class ListControls
    {
        internal const int RowNumberColumn = 0;
        internal static Button MakeButton(string text, Action action)
        {
            var button = new Button
            {
                Text = text, AutoSize = true, MinimumSize = new Size(76, 30), Margin = new Padding(0, 0, 6, 0)
            };
            button.Click += delegate { action(); };
            return button;
        }

        internal static DataGridViewTextBoxColumn MakeColumn(string title, float weight, int minWidth)
        {
            return new DataGridViewTextBoxColumn
            {
                HeaderText = title, FillWeight = weight, MinimumWidth = minWidth,
                SortMode = DataGridViewColumnSortMode.NotSortable
            };
        }

        internal static DataGridViewTextBoxColumn MakeRowNumberColumn()
        {
            var column = new DataGridViewTextBoxColumn
            {
                HeaderText = "序号", Width = 54, AutoSizeMode = DataGridViewAutoSizeColumnMode.None,
                SortMode = DataGridViewColumnSortMode.NotSortable, Resizable = DataGridViewTriState.False,
                Visible = false
            };
            column.DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleCenter;
            column.DefaultCellStyle.Padding = Padding.Empty;
            return column;
        }

        internal static Guid[] GetDeletionSelection(DataGridView grid, IWin32Window owner)
        {
            if (grid.SelectedRows.Count > ProductRules.DeleteBatchLimit)
            {
                MessageBox.Show(owner, ProductRules.DeleteBatchLimitMessage, Program.DisplayName, MessageBoxButtons.OK, MessageBoxIcon.Information);
                return new Guid[0];
            }
            return grid.SelectedRows.Cast<DataGridViewRow>().Select(row => (Guid)row.Tag).ToArray();
        }

        internal static void ShowListFull(IWin32Window owner)
        {
            MessageBox.Show(owner, "可记录列表已满！", Program.DisplayName, MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
    }
}
