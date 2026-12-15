Imports System.Data.SqlClient
Public Class frmExpectDC
    Dim cmd As SqlCommand
    Dim connection As SqlConnection
    Dim controlID As String
    Public Sub hienthi(ByVal componentid As String)

        connection = Datalayer.GetConnection()
        cmd = New SqlCommand("p_Getdatecode", connection)
        cmd.CommandType = System.Data.CommandType.StoredProcedure
        connection.Open()
        cmd.Parameters.Add(New SqlParameter("@CompoID", componentid.ToString().Trim()))

        Using adap As SqlDataAdapter = New SqlDataAdapter(cmd)
            Dim dt As DataTable = New DataTable()
            adap.Fill(dt)
            DGV.DataSource = dt

            If dt.Rows.Count > 0 Then
                controlID = DGV(0, 0).Value.ToString().Trim()
                lblID.Text = DGV(0, 0).Value.ToString().Trim()
            End If

        End Using
        connection.Dispose()
        connection.Close()
    End Sub


    Private Sub frmExpectDC_Load(ByVal sender As System.Object, ByVal e As System.EventArgs) Handles MyBase.Load

    End Sub

    Private Sub tbnSearch_Click(ByVal sender As System.Object, ByVal e As System.EventArgs) Handles tbnSearch.Click
        hienthi(txtComponentID.Text.Trim())
    End Sub

    Private Sub txtComponentID_KeyPress(ByVal sender As System.Object, ByVal e As System.Windows.Forms.KeyPressEventArgs) Handles txtComponentID.KeyPress
        If (Asc(e.KeyChar)) = Keys.Enter Then
            hienthi(txtComponentID.Text.Trim())
        End If

    End Sub

    Private Sub btnUpdate_Click(ByVal sender As System.Object, ByVal e As System.EventArgs) Handles btnUpdate.Click
        UpdateDateByDays("p_UpdateExpectDC", txtday.Text, "Increase DateExpire by days")
    End Sub

        Private Sub btnUpdate1_Click(ByVal sender As System.Object, ByVal e As System.EventArgs) Handles btnUpdate1.Click
        UpdateDateByDays("p_UpdateExpectDC_Minus", txtMinus.Text, "Decrease DateExpire by days")
    End Sub

        Private Sub btnreplate_Click(ByVal sender As System.Object, ByVal e As System.EventArgs) Handles btnreplate.Click
        If String.IsNullOrWhiteSpace(lblID.Text) Then
            MessageBox.Show("Search a ComponentID/ControlID first.")
            Exit Sub
        End If

        Dim reason As String = PromptDateChangeReason("Enter the approved reason for changing Effective Date:")
        If reason Is Nothing Then Exit Sub

        If MessageBox.Show("Update DateExpire for ControlID " & lblID.Text.Trim() &
                           " to " & DateTimePicker1.Value.ToString("yyyy-MM-dd") & "?" &
                           Environment.NewLine & "Reason: " & reason,
                           "Confirm Effective Date Update",
                           MessageBoxButtons.YesNo, MessageBoxIcon.Warning) <> DialogResult.Yes Then Exit Sub

        Try
            Dim controlValue As Integer
            If Not Integer.TryParse(lblID.Text.Trim(), controlValue) Then Throw New Exception("ControlID không hợp lệ.")
            Using cn As SqlConnection = Datalayer.GetConnection()
                Using cmd As New SqlCommand("p_UpdateEffectiveDate", cn)
                    cmd.CommandType = CommandType.StoredProcedure
                    cmd.Parameters.Add("@d_effiective", SqlDbType.Date).Value = DateTimePicker1.Value.Date
                    cmd.Parameters.Add("@ControllID", SqlDbType.Int).Value = controlValue
                    cmd.Parameters.Add("@UpdateBy", SqlDbType.NVarChar, 100).Value = Environment.UserName
                    cmd.Parameters.Add("@Reason", SqlDbType.NVarChar, 400).Value = reason
                    cn.Open()
                    Datalayer.SetOperationReason(cn, reason)
                    cmd.ExecuteNonQuery()
                End Using
            End Using
            hienthi(txtComponentID.Text.Trim())
            MessageBox.Show("Effective Date updated and audit logged.", "Success", MessageBoxButtons.OK, MessageBoxIcon.Information)
        Catch ex As Exception
            MessageBox.Show("Không thể cập nhật Effective Date:" & Environment.NewLine & ex.Message,
                            "Update error", MessageBoxButtons.OK, MessageBoxIcon.Error)
        End Try
    End Sub

        Public Sub hienthi_byDC_UGPN()

        connection = Datalayer.GetConnection()
        cmd = New SqlCommand("p_Infor_DC_UGPN", connection)
        cmd.CommandType = System.Data.CommandType.StoredProcedure
        connection.Open()
        cmd.Parameters.Add(New SqlParameter("@UGPN", txtUGPN.Text.Trim()))
        cmd.Parameters.Add(New SqlParameter("@DC", txtDC.Text.ToString().Trim()))
        Using adap As SqlDataAdapter = New SqlDataAdapter(cmd)
            Dim dt As DataTable = New DataTable()
            adap.Fill(dt)
            DGV.DataSource = dt
        End Using
        connection.Dispose()
        connection.Close()
    End Sub

    Public Sub get_exchange_expire_date()
        Try
            Dim dtSource As DataTable = TryCast(DGV.DataSource, DataTable)
            If dtSource Is Nothing OrElse dtSource.Rows.Count = 0 OrElse Not dtSource.Columns.Contains("MfgPN") Then
                lblEXChangeDate.Text = ""
                lblEXpireDate.Text = ""
                Exit Sub
            End If

            Dim mfgPns As New System.Collections.Generic.HashSet(Of String)(StringComparer.OrdinalIgnoreCase)
            For Each row As DataRow In dtSource.Rows
                Dim pn As String = Convert.ToString(row("MfgPN")).Trim()
                If pn <> String.Empty Then mfgPns.Add(pn)
            Next

            If mfgPns.Count <> 1 Then
                lblEXChangeDate.Text = ""
                lblEXpireDate.Text = ""
                MessageBox.Show("UGPN/DateCode có nhiều MfgPN hoặc thiếu MfgPN. Không thể hiển thị một ngày hết hạn đại diện; hãy kiểm tra từng MfgPN trong danh sách.",
                                "Ambiguous MfgPN", MessageBoxButtons.OK, MessageBoxIcon.Warning)
                Exit Sub
            End If

            Dim selectedMfgPN As String = Nothing
            For Each pn As String In mfgPns
                selectedMfgPN = pn
                Exit For
            Next

            Using cn As SqlConnection = Datalayer.GetConnection()
                Using cmd As New SqlCommand("Get_date_expire_EXchange", cn)
                    cmd.CommandType = CommandType.StoredProcedure
                    cmd.Parameters.Add("@PN", SqlDbType.NVarChar, 100).Value = txtUGPN.Text.Trim()
                    cmd.Parameters.Add("@DateCode", SqlDbType.NVarChar, 40).Value = txtDC.Text.Trim()
                    cmd.Parameters.Add("@MfgPN", SqlDbType.NVarChar, 100).Value = selectedMfgPN
                    Using da As New SqlDataAdapter(cmd)
                        Dim result As New DataTable()
                        da.Fill(result)
                        If result.Rows.Count > 0 Then
                            lblEXChangeDate.Text = Convert.ToDateTime(result.Rows(0)("EX_datecode")).ToString("yyyy-MM-dd")
                            lblEXpireDate.Text = Convert.ToDateTime(result.Rows(0)("Expriredate")).ToString("yyyy-MM-dd")
                        Else
                            lblEXChangeDate.Text = ""
                            lblEXpireDate.Text = ""
                        End If
                    End Using
                End Using
            End Using
        Catch ex As Exception
            lblEXChangeDate.Text = ""
            lblEXpireDate.Text = ""
            MessageBox.Show("Không thể tính Ex_DateCode/DateExpire:" & Environment.NewLine & ex.Message,
                            "Date calculation error", MessageBoxButtons.OK, MessageBoxIcon.Error)
        End Try
    End Sub

        Private Sub btnS_Click(ByVal sender As System.Object, ByVal e As System.EventArgs) Handles btnS.Click
        hienthi_byDC_UGPN()
        get_exchange_expire_date()
    End Sub

    Private Sub btnUpdateAll_Click(ByVal sender As System.Object, ByVal e As System.EventArgs) Handles btnUpdateAll.Click
        Dim ugpnValue As String = txtUGPN.Text.Trim()
        Dim dcValue As String = txtDC.Text.Trim()
        Dim exDate As Date = dapExDate.Value.Date
        Dim expireDate As Date = dapExpireDate.Value.Date

        If ugpnValue = String.Empty OrElse dcValue = String.Empty Then
            MessageBox.Show("Input UGPN and DateCode.")
            Exit Sub
        End If
        If expireDate < exDate Then
            MessageBox.Show("DateExpire không được nhỏ hơn Ex_DateCode.", "Invalid dates", MessageBoxButtons.OK, MessageBoxIcon.Warning)
            Exit Sub
        End If

        ' Refresh source rows before determining whether the UGPN/DateCode maps to one MfgPN.
        hienthi_byDC_UGPN()
        Dim dtSource As DataTable = TryCast(DGV.DataSource, DataTable)
        If dtSource Is Nothing OrElse dtSource.Rows.Count = 0 OrElse Not dtSource.Columns.Contains("MfgPN") Then
            MessageBox.Show("Không tìm thấy dữ liệu MfgPN để xác định phạm vi cập nhật.")
            Exit Sub
        End If

        Dim mfgPns As New System.Collections.Generic.HashSet(Of String)(StringComparer.OrdinalIgnoreCase)
        For Each row As DataRow In dtSource.Rows
            Dim pn As String = Convert.ToString(row("MfgPN")).Trim()
            If pn <> String.Empty Then mfgPns.Add(pn)
        Next
        If mfgPns.Count <> 1 Then
            MessageBox.Show("UGPN/DateCode có nhiều MfgPN hoặc thiếu MfgPN. Không cho phép cập nhật hàng loạt vì có thể tác động nhầm linh kiện.",
                            "Ambiguous MfgPN", MessageBoxButtons.OK, MessageBoxIcon.Warning)
            Exit Sub
        End If

        Dim selectedMfgPN As String = Nothing
        For Each pn As String In mfgPns
            selectedMfgPN = pn
            Exit For
        Next

        Dim reason As String = PromptDateChangeReason("Enter the customer approval / business reason for this bulk date override:")
        If reason Is Nothing Then Exit Sub

        Dim confirmText As String =
            "You are changing dates for all active stock rows matching:" & Environment.NewLine &
            "UGPN: " & ugpnValue & Environment.NewLine &
            "MfgPN: " & selectedMfgPN & Environment.NewLine &
            "DateCode: " & dcValue & Environment.NewLine &
            "Ex_DateCode: " & exDate.ToString("yyyy-MM-dd") & Environment.NewLine &
            "DateExpire: " & expireDate.ToString("yyyy-MM-dd") & Environment.NewLine &
            "Reason: " & reason & Environment.NewLine & Environment.NewLine &
            "The old/new dates, user and reason will be written to ComponentID_DateExpire_Log. Continue?"
        If MessageBox.Show(confirmText, "Confirm bulk DateExpire override",
                           MessageBoxButtons.YesNo, MessageBoxIcon.Warning) <> DialogResult.Yes Then Exit Sub

        Try
            Using cn As SqlConnection = Datalayer.GetConnection()
                Using cmd As New SqlCommand("p_UpdateDeteEP_DateEx", cn)
                    cmd.CommandType = CommandType.StoredProcedure
                    cmd.CommandTimeout = 120
                    cmd.Parameters.Add("@UGPN", SqlDbType.NVarChar, 100).Value = ugpnValue
                    cmd.Parameters.Add("@DC", SqlDbType.NVarChar, 20).Value = dcValue
                    cmd.Parameters.Add("@dateEP", SqlDbType.Date).Value = expireDate
                    cmd.Parameters.Add("@dateEX", SqlDbType.Date).Value = exDate
                    cmd.Parameters.Add("@UpdateBy", SqlDbType.NVarChar, 100).Value = Environment.UserName
                    cmd.Parameters.Add("@Reason", SqlDbType.NVarChar, 400).Value = reason
                    cmd.Parameters.Add("@MfgPN", SqlDbType.NVarChar, 100).Value = selectedMfgPN
                    cn.Open()
                    Datalayer.SetOperationReason(cn, reason)
                    Dim result As Object = cmd.ExecuteScalar()
                    Dim rowsUpdated As Integer = If(result Is Nothing OrElse result Is DBNull.Value, 0, Convert.ToInt32(result))
                    cn.Close()
                    hienthi_byDC_UGPN()
                    MessageBox.Show("Bulk date update completed. Rows updated: " & rowsUpdated.ToString(),
                                    "Success", MessageBoxButtons.OK, MessageBoxIcon.Information)
                End Using
            End Using
        Catch ex As Exception
            MessageBox.Show("Không thể cập nhật DateCode/DateExpire:" & Environment.NewLine & ex.Message,
                            "Update error", MessageBoxButtons.OK, MessageBoxIcon.Error)
        End Try
    End Sub

    Private Function PromptDateChangeReason(ByVal prompt As String) As String
        Dim reason As String = Microsoft.VisualBasic.Interaction.InputBox(prompt, "Date change audit").Trim()
        If reason = String.Empty OrElse reason.Length > 200 Then
            MessageBox.Show("Reason must contain 1 to 200 characters. No update was performed.", "Reason required",
                            MessageBoxButtons.OK, MessageBoxIcon.Warning)
            Return Nothing
        End If
        Return reason
    End Function

    Private Sub UpdateDateByDays(ByVal procedureName As String, ByVal daysText As String, ByVal actionDescription As String)
        Dim controlValue As Integer
        Dim days As Integer
        If Not Integer.TryParse(lblID.Text.Trim(), controlValue) OrElse controlValue <= 0 Then
            MessageBox.Show("Search a valid ComponentID/ControlID first.")
            Exit Sub
        End If
        If Not Integer.TryParse(If(daysText, String.Empty).Trim(), days) OrElse days <= 0 Then
            MessageBox.Show("Enter a positive whole number of days.")
            Exit Sub
        End If

        Dim reason As String = PromptDateChangeReason("Enter the approved reason for: " & actionDescription)
        If reason Is Nothing Then Exit Sub
        If MessageBox.Show(actionDescription & " for ControlID " & controlValue.ToString() &
                           " by " & days.ToString() & " day(s)?" & Environment.NewLine &
                           "Reason: " & reason,
                           "Confirm DateExpire adjustment",
                           MessageBoxButtons.YesNo, MessageBoxIcon.Warning) <> DialogResult.Yes Then Exit Sub

        Try
            Using cn As SqlConnection = Datalayer.GetConnection()
                Using cmd As New SqlCommand(procedureName, cn)
                    cmd.CommandType = CommandType.StoredProcedure
                    cmd.Parameters.Add("@date_expect", SqlDbType.Int).Value = days
                    cmd.Parameters.Add("@ControllID", SqlDbType.Int).Value = controlValue
                    cmd.Parameters.Add("@UpdateBy", SqlDbType.NVarChar, 100).Value = Environment.UserName
                    cmd.Parameters.Add("@Reason", SqlDbType.NVarChar, 400).Value = reason
                    cn.Open()
                    Datalayer.SetOperationReason(cn, reason)
                    cmd.ExecuteNonQuery()
                End Using
            End Using
            hienthi(txtComponentID.Text.Trim())
            MessageBox.Show("DateExpire adjusted and audit logged.", "Success",
                            MessageBoxButtons.OK, MessageBoxIcon.Information)
        Catch ex As Exception
            MessageBox.Show("Không thể điều chỉnh DateExpire:" & Environment.NewLine & ex.Message,
                            "Update error", MessageBoxButtons.OK, MessageBoxIcon.Error)
        End Try
    End Sub

    Private Sub txtday_KeyPress(sender As Object, e As KeyPressEventArgs) Handles txtday.KeyPress
        If e.KeyChar = ChrW(Keys.Enter) AndAlso checkbox_auto_01.Checked Then
            UpdateDateByDays("p_UpdateExpectDC", txtday.Text, "Increase DateExpire by days")
            e.Handled = True
        End If
    End Sub

        Private Sub txtMinus_KeyPress(sender As Object, e As KeyPressEventArgs) Handles txtMinus.KeyPress
        If e.KeyChar = ChrW(Keys.Enter) AndAlso checkbox_auto_01.Checked Then
            UpdateDateByDays("p_UpdateExpectDC_Minus", txtMinus.Text, "Decrease DateExpire by days")
            e.Handled = True
        End If
    End Sub

    End Class