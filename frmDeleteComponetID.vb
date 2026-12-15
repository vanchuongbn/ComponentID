Imports System.Collections.Generic
Imports System.ComponentModel
Imports System.Data.SqlClient
Imports System.IO
Imports System.Linq
Imports ClosedXML.Excel
Imports DocumentFormat.OpenXml.Office2010.Excel

Public Class frmDeleteComponetID
    Dim connection As SqlConnection
    Dim cmd As SqlCommand
    Dim user As String
    Private Sub frmDeleteComponetID_Load(ByVal sender As System.Object, ByVal e As System.EventArgs) Handles MyBase.Load
        user = Datalayer.LoginName
    End Sub

    Public Sub ShowComponentID()
        Try
            connection = Datalayer.GetConnection()
            cmd = New SqlCommand("p_GetInforComponetID", connection)
            cmd.CommandType = System.Data.CommandType.StoredProcedure
            connection.Open()
            cmd.Parameters.Add(New SqlParameter("@ComponentID", txtComponentID.Text.Trim()))
            Using adap As SqlDataAdapter = New SqlDataAdapter(cmd)
                Dim dt As DataTable = New DataTable()
                adap.Fill(dt)
                DataGridView2.DataSource = dt


                If dt.Rows.Count > 0 Then
                    controlID_WH.Text = dt.Rows(0)("ControllID").ToString().Trim()

                    Try 'get controlID from tblControlID_Origin
                        connection = Datalayer.GetConnection()
                        cmd = New SqlCommand("p_GetControlID", connection)
                        cmd.CommandType = System.Data.CommandType.StoredProcedure
                        connection.Open()
                        cmd.Parameters.Add(New SqlParameter("@ComponentID", txtComponentID.Text.Trim()))
                        Dim dt_ As DataTable = New DataTable()
                        dt_.Load(cmd.ExecuteReader())
                        connection.Dispose()
                        connection.Close()

                        If dt_.Rows.Count > 0 Then
                            controlID.Text = dt_.Rows(0)("ControllID").ToString().Trim()
                        Else
                            controlID.Text = ""
                        End If

                    Catch ex As Exception

                    End Try
                Else
                    controlID_WH.Text = ""
                End If


            End Using
            connection.Dispose()
            connection.Close()
        Catch __unusedException1__ As Exception
        End Try
    End Sub

    Private Sub tbnSearch_Click(ByVal sender As System.Object, ByVal e As System.EventArgs) Handles tbnSearch.Click
        'If txtComponentID.Text = "" Or txtComponentID.Text = String.Empty Then
        '    MessageBox.Show("Nhap ComponentID vao va tim kiem")
        'Else
        '    Me.ShowComponentID()
        'End If

        Dim ids = GetCompIdList()
        If ids.Count = 0 Then
            MessageBox.Show("Hãy nhập danh sách ComponentID (mỗi dòng 1 mã)!", "Error Msg!")
            txtComponentID.Select()
            Exit Sub
        End If

        Try
            Using cn As SqlConnection = Datalayer.GetConnection()
                Using cmd As New SqlCommand("dbo.p_GetInforComponetID_ByList", cn)
                    cmd.CommandType = CommandType.StoredProcedure

                    Dim tvp = BuildCompIdTvp(ids)
                    Dim p = cmd.Parameters.AddWithValue("@CompIDs", tvp)
                    p.SqlDbType = SqlDbType.Structured
                    p.TypeName = "dbo.CompIDList"

                    Using adap As New SqlDataAdapter(cmd)
                        Dim dt As New DataTable()
                        adap.Fill(dt)
                        DataGridView2.DataSource = dt

                        ' nếu anh có label tổng số
                        lbltotal.Text = "Total ComponentID: " & dt.Rows.Count.ToString()
                    End Using
                End Using
            End Using
        Catch ex As Exception
            MessageBox.Show(ex.Message, "Error", MessageBoxButtons.OK, MessageBoxIcon.Error)
        End Try

    End Sub

    Private Sub btnDelete_Click(ByVal sender As System.Object, ByVal e As System.EventArgs) Handles btnDelete.Click
        'If txtComponentID.Text = String.Empty Or controlID.Text = String.Empty Or controlID_WH.Text = String.Empty Then
        '    MessageBox.Show("Hãy nhập ComponentID !", "Error Msg!")
        '    txtComponentID.[Select]()
        '    Return
        'Else
        '    Try
        '        Dim result As DialogResult = MessageBox.Show("Confirm Delete?",
        '                                     "DeleteComponetID",
        '                                     MessageBoxButtons.YesNo)
        '        If (result = DialogResult.Yes) Then
        '            '---------------------
        '            connection = Datalayer.GetConnection()
        '            cmd = New SqlCommand("p_InsertHistory_DeleteComponentID", connection)
        '            cmd.CommandType = System.Data.CommandType.StoredProcedure
        '            connection.Open()
        '            cmd.Parameters.Add(New SqlParameter("@ComponentID", txtComponentID.Text.ToString().Trim()))
        '            cmd.Parameters.Add(New SqlParameter("@ControllID", controlID.Text.ToString().Trim()))
        '            cmd.Parameters.Add(New SqlParameter("@Users", user.ToString().Trim()))

        '            cmd.ExecuteNonQuery()
        '            connection.Dispose()
        '            connection.Close()


        '            '------------------
        '            connection = Datalayer.GetConnection()
        '            cmd = New SqlCommand("p_DeleteComponentID", connection)
        '            cmd.CommandType = System.Data.CommandType.StoredProcedure
        '            connection.Open()
        '            cmd.Parameters.Add(New SqlParameter("@ComponentID", txtComponentID.Text.ToString().Trim()))
        '            cmd.Parameters.Add(New SqlParameter("@ControllID", controlID.Text.ToString().Trim()))
        '            cmd.Parameters.Add(New SqlParameter("@controllID_wh", controlID_WH.Text.ToString().Trim()))
        '            cmd.ExecuteNonQuery()
        '            connection.Dispose()
        '            connection.Close()
        '            Me.ShowComponentID()
        '        Else
        '            'Nothing
        '        End If
        '    Catch ex As Exception
        '        MessageBox.Show(ex.Message)
        '    End Try
        'End If

        Dim ids = GetCompIdList()
        If ids.Count = 0 Then
            MessageBox.Show("Hãy nhập danh sách ComponentID (mỗi dòng 1 mã)!", "Error Msg!")
            txtComponentID.Select()
            Exit Sub
        End If

        Dim result As DialogResult =
            MessageBox.Show($"Confirm Delete {ids.Count} ComponentID?", "DeleteComponetID",
                            MessageBoxButtons.YesNo, MessageBoxIcon.Question)

        If result <> DialogResult.Yes Then Exit Sub
        Dim auditReason As String = Microsoft.VisualBasic.Interaction.InputBox("Enter the business reason:", "Change audit").Trim()
        If auditReason.Length = 0 OrElse auditReason.Length > 400 Then
            MessageBox.Show("Reason must contain 1 to 400 characters. No change was performed.")
            Exit Sub
        End If
        Dim changeConfirmed As Boolean = False

        Try
            Using cn As SqlConnection = Datalayer.GetConnection()
                Using cmd As New SqlCommand("dbo.p_DeleteComponentID_ByList", cn)
                    cmd.CommandType = CommandType.StoredProcedure

                    Dim tvp = BuildCompIdTvp(ids)
                    Dim p = cmd.Parameters.AddWithValue("@CompIDs", tvp)
                    p.SqlDbType = SqlDbType.Structured
                    p.TypeName = "dbo.CompIDList"

                    cmd.Parameters.Add("@Users", SqlDbType.NVarChar, 50).Value = user.Trim()

                    cn.Open()
                    Datalayer.SetOperationReason(cn, auditReason)
                    cmd.ExecuteNonQuery()
                    changeConfirmed = True
                End Using
            End Using

            MessageBox.Show("Delete thành công và đã lưu đầy đủ lịch sử!", "OK",
                            MessageBoxButtons.OK, MessageBoxIcon.Information)

            ' refresh grid
            tbnSearch.PerformClick()
        Catch ex As Exception
            If Not changeConfirmed AndAlso Not Datalayer.TryRecordAuditFailure("Delete ComponentID list", auditReason, ex) Then
                MessageBox.Show("Failure audit could not be saved.")
            End If
            MessageBox.Show(ex.Message, "Error", MessageBoxButtons.OK, MessageBoxIcon.Error)
        End Try
    End Sub

    Private Sub txtComponentID_KeyDown(ByVal sender As System.Object, ByVal e As System.Windows.Forms.KeyEventArgs) Handles txtComponentID.KeyDown
        If e.KeyCode = Keys.Enter Then
            Me.ShowComponentID()
        End If
    End Sub

    Private Function ReadComponentIdsFromExcel_ClosedXml(filePath As String) As List(Of String)
        ' TUYỆT ĐỐI không dùng "Return" trống trong Function
        If String.IsNullOrWhiteSpace(filePath) OrElse Not File.Exists(filePath) Then
            Return New List(Of String)()
        End If

        Using wb As New XLWorkbook(filePath)
            Dim ws = wb.Worksheets.FirstOrDefault()
            If ws Is Nothing Then
                Return New List(Of String)()
            End If

            Dim startRow As Integer = 2 ' dòng 1 là header

            Dim lastRowUsed = ws.LastRowUsed()
            If lastRowUsed Is Nothing Then
                Return New List(Of String)()
            End If

            Dim lastRow As Integer = lastRowUsed.RowNumber()
            If lastRow < startRow Then
                Return New List(Of String)()
            End If

            Dim setIds As New HashSet(Of String)(StringComparer.OrdinalIgnoreCase)

            For r As Integer = startRow To lastRow
                Dim id As String = (ws.Cell(r, 1).GetValue(Of String)() & "").Trim() ' cột A
                If id <> "" Then setIds.Add(id)
            Next

            Return setIds.ToList()
        End Using
    End Function

    Private Sub btnImportExcel_Click(sender As Object, e As EventArgs) Handles btnImportExcel.Click
        Using ofd As New OpenFileDialog()
            ofd.Filter = "Excel Files (*.xlsx)|*.xlsx"
            ofd.Multiselect = False
            ofd.Title = "Chọn file Excel danh sách ComponentID"

            If ofd.ShowDialog() <> DialogResult.OK Then Exit Sub

            Try
                Dim ids As List(Of String) = ReadComponentIdsFromExcel_ClosedXml(ofd.FileName)

                ' Đổ vào textbox dạng list (mỗi ID 1 dòng)
                txtComponentID.Text = String.Join(vbCrLf, ids)
                lbltotal.Text = "Total ComponentID: " & ids.Count.ToString()
                MessageBox.Show($"Import thành công: {ids.Count} ComponentID",
                            "OK", MessageBoxButtons.OK, MessageBoxIcon.Information)
            Catch ex As Exception
                MessageBox.Show("Lỗi import Excel: " & ex.Message,
                            "Error", MessageBoxButtons.OK, MessageBoxIcon.Error)
            End Try
        End Using
    End Sub


    Private Function GetCompIdList() As List(Of String)
        Return txtComponentID.Text _
        .Split({vbCrLf, vbLf}, StringSplitOptions.RemoveEmptyEntries) _
        .Select(Function(s) s.Trim()) _
        .Where(Function(s) s <> "") _
        .Distinct(StringComparer.OrdinalIgnoreCase) _
        .ToList()
    End Function


    Private Function BuildCompIdTvp(compIds As List(Of String)) As DataTable
        Dim dt As New DataTable()
        dt.Columns.Add("CompID", GetType(String))

        For Each compId As String In compIds
            dt.Rows.Add(compId)
        Next

        Return dt
    End Function



    Private Sub btnClear_Click(sender As Object, e As EventArgs) Handles btnClear.Click
        txtComponentID.Clear()
        DataGridView2.DataSource = Nothing

        controlID.Text = ""
        controlID_WH.Text = ""

        lbltotal.Text = "Total ComponentID: 0"
        txtComponentID.Focus()
    End Sub
End Class