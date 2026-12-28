using System;
using System.Windows.Forms;

namespace AcctDatabaseEditor
{
    internal class EditorDataGridView : DataGridView
    {
        protected override void OnDataError(bool displayErrorDialog, DataGridViewDataErrorEventArgs e)
        {
            base.OnDataError(false, e);
            e.ThrowException = false;
            if (e.RowIndex < 0 || e.RowIndex >= Rows.Count || e.ColumnIndex < 0 || e.ColumnIndex >= Columns.Count)
                return;

            var cell = Rows[e.RowIndex].Cells[e.ColumnIndex];
            string message = e.Exception?.Message ?? "This value could not be read.";
            if (!string.Equals(cell.ErrorText, message, StringComparison.Ordinal))
                cell.ErrorText = message;
        }

        protected override void OnCellValueChanged(DataGridViewCellEventArgs e)
        {
            if (e.RowIndex >= 0 && e.RowIndex < Rows.Count && e.ColumnIndex >= 0 && e.ColumnIndex < Columns.Count)
                Rows[e.RowIndex].Cells[e.ColumnIndex].ErrorText = "";
            base.OnCellValueChanged(e);
        }
    }
}
