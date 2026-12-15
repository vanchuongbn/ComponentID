Imports System.Data
Imports System.Data.SqlClient
Imports System.Drawing
Imports System.Windows.Forms
Imports ClosedXML.Excel

Public Class frmAuditHistory
    Inherits Form
    Private ReadOnly fromDate As New DateTimePicker()
    Private ReadOnly toDate As New DateTimePicker()
    Private ReadOnly keyword As New TextBox()
    Private ReadOnly actor As New TextBox()
    Private ReadOnly operation As New ComboBox()
    Private ReadOnly eventsGrid As New DataGridView()
    Private ReadOnly detailGrid As New DataGridView()
    Private ReadOnly status As New Label()

    Public Sub New()
        Name = "frmAuditHistory"
        Text = "ComponentID Data Change History"
        Size = New Size(1200, 750)
        Dim filters As New FlowLayoutPanel With {.Dock = DockStyle.Fill, .AutoScroll = True}
        fromDate.Format = DateTimePickerFormat.Short
        toDate.Format = DateTimePickerFormat.Short
        fromDate.Value = Today.AddDays(-7)
        toDate.Value = Today
        operation.DropDownStyle = ComboBoxStyle.DropDownList
        operation.Items.AddRange(New Object() {"All", "I", "U", "D"})
        operation.SelectedIndex = 0
        keyword.MaxLength = 200
        actor.MaxLength = 128
        keyword.Width = 180
        actor.Width = 120
        filters.Controls.AddRange(New Control() {New Label With {.Text = "From", .AutoSize = True}, fromDate,
            New Label With {.Text = "To", .AutoSize = True}, toDate,
            New Label With {.Text = "Keyword", .AutoSize = True}, keyword,
            New Label With {.Text = "Actor", .AutoSize = True}, actor, operation})
        Dim search As New Button With {.Text = "Search", .AutoSize = True}
        Dim detail As New Button With {.Text = "View changes", .AutoSize = True}
        Dim export As New Button With {.Text = "Export Excel", .AutoSize = True}
        AddHandler search.Click, AddressOf SearchEvents
        AddHandler detail.Click, AddressOf ShowDetails
        AddHandler export.Click, AddressOf ExportResults
        filters.Controls.AddRange(New Control() {search, detail, export})
        Dim split As New SplitContainer With {.Dock = DockStyle.Fill, .Orientation = Orientation.Horizontal}
        For Each grid As DataGridView In New DataGridView() {eventsGrid, detailGrid}
            grid.Dock = DockStyle.Fill
            grid.ReadOnly = True
            grid.AllowUserToAddRows = False
            grid.AllowUserToDeleteRows = False
            grid.MultiSelect = False
            grid.SelectionMode = DataGridViewSelectionMode.FullRowSelect
        Next
        split.Panel1.Controls.Add(eventsGrid)
        split.Panel2.Controls.Add(detailGrid)
        Dim layout As New TableLayoutPanel With {.Dock = DockStyle.Fill, .ColumnCount = 1, .RowCount = 3}
        layout.RowStyles.Add(New RowStyle(SizeType.Absolute, 85))
        layout.RowStyles.Add(New RowStyle(SizeType.Percent, 100))
        layout.RowStyles.Add(New RowStyle(SizeType.Absolute, 28))
        status.Dock = DockStyle.Fill
        layout.Controls.Add(filters, 0, 0)
        layout.Controls.Add(split, 0, 1)
        layout.Controls.Add(status, 0, 2)
        Controls.Add(layout)
        AddHandler eventsGrid.SelectionChanged, Sub(sender, e) detailGrid.DataSource = Nothing
    End Sub

    Private Function CanReview() As Boolean
        Dim level As Integer
        Return Integer.TryParse(Datalayer.Level, level) AndAlso level > 1
    End Function

    Private Sub SearchEvents(sender As Object, e As EventArgs)
        If Not CanReview() Then Return
        If fromDate.Value.Date > toDate.Value.Date Then
            MessageBox.Show("Invalid date range.")
            Return
        End If
        Try
            Dim dt As New DataTable()
            Using cn As SqlConnection = Datalayer.GetConnection()
                Using cmd As New SqlCommand("dbo.p_ComponentID_DataChangeAudit_Search", cn)
                    cmd.CommandType = CommandType.StoredProcedure
                    cmd.CommandTimeout = 60
                    cmd.Parameters.Add("@DateFrom", SqlDbType.DateTime2).Value = fromDate.Value.Date.AddHours(-7)
                    cmd.Parameters.Add("@DateTo", SqlDbType.DateTime2).Value = toDate.Value.Date.AddDays(1).AddHours(-7)
                    cmd.Parameters.Add("@SearchText", SqlDbType.NVarChar, 200).Value = keyword.Text.Trim()
                    cmd.Parameters.Add("@Actor", SqlDbType.NVarChar, 128).Value = actor.Text.Trim()
                    cmd.Parameters.Add("@Operation", SqlDbType.Char, 1).Value = If(operation.SelectedIndex = 0, CType(DBNull.Value, Object), operation.Text)
                    cmd.Parameters.Add("@Top", SqlDbType.Int).Value = 500
                    cn.Open()
                    Using rd As SqlDataReader = cmd.ExecuteReader()
                        dt.Load(rd)
                    End Using
                End Using
            End Using
            eventsGrid.DataSource = dt
            For Each name As String In New String() {"BeforeData", "AfterData"}
                If eventsGrid.Columns.Contains(name) Then eventsGrid.Columns(name).Visible = False
            Next
            detailGrid.DataSource = Nothing
            status.Text = dt.Rows.Count.ToString() & " events (max 500); dates filtered in Vietnam time, event time UTC."
        Catch ex As Exception
            MessageBox.Show(ex.Message, "Audit search")
        End Try
    End Sub

    Private Sub ShowDetails(sender As Object, e As EventArgs)
        If Not CanReview() OrElse eventsGrid.CurrentRow Is Nothing Then Return
        Try
            Dim dt As New DataTable()
            Using cn As SqlConnection = Datalayer.GetConnection()
                Using cmd As New SqlCommand("dbo.p_ComponentID_DataChangeAudit_Detail", cn)
                    cmd.CommandType = CommandType.StoredProcedure
                    cmd.CommandTimeout = 60
                    cmd.Parameters.Add("@AuditID", SqlDbType.BigInt).Value = Convert.ToInt64(eventsGrid.CurrentRow.Cells("AuditID").Value)
                    cn.Open()
                    Using rd As SqlDataReader = cmd.ExecuteReader()
                        dt.Load(rd)
                    End Using
                End Using
            End Using
            detailGrid.DataSource = dt
        Catch ex As Exception
            MessageBox.Show(ex.Message, "Audit detail")
        End Try
    End Sub

    Private Sub ExportResults(sender As Object, e As EventArgs)
        If Not CanReview() OrElse eventsGrid.DataSource Is Nothing Then Return
        Using dialog As New SaveFileDialog With {.Filter = "Excel (*.xlsx)|*.xlsx", .FileName = "ComponentID_Audit.xlsx"}
            If dialog.ShowDialog() <> DialogResult.OK Then Return
            Try
                Using wb As New XLWorkbook()
                    WriteGrid(wb.Worksheets.Add("Events"), eventsGrid)
                    WriteGrid(wb.Worksheets.Add("Selected detail"), detailGrid)
                    wb.SaveAs(dialog.FileName)
                End Using
                MessageBox.Show("Export completed.")
            Catch ex As Exception
                MessageBox.Show(ex.Message, "Audit export")
            End Try
        End Using
    End Sub

    Private Sub WriteGrid(ws As IXLWorksheet, grid As DataGridView)
        Dim col As Integer = 0
        For Each c As DataGridViewColumn In grid.Columns
            If Not c.Visible Then Continue For
            col += 1
            ws.Cell(1, col).Value = c.HeaderText
            For i As Integer = 0 To grid.Rows.Count - 1
                Dim value As String = Convert.ToString(grid.Rows(i).Cells(c.Index).Value)
                If value.Length > 32767 Then Throw New InvalidOperationException("Excel cell limit exceeded; inspect SQL snapshot instead.")
                ws.Cell(i + 2, col).Value = value
            Next
            ws.Column(col).Width = 24
        Next
        If col > 0 Then ws.Range(1, 1, 1, col).Style.Font.Bold = True
        ws.SheetView.FreezeRows(1)
    End Sub
End Class
