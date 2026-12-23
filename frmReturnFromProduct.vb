Imports System.Data.SqlClient
Public Class frmReturnFromProduct
    Dim dsComponentInfo As DataSet
    Dim Mydata As New Datalayer
    Dim ControlID As Integer
    Dim btaPP As New BarTender.ApplicationClass
    Dim BTFormat As BarTender.Format
    Dim MSG As BarTender.Message
    Dim DsUnigenPN As DataSet
    Dim OriginQty As Integer


    Dim connection As SqlConnection
    Dim cmd As SqlCommand

    Dim User_public as String=""

    ' DEV MSL selection is local to this form; the shared WI procedure is unchanged.
    Private devMslCombo As ComboBox
    Private loadedComponent As String = ""
    Private loadedOriginalMsl As String = ""
    Private devMslPn As String = ""
    Private devMslMfgPn As String = ""
    Private devMslWiDefault As String = ""

    Private Function UseDevMslSelection() As Boolean
        Return chkDEV.Checked AndAlso radpcb.Checked
    End Function

    Private Sub InitDevMslCombo()
        If devMslCombo IsNot Nothing Then Return
        devMslCombo = New ComboBox()
        devMslCombo.Name = "cboReturnDevMSL"
        devMslCombo.DropDownStyle = ComboBoxStyle.DropDownList
        devMslCombo.Font = txtMSL.Font
        devMslCombo.Anchor = txtMSL.Anchor
        devMslCombo.Location = txtMSL.Location
        devMslCombo.Width = txtMSL.Width
        devMslCombo.TabIndex = txtMSL.TabIndex
        devMslCombo.Visible = False
        txtMSL.Parent.Controls.Add(devMslCombo)
        devMslCombo.BringToFront()
        AddHandler devMslCombo.SelectedIndexChanged, AddressOf DevMslSelectionChanged
    End Sub

    Private Sub DevMslSelectionChanged(sender As Object, e As EventArgs)
        If UseDevMslSelection() Then
            txtMSL.Text = If(devMslCombo.SelectedItem Is Nothing, "", CStr(devMslCombo.SelectedItem))
        End If
    End Sub

    Private Sub ResetDevMslChoice()
        devMslPn = ""
        devMslMfgPn = ""
        devMslWiDefault = ""
        If devMslCombo Is Nothing Then Return
        devMslCombo.Items.Clear()
        devMslCombo.Enabled = False
        If UseDevMslSelection() Then txtMSL.Text = ""
    End Sub

    Private Function CanonicalDevMsl(value As String) As String
        Select Case If(value, "").Trim().ToUpperInvariant().Replace(" ", "")
            Case "MSL1", "1" : Return "MSL 1"
            Case "MSL2", "2" : Return "MSL 2"
            Case "MSL2A", "2A" : Return "MSL 2a"
            Case "MSL3", "3" : Return "MSL 3"
            Case "MSL4", "4" : Return "MSL 4"
            Case "MSL5", "5" : Return "MSL 5"
            Case "MSL5A", "5A" : Return "MSL 5a"
            Case "MSL6", "6" : Return "MSL 6"
            Case Else : Return ""
        End Select
    End Function

    Private Function LoadDevMslChoices() As Boolean
        InitDevMslCombo()
        ResetDevMslChoice()
        devMslCombo.Visible = True
        txtMSL.Visible = False
        If String.IsNullOrWhiteSpace(loadedComponent) OrElse
           Not String.Equals(loadedComponent, txtComponentID.Text.Trim(), StringComparison.OrdinalIgnoreCase) Then Return False

        Dim pn As String = txtPN.Text.Trim()
        Dim mfg As String = txtMfgPN.Text.Trim()
        If pn.Length = 0 OrElse pn.Length > 50 OrElse mfg.Length = 0 Then Return False
        Dim allowed As New System.Collections.Generic.HashSet(Of String)(StringComparer.OrdinalIgnoreCase)
        Dim matching As New System.Collections.Generic.HashSet(Of String)(StringComparer.OrdinalIgnoreCase)
        Try
            Using cn As SqlConnection = Datalayer.GetConnection1()
                Using cmd As New SqlCommand("SELECT DISTINCT MfgPN, msllevel FROM dbo.TblPNDetail WHERE UnigenPN=@PN AND Approval=1 AND Activated=1", cn)
                    cmd.CommandTimeout = 30
                    cmd.Parameters.Add("@PN", SqlDbType.NVarChar, 50).Value = pn
                    cn.Open()
                    Using rd As SqlDataReader = cmd.ExecuteReader()
                        While rd.Read()
                            Dim level As String = CanonicalDevMsl(Convert.ToString(rd("msllevel")))
                            If level.Length = 0 Then Continue While
                            allowed.Add(level)
                            If String.Equals(Convert.ToString(rd("MfgPN")).Trim(), mfg, StringComparison.OrdinalIgnoreCase) Then matching.Add(level)
                        End While
                    End Using
                End Using
            End Using
            Dim order As String() = {"MSL 1", "MSL 2", "MSL 2a", "MSL 3", "MSL 4", "MSL 5", "MSL 5a", "MSL 6"}
            For Each level As String In order
                If allowed.Contains(level) Then devMslCombo.Items.Add(level)
            Next
            If devMslCombo.Items.Count = 0 Then
                MessageBox.Show("Không có MSL hợp lệ đã phê duyệt trong WI cho UGPN " & pn & ". Vui lòng liên hệ QA.")
                Return False
            End If
            devMslPn = pn
            devMslMfgPn = mfg
            devMslCombo.Enabled = True
            If matching.Count = 1 Then
                For Each level As String In matching
                    devMslWiDefault = level
                Next
                devMslCombo.SelectedItem = devMslWiDefault
            ElseIf devMslCombo.Items.Count = 1 Then
                devMslCombo.SelectedIndex = 0
            Else
                devMslCombo.SelectedIndex = -1 ' Ambiguous or missing exact MfgPN: OP chooses explicitly.
            End If
            Return True
        Catch ex As Exception
            ResetDevMslChoice()
            MessageBox.Show("Không tải được danh sách MSL từ WI: " & ex.Message)
            Return False
        End Try
    End Function

    Private Sub RefreshReturnMslMode(sender As Object, e As EventArgs) Handles chkDEV.CheckedChanged, radpcb.CheckedChanged
        If devMslCombo Is Nothing Then Return
        If UseDevMslSelection() Then
            LoadDevMslChoices()
        Else
            ResetDevMslChoice()
            devMslCombo.Visible = False
            txtMSL.Visible = True
            If String.IsNullOrWhiteSpace(loadedComponent) OrElse
               Not String.Equals(loadedComponent, txtComponentID.Text.Trim(), StringComparison.OrdinalIgnoreCase) Then Return
            If Not radpcb.Checked Then
                txtMSL.Text = GetMSL_FromCloudSafely(txtPN.Text.Trim())
            Else
                txtMSL.Text = GetMSL_FromWI_Safely(txtPN.Text.Trim(), txtMfgPN.Text.Trim(), False)
            End If
        End If
    End Sub

    Private Sub InvalidateDevMslOnMaterialChange(sender As Object, e As EventArgs) Handles txtPN.TextChanged, txtMfgPN.TextChanged
        If devMslCombo Is Nothing OrElse Not UseDevMslSelection() Then Return
        ResetDevMslChoice()
    End Sub

    Private Function ValidateDevMslChoice() As Boolean
        If Not UseDevMslSelection() Then Return True
        If devMslCombo IsNot Nothing AndAlso devMslCombo.Enabled AndAlso
           devMslCombo.SelectedIndex >= 0 AndAlso loadedComponent.Length > 0 AndAlso
           String.Equals(loadedComponent, txtComponentID.Text.Trim(), StringComparison.OrdinalIgnoreCase) AndAlso
           String.Equals(devMslPn, txtPN.Text.Trim(), StringComparison.OrdinalIgnoreCase) AndAlso
           String.Equals(devMslMfgPn, txtMfgPN.Text.Trim(), StringComparison.OrdinalIgnoreCase) Then
            txtMSL.Text = CStr(devMslCombo.SelectedItem)
            Return True
        End If
        MessageBox.Show("Vui lòng scan lại ComponentID và chọn MSL trong danh sách WI trước khi lưu/in.")
        Return False
    End Function
    Private Sub tbnSearch_Click(ByVal sender As System.Object, ByVal e As System.EventArgs) Handles tbnSearch.Click
        Search()
    End Sub
    Private _ParentComponentID As String = ""
    Property ParentComponentID() As String
        Get
            Return _ParentComponentID
        End Get
        Set(ByVal value As String)
            _ParentComponentID = value
        End Set
    End Property

    Private Sub Search()
        Try
            Dim componentId As String = txtComponentID.Text.Trim()
            loadedComponent = ""
            loadedOriginalMsl = ""
            ResetDevMslChoice()

            '========================
            ' 1) Lấy dữ liệu: ưu tiên Product, fallback Reprint
            '========================
            dsComponentInfo = Mydata.GetdsComponentinfoByComponentID_Product(componentId)

            If Not HasRow(dsComponentInfo) Then
                dsComponentInfo = Mydata.GetdsComponentinfoByComponentID_Reprint(componentId)
            End If

            If Not HasRow(dsComponentInfo) Then
                txtComponentID.Focus()
                Return
            End If

            Dim r As DataRow = dsComponentInfo.Tables(0).Rows(0)

            '========================
            ' 2) Đổ dữ liệu ra UI: đúng cột/đúng trường, không thiếu dữ liệu
            '========================
            txtPO.Text = GetStr(r, "PO")
            txtMfgPN.Text = GetStr(r, "MfgPN")
            txtPN.Text = GetStr(r, "UGPN")
            txtMfger.Text = GetStr(r, "Mfger")
            txtLotCode.Text = GetStr(r, "LotCode")
            txtDateCode.Text = GetStr(r, "DateCode")
            txtFirmware.Text = GetStr(r, "FirmWareVersion")
            txtLoc.Text = GetStr(r, "StorageLoc")
            txtCOO.Text = GetStr(r, "COO")
            txtTier.Text = GetStr(r, "TIER")
            txtReceipt_num.Text = GetStr(r, "Receipt_num")

            ' ControlID (đúng kiểu Integer)
            ControlID = GetInt(r, "ControlID", 0)

            ' ParentComponentID
            ParentComponentID = componentId
            loadedComponent = componentId
            loadedOriginalMsl = GetStr(r, "MSL")

            ' Description / Vendor
            txtDescription.Text = GetStr(r, "Description")
            txtvendor.Text = GetStr(r, "Vendor")

            '========================
            ' 3) MSL: giữ đúng flow cũ (radOther -> Cloud, else -> WI)
            '========================
            Dim mslText As String = ""

            If UseDevMslSelection() Then
                If Not LoadDevMslChoices() Then Exit Sub
            ElseIf radOther.Checked = True Then
                mslText = GetMSL_FromCloudSafely(txtPN.Text.Trim())
                txtMSL.Text = mslText
            Else
                mslText = GetMSL_FromWI_Safely(GetStr(r, "UGPN").Trim(), GetStr(r, "MfgPN").Trim(), chkDEV.Checked)

                If String.IsNullOrWhiteSpace(mslText) Then
                    MessageBox.Show("Không tồn tại UGPN:" & txtPN.Text.Trim() &
                                " trong WIsystem, làm ơn liên hệ bộ phận QA để add thêm thông tin mới cho Mã linh kiện này!")
                    txtMSL.Text = ""
                    Exit Sub
                End If

                txtMSL.Text = mslText
            End If

            '========================
            ' 4) RemainingExposure: giữ logic cũ (chỉ lấy khi checkbox bật)
            '========================
            If chkRemainExposure.Checked = True Then
                txtRemainingExposure.Text = GetRemainingExposure_Safely(componentId)
            End If

            txtComponentID.Focus()

        Catch ex As Exception
            MessageBox.Show(ex.Message)
        End Try
    End Sub

    '======================================================
    ' Helper: kiểm tra dataset có row không
    '======================================================
    Private Function HasRow(ds As DataSet) As Boolean
        Return ds IsNot Nothing AndAlso
           ds.Tables IsNot Nothing AndAlso ds.Tables.Count > 0 AndAlso
           ds.Tables(0) IsNot Nothing AndAlso
           ds.Tables(0).Rows IsNot Nothing AndAlso ds.Tables(0).Rows.Count > 0
    End Function

    '======================================================
    ' Helper: lấy string an toàn từ DataRow theo tên cột
    ' - Không crash nếu thiếu cột / DBNull
    ' - Không làm sai trường vì luôn đọc đúng "col"
    '======================================================
    Private Function GetStr(r As DataRow, col As String) As String
        If r Is Nothing OrElse r.Table Is Nothing Then Return ""
        If Not r.Table.Columns.Contains(col) Then Return ""
        If r.IsNull(col) Then Return ""
        Return Convert.ToString(r(col)).Trim()
    End Function

    '======================================================
    ' Helper: lấy int an toàn từ DataRow theo tên cột
    '======================================================
    Private Function GetInt(r As DataRow, col As String, Optional defaultVal As Integer = 0) As Integer
        If r Is Nothing OrElse r.Table Is Nothing Then Return defaultVal
        If Not r.Table.Columns.Contains(col) Then Return defaultVal
        If r.IsNull(col) Then Return defaultVal

        Dim s As String = Convert.ToString(r(col)).Trim()
        Dim n As Integer
        If Integer.TryParse(s, n) Then Return n
        Return defaultVal
    End Function

    '======================================================
    ' MSL - Cloud: gọi Mydata.GetMSLfromCloud, normalize đúng logic
    '======================================================
    Private Function GetMSL_FromCloudSafely(unigenPN As String) As String
        Try
            Dim raw As String = ""
            Try
                raw = Mydata.GetMSLfromCloud(unigenPN)
            Catch
                raw = ""
            End Try

            Return NormalizeMSL(raw)
        Catch ex As Exception
            MessageBox.Show(ex.Message)
            Return ""
        End Try
    End Function

    '======================================================
    ' Normalize MSL
    '======================================================
    Private Function NormalizeMSL(raw As String) As String
        If String.IsNullOrWhiteSpace(raw) Then Return ""

        Dim s As String = raw.Trim().ToUpper()

        If s.StartsWith("2A") Then Return "MSL 2a"
        If s.Contains("5A") Then Return "MSL 5a"

        Select Case s.Substring(0, 1)
            Case "1" : Return "MSL 1"
            Case "2" : Return "MSL 2"
            Case "3" : Return "MSL 3"
            Case "4" : Return "MSL 4"
            Case "5" : Return "MSL 5"
            Case "6" : Return "MSL 6"
            Case Else
                If s.Contains("MANDATORY") Then Return "MSL 6"
                Return raw.Trim()
        End Select
    End Function

    '======================================================
    ' MSL - WI: gọi stored procedure spGetMSL_ComponentID1 đúng chuẩn Using
    '======================================================
    Private Function GetMSL_FromWI_Safely(unigenPN As String, mfgPN As String, isDev As Boolean) As String
        Try
            Using cn As New SqlConnection(Datalayer.GetConnection1().ConnectionString)
                Using cmd As New SqlCommand("spGetMSL_ComponentID1", cn)
                    cmd.CommandType = CommandType.StoredProcedure
                    cmd.CommandTimeout = 60

                    cmd.Parameters.Add(New SqlParameter("@UnigenPN", unigenPN))
                    cmd.Parameters.Add(New SqlParameter("@MfgPN", mfgPN))
                    cmd.Parameters.Add(New SqlParameter("@DEV", If(isDev, 1, 0)))

                    cn.Open()

                    Using rd As SqlDataReader = cmd.ExecuteReader()
                        Dim dt As New DataTable()
                        dt.Load(rd)

                        If dt.Rows.Count > 0 AndAlso dt.Columns.Contains("msllevel") Then
                            Return Convert.ToString(dt.Rows(0)("msllevel")).Trim()
                        End If
                    End Using
                End Using
            End Using

            Return ""
        Catch

            Return ""
        End Try
    End Function

    '======================================================
    ' RemainingExposure - US: SP_Get_ComponentExposure_Old
    '======================================================
    Private Function GetRemainingExposure_Safely(componentId As String) As String
        Try
            Using cn As New SqlConnection(Datalayer.GetConnectionUS().ConnectionString)
                Using cmd As New SqlCommand("SP_Get_ComponentExposure_Old", cn)
                    cmd.CommandType = CommandType.StoredProcedure
                    cmd.CommandTimeout = 60

                    cmd.Parameters.Add(New SqlParameter("@ComponentID", componentId))

                    cn.Open()
                    Using rd As SqlDataReader = cmd.ExecuteReader()
                        Dim dt As New DataTable()
                        dt.Load(rd)

                        If dt.Rows.Count > 0 AndAlso dt.Columns.Contains("RemainingExposure") Then
                            Return Convert.ToString(dt.Rows(0)("RemainingExposure")).Trim()
                        End If
                    End Using
                End Using
            End Using

            Return ""
        Catch
            Return ""
        End Try
    End Function


    'Private Sub Search()
    '    Try
    '        dsComponentInfo = Mydata.GetdsComponentinfoByComponentID_Product(txtComponentID.Text.Trim)

    '        If dsComponentInfo.Tables(0).Rows.Count > 0 Then

    '            If dsComponentInfo.Tables(0).Rows(0).IsNull("PO") Then
    '                txtPO.Text = ""
    '            Else
    '                txtPO.Text = dsComponentInfo.Tables(0).Rows(0)("PO")
    '            End If

    '            If dsComponentInfo.Tables(0).Rows(0).IsNull("PO") Then
    '                txtPO.Text = ""
    '            Else
    '                txtPO.Text = dsComponentInfo.Tables(0).Rows(0)("PO")
    '            End If

    '            If dsComponentInfo.Tables(0).Rows(0).IsNull("MfgPN") Then
    '                txtMfgPN.Text = ""
    '            Else
    '                txtMfgPN.Text = dsComponentInfo.Tables(0).Rows(0)("MfgPN")
    '            End If

    '            If dsComponentInfo.Tables(0).Rows(0).IsNull("UGPN") Then
    '                txtPN.Text = ""
    '            Else
    '                txtPN.Text = dsComponentInfo.Tables(0).Rows(0)("UGPN")
    '            End If

    '            If dsComponentInfo.Tables(0).Rows(0).IsNull("Mfger") Then
    '                txtMfger.Text = ""
    '            Else
    '                txtMfger.Text = dsComponentInfo.Tables(0).Rows(0)("Mfger")
    '            End If

    '            If dsComponentInfo.Tables(0).Rows(0).IsNull("LotCode") Then
    '                txtLotCode.Text = ""
    '            Else
    '                txtLotCode.Text = dsComponentInfo.Tables(0).Rows(0)("LotCode")
    '            End If

    '            If dsComponentInfo.Tables(0).Rows(0).IsNull("DateCode") Then
    '                txtDateCode.Text = ""
    '            Else
    '                txtDateCode.Text = dsComponentInfo.Tables(0).Rows(0)("DateCode")
    '            End If
    '            If dsComponentInfo.Tables(0).Rows(0).IsNull("FirmWareVersion") Then
    '                txtFirmware.Text = ""
    '            Else
    '                txtFirmware.Text = dsComponentInfo.Tables(0).Rows(0)("FirmWareVersion")
    '            End If

    '            'If dsComponentInfo.Tables(0).Rows(0).IsNull("QtyPerPackage") Then
    '            '    txtQtyPackage.Text = ""
    '            '    txtOriginQty.Text = ""
    '            'Else
    '            '    OriginQty = dsComponentInfo.Tables(0).Rows(0)("QtyPerPackage")
    '            '    txtQtyPackage.Text = dsComponentInfo.Tables(0).Rows(0)("QtyPerPackage")
    '            '    txtOriginQty.Text = dsComponentInfo.Tables(0).Rows(0)("QtyPerPackage")
    '            'End If

    '            If dsComponentInfo.Tables(0).Rows(0).IsNull("StorageLoc") Then
    '                txtLoc.Text = ""
    '            Else
    '                txtLoc.Text = dsComponentInfo.Tables(0).Rows(0)("StorageLoc")
    '            End If

    '            If dsComponentInfo.Tables(0).Rows(0).IsNull("ControlID") Then
    '                ControlID = 0
    '            Else
    '                ControlID = dsComponentInfo.Tables(0).Rows(0)("ControlID")
    '            End If

    '            If dsComponentInfo.Tables(0).Rows(0).IsNull("COO") Then
    '                txtCOO.Text = ""
    '            Else
    '                txtCOO.Text = dsComponentInfo.Tables(0).Rows(0)("COO")
    '            End If

    '            If dsComponentInfo.Tables(0).Rows(0).IsNull("TIER") Then
    '                txtTier.Text = ""
    '            Else
    '                txtTier.Text = dsComponentInfo.Tables(0).Rows(0)("TIER")
    '            End If
    '            If dsComponentInfo.Tables(0).Rows(0).IsNull("Receipt_num") Then
    '                txtReceipt_num.Text = ""
    '            Else
    '                txtReceipt_num.Text = dsComponentInfo.Tables(0).Rows(0)("Receipt_num")
    '            End If

    '            ParentComponentID = txtComponentID.Text

    '            txtDescription.Text = IIf(dsComponentInfo.Tables(0).Rows(0).IsNull("Description"), "", dsComponentInfo.Tables(0).Rows(0)("Description"))
    '            txtvendor.Text = IIf(dsComponentInfo.Tables(0).Rows(0).IsNull("Vendor"), "", dsComponentInfo.Tables(0).Rows(0)("Vendor"))
    '            Dim MSL As String = ""
    '            Dim RemainingExposure As String = ""

    '            If radOther.Checked = True Then
    '                Try
    '                    '' Dim dsMSL As DataSet = Mydata.dsGetMSLFromOracleAgile(txtPN.Text)
    '                    Dim MYCurrentMSL As String = ""
    '                    'If dsMSL.Tables(0).Rows.Count > 0 Then
    '                    '    MYMSL = IIf(dsMSL.Tables(0).Rows(0).IsNull("MSL"), "", dsMSL.Tables(0).Rows(0)("MSL")).ToString.Trim.ToUpper
    '                    '    '  MessageBox.Show(MSL)
    '                    'End If
    '                    Try
    '                        MYCurrentMSL = Mydata.GetMSLfromCloud(txtPN.Text)

    '                    Catch ex As Exception

    '                    End Try
    '                    If MYCurrentMSL.Length > 0 Then
    '                        Select Case MYCurrentMSL.Trim.Substring(0, 2).ToUpper()
    '                            Case "2A"
    '                                MSL = "MSL 2a"

    '                            Case MSL.Trim.Contains("5A")
    '                                MSL = "MSL 5a"
    '                            Case Else

    '                                Select Case MYCurrentMSL.Trim.Substring(0, 1)
    '                                    Case "1"
    '                                        MSL = "MSL 1"
    '                                    Case "2"
    '                                        MSL = "MSL 2"

    '                                    Case "3"
    '                                        MSL = "MSL 3"

    '                                    Case "4"
    '                                        MSL = "MSL 4"

    '                                    Case "5"
    '                                        MSL = "MSL 5"

    '                                    Case "6"
    '                                        MSL = "MSL 6"
    '                                    Case Else

    '                                        If MYCurrentMSL.Trim.ToUpper.Contains("MANDATORY") Then
    '                                            MSL = "MSL 6"
    '                                        Else
    '                                            MSL = MYCurrentMSL
    '                                        End If
    '                                End Select
    '                        End Select
    '                    End If

    '                    txtMSL.Text = MSL

    '                Catch ex As Exception
    '                    MessageBox.Show(ex.Message.ToString)
    '                End Try

    '            Else
    '                Try
    '                    Dim status As String = ""
    '                    connection = New SqlConnection(Datalayer.GetConnection1().ConnectionString)
    '                    cmd = New SqlCommand("spGetMSL_ComponentID1", connection)
    '                    cmd.CommandType = System.Data.CommandType.StoredProcedure
    '                    connection.Open()
    '                    cmd.Parameters.Add(New SqlParameter("@UnigenPN", dsComponentInfo.Tables(0).Rows(0)("UGPN").Trim()))
    '                    cmd.Parameters.Add(New SqlParameter("@MfgPN", dsComponentInfo.Tables(0).Rows(0)("MfgPN").Trim()))
    '                    If chkDEV.Checked = True Then
    '                        cmd.Parameters.Add(New SqlParameter("@DEV", 1))
    '                    Else
    '                        cmd.Parameters.Add(New SqlParameter("@DEV", 0))
    '                    End If
    '                    Dim dt_ As DataTable = New DataTable()
    '                    dt_.Load(cmd.ExecuteReader())
    '                    connection.Dispose()
    '                    connection.Close()

    '                    If dt_.Rows.Count > 0 Then
    '                        MSL = dt_.Rows(0)("msllevel").ToString().Trim()
    '                        txtMSL.Text = MSL

    '                    Else
    '                        MessageBox.Show("Không tồn tại UGPN:" + txtPN.Text.Trim() + " trong WIsystem, làm ơn liên hệ mới bộ phận QA để add thêm thông tin mới cho Mã linh kiện này!")
    '                        MSL = ""
    '                        Return

    '                    End If

    '                Catch ex As Exception

    '                End Try

    '            End If

    '            ' Get RemainingExposure 

    '            If chkRemainExposure.Checked = True Then
    '                ' ParentComponentID = txtComponentID.Text
    '                Try
    '                    Dim status As String = ""
    '                    connection = New SqlConnection(Datalayer.GetConnectionUS().ConnectionString)
    '                    cmd = New SqlCommand("SP_Get_ComponentExposure_Old", connection)
    '                    cmd.CommandType = System.Data.CommandType.StoredProcedure
    '                    connection.Open()
    '                    cmd.Parameters.Add(New SqlParameter("@ComponentID", txtComponentID.Text.Trim))
    '                    Dim dt_us As DataTable = New DataTable()
    '                    dt_us.Load(cmd.ExecuteReader())
    '                    connection.Dispose()
    '                    connection.Close()

    '                    If dt_us.Rows.Count > 0 Then
    '                        RemainingExposure = dt_us.Rows(0)("RemainingExposure").ToString().Trim()
    '                        txtRemainingExposure.Text = RemainingExposure

    '                    Else
    '                        RemainingExposure = ""
    '                    End If
    '                Catch ex As Exception

    '                End Try
    '            Else
    '                'ParentComponentID = ""
    '            End If
    '            'End RemainingExposure 

    '            'ParentComponentID = ""
    '            'txtComponentID.Text = ""
    '            txtComponentID.Focus()
    '        Else
    '            dsComponentInfo = Mydata.GetdsComponentinfoByComponentID_Reprint(txtComponentID.Text.Trim) 'get inform from oldtable
    '            If dsComponentInfo.Tables(0).Rows.Count > 0 Then

    '                If dsComponentInfo.Tables(0).Rows(0).IsNull("PO") Then
    '                    txtPO.Text = ""
    '                Else
    '                    txtPO.Text = dsComponentInfo.Tables(0).Rows(0)("PO")
    '                End If

    '                If dsComponentInfo.Tables(0).Rows(0).IsNull("PO") Then
    '                    txtPO.Text = ""
    '                Else
    '                    txtPO.Text = dsComponentInfo.Tables(0).Rows(0)("PO")
    '                End If

    '                If dsComponentInfo.Tables(0).Rows(0).IsNull("MfgPN") Then
    '                    txtMfgPN.Text = ""
    '                Else
    '                    txtMfgPN.Text = dsComponentInfo.Tables(0).Rows(0)("MfgPN")
    '                End If

    '                If dsComponentInfo.Tables(0).Rows(0).IsNull("UGPN") Then
    '                    txtPN.Text = ""
    '                Else
    '                    txtPN.Text = dsComponentInfo.Tables(0).Rows(0)("UGPN")
    '                End If

    '                If dsComponentInfo.Tables(0).Rows(0).IsNull("Mfger") Then
    '                    txtMfger.Text = ""
    '                Else
    '                    txtMfger.Text = dsComponentInfo.Tables(0).Rows(0)("Mfger")
    '                End If

    '                If dsComponentInfo.Tables(0).Rows(0).IsNull("LotCode") Then
    '                    txtLotCode.Text = ""
    '                Else
    '                    txtLotCode.Text = dsComponentInfo.Tables(0).Rows(0)("LotCode")
    '                End If

    '                If dsComponentInfo.Tables(0).Rows(0).IsNull("DateCode") Then
    '                    txtDateCode.Text = ""
    '                Else
    '                    txtDateCode.Text = dsComponentInfo.Tables(0).Rows(0)("DateCode")
    '                End If
    '                If dsComponentInfo.Tables(0).Rows(0).IsNull("FirmWareVersion") Then
    '                    txtFirmware.Text = ""
    '                Else
    '                    txtFirmware.Text = dsComponentInfo.Tables(0).Rows(0)("FirmWareVersion")
    '                End If

    '                'If dsComponentInfo.Tables(0).Rows(0).IsNull("QtyPerPackage") Then
    '                '    txtQtyPackage.Text = ""
    '                '    txtOriginQty.Text = ""
    '                'Else
    '                '    OriginQty = dsComponentInfo.Tables(0).Rows(0)("QtyPerPackage")
    '                '    txtQtyPackage.Text = dsComponentInfo.Tables(0).Rows(0)("QtyPerPackage")
    '                '    txtOriginQty.Text = dsComponentInfo.Tables(0).Rows(0)("QtyPerPackage")
    '                'End If

    '                If dsComponentInfo.Tables(0).Rows(0).IsNull("StorageLoc") Then
    '                    txtLoc.Text = ""
    '                Else
    '                    txtLoc.Text = dsComponentInfo.Tables(0).Rows(0)("StorageLoc")
    '                End If

    '                If dsComponentInfo.Tables(0).Rows(0).IsNull("ControlID") Then
    '                    ControlID = 0
    '                Else
    '                    ControlID = dsComponentInfo.Tables(0).Rows(0)("ControlID")
    '                End If

    '                If dsComponentInfo.Tables(0).Rows(0).IsNull("COO") Then
    '                    txtCOO.Text = ""
    '                Else
    '                    txtCOO.Text = dsComponentInfo.Tables(0).Rows(0)("COO")
    '                End If

    '                If dsComponentInfo.Tables(0).Rows(0).IsNull("TIER") Then
    '                    txtTier.Text = ""
    '                Else
    '                    txtTier.Text = dsComponentInfo.Tables(0).Rows(0)("TIER")
    '                End If

    '                If dsComponentInfo.Tables(0).Rows(0).IsNull("Receipt_num") Then
    '                    txtReceipt_num.Text = ""
    '                Else
    '                    txtReceipt_num.Text = dsComponentInfo.Tables(0).Rows(0)("Receipt_num")
    '                End If

    '                ParentComponentID = txtComponentID.Text
    '                txtDescription.Text = IIf(dsComponentInfo.Tables(0).Rows(0).IsNull("Description"), "", dsComponentInfo.Tables(0).Rows(0)("Description"))
    '                txtvendor.Text = IIf(dsComponentInfo.Tables(0).Rows(0).IsNull("Vendor"), "", dsComponentInfo.Tables(0).Rows(0)("Vendor"))

    '                Dim MSL As String = ""
    '                Dim RemainingExposure As String = ""

    '                If radOther.Checked = True Then

    '                    Try
    '                        '' Dim dsMSL As DataSet = Mydata.dsGetMSLFromOracleAgile(txtPN.Text)
    '                        'If dsMSL.Tables(0).Rows.Count > 0 Then
    '                        '    MYMSL = IIf(dsMSL.Tables(0).Rows(0).IsNull("MSL"), "", dsMSL.Tables(0).Rows(0)("MSL")).ToString.Trim.ToUpper
    '                        '    '  MessageBox.Show(MSL)
    '                        'End If
    '                        Dim MYCurrentMSL As String = ""

    '                        Try
    '                            MYCurrentMSL = Mydata.GetMSLfromCloud(txtPN.Text)

    '                        Catch ex As Exception

    '                        End Try

    '                        If MYCurrentMSL.Length > 0 Then

    '                            Select Case MYCurrentMSL.Trim.Substring(0, 2)

    '                                Case "2A"
    '                                    MSL = "MSL 2a"

    '                                Case MSL.Trim.Contains("5A")
    '                                    MSL = "MSL 5a"
    '                                Case Else

    '                                    Select Case MYCurrentMSL.Trim.Substring(0, 1)
    '                                        Case "1"
    '                                            MSL = "MSL 1"
    '                                        Case "2"
    '                                            MSL = "MSL 2"

    '                                        Case "3"
    '                                            MSL = "MSL 3"

    '                                        Case "4"
    '                                            MSL = "MSL 4"

    '                                        Case "5"
    '                                            MSL = "MSL 5"

    '                                        Case "6"
    '                                            MSL = "MSL 6"
    '                                        Case Else

    '                                            If MYCurrentMSL.Trim.ToUpper.Contains("MANDATORY") Then
    '                                                MSL = "MSL 6"
    '                                            Else
    '                                                MSL = MYCurrentMSL
    '                                            End If

    '                                    End Select
    '                            End Select
    '                        End If

    '                        txtMSL.Text = MSL

    '                    Catch ex As Exception
    '                        MessageBox.Show(ex.Message.ToString)
    '                    End Try
    '                Else ' lay MSL tu WI

    '                    Try
    '                        Dim status As String = ""
    '                        connection = New SqlConnection(Datalayer.GetConnection1().ConnectionString)
    '                        cmd = New SqlCommand("spGetMSL_ComponentID1", connection)
    '                        cmd.CommandType = System.Data.CommandType.StoredProcedure
    '                        connection.Open()
    '                        cmd.Parameters.Add(New SqlParameter("@UnigenPN", dsComponentInfo.Tables(0).Rows(0)("UGPN").Trim()))
    '                        cmd.Parameters.Add(New SqlParameter("@MfgPN", dsComponentInfo.Tables(0).Rows(0)("MfgPN").Trim()))
    '                        If chkDEV.Checked = True Then
    '                            cmd.Parameters.Add(New SqlParameter("@DEV", 1))
    '                        Else
    '                            cmd.Parameters.Add(New SqlParameter("@DEV", 0))
    '                        End If
    '                        Dim dt_ As DataTable = New DataTable()
    '                        dt_.Load(cmd.ExecuteReader())
    '                        connection.Dispose()
    '                        connection.Close()

    '                        If dt_.Rows.Count > 0 Then
    '                            MSL = dt_.Rows(0)("msllevel").ToString().Trim()
    '                            txtMSL.Text = MSL

    '                        Else
    '                            MessageBox.Show("Không tồn tại UGPN:" + txtPN.Text.Trim() + " trong WIsystem, làm ơn liên hệ mới bộ phận QA để add thêm thông tin mới cho Mã linh kiện này!")
    '                            MSL = ""
    '                            Return

    '                        End If

    '                    Catch ex As Exception

    '                    End Try

    '                End If

    '                If chkRemainExposure.Checked = True Then
    '                    ' Get RemainingExposure 
    '                    'ParentComponentID = txtComponentID.Text
    '                    Try
    '                        Dim status As String = ""
    '                        connection = New SqlConnection(Datalayer.GetConnectionUS().ConnectionString)
    '                        cmd = New SqlCommand("SP_Get_ComponentExposure_Old", connection)
    '                        cmd.CommandType = System.Data.CommandType.StoredProcedure
    '                        connection.Open()
    '                        cmd.Parameters.Add(New SqlParameter("@ComponentID", txtComponentID.Text.Trim))
    '                        Dim dt_us As DataTable = New DataTable()
    '                        dt_us.Load(cmd.ExecuteReader())
    '                        connection.Dispose()
    '                        connection.Close()

    '                        If dt_us.Rows.Count > 0 Then
    '                            RemainingExposure = dt_us.Rows(0)("RemainingExposure").ToString().Trim()
    '                            txtRemainingExposure.Text = RemainingExposure

    '                        Else
    '                            RemainingExposure = ""
    '                        End If
    '                    Catch ex As Exception

    '                    End Try
    '                    'End RemainingExposure 
    '                Else
    '                    'ParentComponentID = ""
    '                End If
    '                'txtComponentID.Text = ""
    '                txtComponentID.Focus()
    '            Else
    '                'ParentComponentID = ""
    '            End If
    '        End If
    '    Catch ex As Exception
    '        MessageBox.Show(ex.Message)

    '    End Try

    'End Sub


    Private Sub txtComponentID_KeyPress(ByVal sender As System.Object, ByVal e As System.Windows.Forms.KeyPressEventArgs) Handles txtComponentID.KeyPress
        If (Asc(e.KeyChar)) = Keys.Enter Then
            Search()
        End If
    End Sub
    Private Function Validation() As Boolean

        If txtPO.Text.Trim = "" Then
            MessageBox.Show("Missing PO#!")

            txtPO.Focus()
            Return False
            Exit Function
        End If

        If txtMfgPN.Text.Trim = "" Then
            MessageBox.Show("Missing Manufacturer's Part Number!")

            txtMfgPN.Focus()
            Return False
            Exit Function
        End If
        If txtPN.Text.Trim = "" Then
            MessageBox.Show("Missing Unigen Part Number!")

            txtPN.Focus()
            Return False
            Exit Function
        End If
        If txtMfger.Text.Trim = "" Then
            MessageBox.Show("Missing Manufacturer Name!")

            txtMfger.Focus()
            Return False
            Exit Function
        End If
        If txtLotCode.Text.Trim = "" Then
            MessageBox.Show("Missing Manufacturer Lot Code!")

            txtLotCode.Focus()
            Return False
            Exit Function
        End If
        If txtDateCode.Text.Trim = "" Then
            MessageBox.Show("Missing Manufacturer Date Code!")

            txtDateCode.Focus()
            Return False
            Exit Function
        End If

        If txtFirmware.Text = "" Then

        End If
        If txtQtyPackage.Text = "" Then
            MessageBox.Show("Missing Qty per Package!")
            txtQtyPackage.Focus()
            Return False
            Exit Function
        End If


        If Not IsNumeric(txtQtyPackage.Text.Trim) Then
            MessageBox.Show("Qty per Package has to be an numeric integer number!")
            txtQtyPackage.Text = ""
            txtQtyPackage.Focus()
            Return False
            Exit Function
        End If

        If (CType(txtQtyPackage.Text.Trim, Single) - CType(txtQtyPackage.Text.Trim, Integer)) <> 0 Then
            MessageBox.Show("Qty per Package has to be an numeric intrger number!")

            txtQtyPackage.Focus()
            Return False
            Exit Function
        ElseIf CType(txtQtyPackage.Text.Trim, Single) < 0 Then
            MessageBox.Show("Qty per Package has to be a positive numeric integer!")

            txtQtyPackage.Focus()
            Return False
            Exit Function
        End If


        If txtCOO.Text.Trim = "" Then
            MessageBox.Show("Missing Country Original !")

            txtCOO.Focus()
            Return False
            Exit Function

        End If

        Return True

    End Function
    Private Sub CleanUp()

        If chkpo.Checked = False Then
            txtPO.Text = ""
        End If

        If ChkMfgPN.Checked = False Then
            txtMfgPN.Text = ""
        End If

        If ChkUnigenPN.Checked = False Then
            txtPN.Text = ""
        End If

        If ChkMfger.Checked = False Then
            txtMfger.Text = ""
        End If
        If chkLotCode.Checked = False Then
            txtLotCode.Text = ""
        End If

        If chkDateCode.Checked = False Then
            txtDateCode.Text = ""
        End If

        If ChkQty.Checked = False Then
            txtQtyPackage.Text = ""
        End If

        If chkLoc.Checked = False Then
            txtLoc.Text = ""
        End If


        If ChkCOO.Checked = False Then
            txtCOO.Text = ""
        End If

        txtFirmware.Text = ""

        txtComponentID.Text = ""
    End Sub
    Dim HF As String = ""

    Private Sub getInforHF_FromWI(ByVal PN As String, ByVal MfgPN As String)
        'Jerry add check HF
        Try
            Dim status As String = ""
            connection = New SqlConnection(Datalayer.GetConnection1().ConnectionString)
            cmd = New SqlCommand("spGetMSL_ComponentID1", connection)
            cmd.CommandType = System.Data.CommandType.StoredProcedure
            connection.Open()
            cmd.Parameters.Add(New SqlParameter("@UnigenPN", PN.Trim()))
            cmd.Parameters.Add(New SqlParameter("@MfgPN", MfgPN.Trim()))
            If chkDEV.Checked = True Then
                cmd.Parameters.Add(New SqlParameter("@DEV", 1))
            Else
                cmd.Parameters.Add(New SqlParameter("@DEV", 0))
            End If
            Dim dt_ As DataTable = New DataTable()
            dt_.Load(cmd.ExecuteReader())
            connection.Dispose()
            connection.Close()

            If dt_.Rows.Count > 0 Then
                If dt_.Rows(0)("hf").ToString().Trim() = "1" Then
                    HF = "HF"
                Else
                    HF = ""
                End If
            Else
                HF = ""
            End If

        Catch ex As Exception

        End Try
        'end check HF
    End Sub



    Private Sub Save()
        If Not ValidateDevMslChoice() Then Return
        Dim reason As String = "Return ComponentID from product and print labels."
        If UseDevMslSelection() Then
            reason &= " DEV MSL: parent=" & loadedComponent & "; previous=" & loadedOriginalMsl &
                      "; WI exact=" & devMslWiDefault & "; selected=" & txtMSL.Text.Trim()
        End If
        Using scope As IDisposable = Datalayer.BeginAuditOperation(reason)
            SaveCore()
        End Using
    End Sub

    Private Sub SaveCore()
        If Validation() <> True Then Exit Sub
        Dim areaValue As String =
        If(radSPL.Checked, "SPL",
           If(radRTN.Checked, "RTN",
              If(radRCV.Checked, "RCV", "")))
        Dim numberOfLabels As Integer = CInt(nudCopiesOfLabel.Value)
        Dim numberOfSerialized As Integer = CInt(NudSerializedLabel.Value)

        ' Parse số lượng theo đúng type Integer (không lệch dữ liệu)
        Dim qtyPerPackage As Integer = ParseIntSafe(txtQtyPackage.Text)
        Dim dev As Integer = If(chkDEV.Checked, 1, 0)
        Dim selectedDevMsl As String = If(UseDevMslSelection(), SafeTrim(txtMSL.Text), "")

        Dim dsControlID As DataSet = Nothing

        Try
            '========================================================
            ' 1) INSERT Component (GỌI BẰNG NAMED ARGUMENTS - không lệch)
            '========================================================
            dsControlID = Mydata.InsertNewComponent2_fromproduct(
            DEV:=dev,
            NoOfPackages:=numberOfSerialized,
            QtyPerPackage:=qtyPerPackage,
            PO:=SafeUpper(txtPO.Text),
            UGPN:=SafeTrim(txtPN.Text),
            MfgPN:=SafeTrim(txtMfgPN.Text),
            Mfger:=SafeTrim(txtMfger.Text),
            LotCode:=SafeTrim(txtLotCode.Text),
            DateCode:=SafeTrim(txtDateCode.Text),
            FirmWare:=SafeTrim(txtFirmware.Text),
            UserName:=SafeUpper(lblUser.Text),
            Loc:=SafeUpper(txtLoc.Text),
            ParentComponentID:=SafeTrim(ParentComponentID),
            MSL:=If(UseDevMslSelection(), selectedDevMsl, SafeTrim(txtMSL.Text)),
            Tier:=SafeUpper(txtTier.Text),
            Receipt_num:=SafeTrim(txtReceipt_num.Text),
            COO:=SafeUpper(txtCOO.Text),
            DESC:=SafeTrim(txtDescription.Text),
            Vendor:=SafeTrim(txtvendor.Text),
            Area:=areaValue
        )

            If dsControlID Is Nothing OrElse dsControlID.Tables.Count = 0 OrElse dsControlID.Tables(0).Rows.Count = 0 Then
                Throw New Exception("InsertNewComponent2_fromproduct không trả về dữ liệu dsControlID.")
            End If

            If UseDevMslSelection() Then
                For Each savedRow As DataRow In dsControlID.Tables(0).Rows
                    If Not String.Equals(GetStr(savedRow, "MSL"), selectedDevMsl, StringComparison.OrdinalIgnoreCase) Then
                        Throw New InvalidOperationException("MSL lưu SQL không khớp MSL đã chọn. Dừng in; ComponentID có thể đã được tạo, vui lòng liên hệ IT.")
                    End If
                Next
            End If

            '========================================================
            ' 2) Insert MDS (Remaining Exposure) nếu cần
            '========================================================
            If chkRemainExposure.Checked = True Then
                Try
                    Dim ugpnInserted As String = Convert.ToString(dsControlID.Tables(0).Rows(0)("UGPN")).Trim()
                    Dim componentIdNew As String = Convert.ToString(dsControlID.Tables(0).Rows(0)("ComponentID")).Trim()

                    Using cnUS As New SqlConnection(Datalayer.GetConnectionUS().ConnectionString)
                        Using cmdUS As New SqlCommand("SP_Get_ComponentExposure_Old_Insert", cnUS)
                            cmdUS.CommandType = CommandType.StoredProcedure
                            cmdUS.CommandTimeout = 60

                            cmdUS.Parameters.Add("@ComponentID", SqlDbType.NVarChar, 50).Value = SafeTrim(ParentComponentID)
                            cmdUS.Parameters.Add("@Ugpn", SqlDbType.NVarChar, 50).Value = ugpnInserted
                            cmdUS.Parameters.Add("@ComponentID_New", SqlDbType.NVarChar, 50).Value = componentIdNew

                            cnUS.Open()
                            cmdUS.ExecuteNonQuery() ' SP insert => ExecuteNonQuery
                        End Using
                    End Using
                Catch ex As Exception
                    If Not Datalayer.TryRecordAuditFailure("frmReturnFromProduct operation error (may be partial)", Nothing, ex) Then MessageBox.Show("Failure audit could not be saved.")
                    MessageBox.Show(ex.Message)
                End Try
            End If

            '========================================================
            ' 3) Chuẩn bị dữ liệu in tem (tối ưu: tính MSL 1 lần nếu radpcb)
            '========================================================
            Dim path As String = System.IO.Path.Combine(Application.StartupPath, "componentID.btw")
            BTFormat = btaPP.Formats.Open(path)
            Dim TwoD As String = ""
            ' Customer
            Dim cust As String = SafeUpper(txtCustomer.Text)
            ' Nếu radpcb => lấy MSL từ WI (chỉ 1 lần), tránh gọi trong mỗi tem
            Dim mslForPrint As String = ""
            If UseDevMslSelection() Then
                mslForPrint = selectedDevMsl
            ElseIf radOther.Checked = True Then
                mslForPrint = SafeTrim(txtMSL.Text)
            ElseIf radpcb.Checked = True Then
                ' Lấy thông tin từ row đầu (vì PN/MfgPN thường giống nhau theo lô)
                Dim firstRow As DataRow = dsControlID.Tables(0).Rows(0)
                Dim pn0 As String = Convert.ToString(firstRow("UGPN")).Trim()
                Dim mfgpn0 As String = Convert.ToString(firstRow("MfgPN")).Trim()

                mslForPrint = GetMSL_FromWI_Safely(pn0, mfgpn0, chkDEV.Checked)
                If String.IsNullOrWhiteSpace(mslForPrint) Then
                    MessageBox.Show("Không tồn tại UGPN:" & txtPN.Text.Trim() & " trong WIsystem, vui lòng liên hệ QA để add thêm thông tin MSL!")
                    Exit Sub
                End If
            End If

            '========================================================
            ' 4) In tem
            '========================================================
            For Each myRow As DataRow In dsControlID.Tables(0).Rows
                Dim componentId As String = Convert.ToString(myRow("ComponentID")).Trim()
                Dim qtyPerPackStr As String = Convert.ToString(myRow("QtyPerPackage")).Trim()
                Dim pn As String = Convert.ToString(myRow("UGPN")).Trim()
                Dim lotCode As String = Convert.ToString(myRow("LotCode")).Trim()
                Dim loc As String = Convert.ToString(myRow("StorageLoc")).Trim()
                Dim mfgpn As String = Convert.ToString(myRow("MfgPN")).Trim()
                Dim dateCode As String = Convert.ToString(myRow("DateCode")).Trim()
                Dim myTier As String = If(myRow.IsNull("TIER"), "", Convert.ToString(myRow("TIER")).Trim())
                Dim mslRow As String = mslForPrint

                TwoD = componentId & "P" & pn & "Q" & qtyPerPackStr.ToString()


                ' getInforHF_FromWI 
                getInforHF_FromWI(pn, mfgpn)

                For reptCnt As Integer = 0 To numberOfLabels - 1
                    ' SEQ: giữ đúng bản chất 
                    Dim seq As String = ((reptCnt + 1).ToString() & "/" & numberOfLabels.ToString())

                    BTFormat.SetNamedSubStringValue("UnigenPN", pn)
                    BTFormat.SetNamedSubStringValue("ComponentID", componentId)
                    BTFormat.SetNamedSubStringValue("Description", mfgpn) ' giữ đúng như code cũ (Description đang set = MfgPN)
                    BTFormat.SetNamedSubStringValue("StorageLoc", loc)
                    BTFormat.SetNamedSubStringValue("QtyPerPack", qtyPerPackStr)
                    BTFormat.SetNamedSubStringValue("LotCode", lotCode)
                    BTFormat.SetNamedSubStringValue("DateCode", dateCode)
                    BTFormat.SetNamedSubStringValue("Customer", cust)
                    BTFormat.SetNamedSubStringValue("SEQ", seq)

                    BTFormat.SetNamedSubStringValue("MSL", mslRow)
                    BTFormat.SetNamedSubStringValue("HF", HF)
                    BTFormat.SetNamedSubStringValue("2D", TwoD)
                    ' AREA
                    If radSPL.Checked Then
                        BTFormat.SetNamedSubStringValue("AREA", "SPL")
                    ElseIf radRTN.Checked Then
                        BTFormat.SetNamedSubStringValue("AREA", "RTN")
                    Else
                        BTFormat.SetNamedSubStringValue("AREA", "")
                    End If

                    ' ESDS
                    If myRow.IsNull("ESDS") OrElse Convert.ToInt32(myRow("ESDS")) = 0 Then
                        BTFormat.SetNamedSubStringValue("ESDS", "")
                    Else
                        BTFormat.SetNamedSubStringValue("ESDS", "ESDS")
                    End If

                    ' None_InSpection
                    If myRow.IsNull("None_InSpection") Then
                        BTFormat.SetNamedSubStringValue("None_InSpection", "")
                    ElseIf Convert.ToInt32(myRow("None_InSpection")) = 1 Then
                        BTFormat.SetNamedSubStringValue("None_InSpection", "Non-Insp")
                    Else
                        BTFormat.SetNamedSubStringValue("None_InSpection", "")
                    End If

                    BTFormat.PrintOut()
                Next
            Next

        Catch ex As Exception
            If Not Datalayer.TryRecordAuditFailure("frmReturnFromProduct operation error (may be partial)", Nothing, ex) Then MessageBox.Show("Failure audit could not be saved.")
            MessageBox.Show(ex.Message)

        Finally
            '========================================================
            ' 5) Cleanup BarTender COM an toàn
            '========================================================
            Try
                If BTFormat IsNot Nothing Then
                    BTFormat.Close(BarTender.BtSaveOptions.btDoNotSaveChanges)
                    System.Runtime.InteropServices.Marshal.FinalReleaseComObject(BTFormat)
                    BTFormat = Nothing
                End If
            Catch
            End Try

            CleanUp()
        End Try
    End Sub

    '========================
    ' Helpers: chuẩn hóa text
    '========================
    Private Function SafeTrim(s As String) As String
        Return If(s, "").Trim()
    End Function

    Private Function SafeUpper(s As String) As String
        Return If(s, "").Trim().ToUpper()
    End Function

    Private Function ParseIntSafe(s As String) As Integer
        Dim n As Integer
        If Integer.TryParse(If(s, "").Trim(), n) Then Return n
        Return 0
    End Function

    'Private Sub Save()
    '    If Validation() = True Then

    '        Dim NumBerOfSerlized, NumBerOfLabels As Integer

    '        NumBerOfLabels = nudCopiesOfLabel.Value
    '        NumBerOfSerlized = NudSerializedLabel.Value
    '        Dim dsControlID As DataSet
    '        'Dim dsOriginQty As DataSet
    '        'Dim ExQty As Integer
    '        Try
    '            Dim DEV As Integer = 0
    '            If chkDEV.Checked = True Then
    '                DEV = 1
    '            Else
    '                DEV = 0
    '            End If

    '            dsControlID = Mydata.InsertNewComponent2_fromproduct(DEV, NumBerOfSerlized, txtQtyPackage.Text.Trim, txtPO.Text.Trim.ToUpper, txtPN.Text.Trim, txtMfgPN.Text.Trim, txtMfger.Text.Trim, txtLotCode.Text.Trim, txtDateCode.Text.Trim, txtFirmware.Text.Trim, lblUser.Text.Trim.ToUpper.Trim, txtLoc.Text.Trim.ToUpper, ParentComponentID, txtCOO.Text.Trim.ToUpper, txtTier.Text.Trim.ToUpper, txtReceipt_num.Text.Trim, txtMSL.Text.Trim, txtDescription.Text, txtvendor.Text)
    '            'Insert MDS
    '            If chkRemainExposure.Checked = True Then

    '                Try
    '                    connection = New SqlConnection(Datalayer.GetConnectionUS().ConnectionString)
    '                    cmd = New SqlCommand("SP_Get_ComponentExposure_Old_Insert", connection)
    '                    cmd.CommandType = System.Data.CommandType.StoredProcedure
    '                    connection.Open()
    '                    cmd.Parameters.Add(New SqlParameter("@ComponentID", ParentComponentID.ToString.Trim))
    '                    cmd.Parameters.Add(New SqlParameter("@Ugpn", dsControlID.Tables(0).Rows(0).Item("UGPN")))
    '                    'MessageBox.Show(ParentComponentID.ToString.Trim)
    '                    cmd.Parameters.Add(New SqlParameter("@ComponentID_New", dsControlID.Tables(0).Rows(0).Item("ComponentID")))
    '                    'MessageBox.Show(dsControlID.Tables(0).Rows(0).Item("ComponentID"))
    '                    Dim dt_us As DataTable = New DataTable()
    '                    dt_us.Load(cmd.ExecuteReader())
    '                    connection.Dispose()
    '                    connection.Close()
    '                Catch ex As Exception
    '                    MessageBox.Show(ex.Message)
    '                End Try
    '            End If 'end Insert mMDS

    '            Dim ReptCnt As Integer

    '            Dim Path As String = Application.StartupPath & "\componentID.btw"
    '            ' BTFormat = btaPP.Formats.Open("C:\Barcode\componentID.btw")
    '            BTFormat = btaPP.Formats.Open(Path)
    '            Dim MyRow As DataRow
    '            For Each MyRow In dsControlID.Tables(0).Rows
    '                For ReptCnt = 0 To NumBerOfLabels - 1
    '                    Dim ComponentID As String
    '                    Dim QtyPerPack As String
    '                    Dim LotCode As String
    '                    Dim Loc As String
    '                    Dim PN As String
    '                    Dim MfgPN As String
    '                    Dim DateCode As String
    '                    Dim Cust As String
    '                    Dim SEQ As String
    '                    Dim MyTier As String = ""
    '                    Dim MSL As String = ""
    '                    ComponentID = MyRow.Item("ComponentID")
    '                    QtyPerPack = MyRow.Item("QtyPerPackage")
    '                    PN = MyRow.Item("UGPN")
    '                    LotCode = MyRow.Item("LotCode")
    '                    Loc = MyRow.Item("StorageLoc")
    '                    MfgPN = MyRow.Item("MfgPN")
    '                    MyTier = IIf(MyRow.IsNull("TIER"), "", MyRow.Item("TIER"))
    '                    'MSL = IIf(MyRow.IsNull("MSL"), "", MyRow.Item("MSL"))
    '                    If radOther.Checked = True Then
    '                        MSL = txtMSL.Text
    '                    End If
    '                    DateCode = MyRow.Item("DateCode")
    '                    If txtCustomer.Text.Trim.ToUpper = "" Then
    '                        Cust = ""
    '                    Else
    '                        Cust = txtCustomer.Text.Trim.ToUpper
    '                    End If

    '                    SEQ = (ReptCnt + 1).ToString / NumBerOfLabels
    '                    '' MessageBox.Show(ComponentID)
    '                    BTFormat.SetNamedSubStringValue("UnigenPN", PN)
    '                    BTFormat.SetNamedSubStringValue("ComponentID", ComponentID)
    '                    BTFormat.SetNamedSubStringValue("Description", MfgPN)
    '                    BTFormat.SetNamedSubStringValue("StorageLoc", Loc)
    '                    BTFormat.SetNamedSubStringValue("QtyPerPack", QtyPerPack)
    '                    BTFormat.SetNamedSubStringValue("LotCode", LotCode)
    '                    BTFormat.SetNamedSubStringValue("DateCode", DateCode)
    '                    BTFormat.SetNamedSubStringValue("Customer", Cust)
    '                    BTFormat.SetNamedSubStringValue("SEQ", SEQ)


    '                    If radpcb.Checked = True Then
    '                        ''Jerry Add new MSL
    '                        Try
    '                            Dim status As String = ""
    '                            connection = New SqlConnection(Datalayer.GetConnection1().ConnectionString)
    '                            cmd = New SqlCommand("spGetMSL_ComponentID1", connection)
    '                            cmd.CommandType = System.Data.CommandType.StoredProcedure
    '                            connection.Open()
    '                            cmd.Parameters.Add(New SqlParameter("@UnigenPN", PN.Trim()))
    '                            cmd.Parameters.Add(New SqlParameter("@MfgPN", MfgPN.Trim()))
    '                            If chkDEV.Checked = True Then
    '                                cmd.Parameters.Add(New SqlParameter("@DEV", 1))
    '                            Else
    '                                cmd.Parameters.Add(New SqlParameter("@DEV", 0))
    '                            End If
    '                            Dim dt_ As DataTable = New DataTable()
    '                            dt_.Load(cmd.ExecuteReader())
    '                            connection.Dispose()
    '                            connection.Close()

    '                            If dt_.Rows.Count > 0 Then
    '                                MSL = dt_.Rows(0)("msllevel").ToString().Trim()
    '                            Else
    '                                MessageBox.Show("Không tồn tại UGPN:" + txtPN.Text.Trim() + " trong WIsystem, làm ơn liên hệ mới bộ phận QA để add thêm thông tin mới cho Mã linh kiện này!")

    '                                MSL = ""
    '                                Exit Sub
    '                            End If

    '                        Catch ex As Exception

    '                        End Try

    '                        'end jerry add get MSL
    '                    End If
    '                    BTFormat.SetNamedSubStringValue("MSL", MSL)
    '                    getInforHF_FromWI(PN.Trim(), MfgPN.Trim())
    '                    BTFormat.SetNamedSubStringValue("HF", HF)

    '                    If radSPL.Checked = True Then
    '                        BTFormat.SetNamedSubStringValue("AREA", "SPL")
    '                    ElseIf radRTN.Checked = True Then
    '                        BTFormat.SetNamedSubStringValue("AREA", "RTN")
    '                    ElseIf radRCV.Checked = True Then
    '                        BTFormat.SetNamedSubStringValue("AREA", "")
    '                    Else
    '                        BTFormat.SetNamedSubStringValue("AREA", "")
    '                    End If
    '                    If MyRow.IsNull("ESDS") = True Then
    '                        BTFormat.SetNamedSubStringValue("ESDS", "")
    '                    ElseIf MyRow.IsNull("ESDS") = False And Convert.ToInt32(MyRow.Item("ESDS")) = 0 Then
    '                        BTFormat.SetNamedSubStringValue("ESDS", "")
    '                    Else

    '                        BTFormat.SetNamedSubStringValue("ESDS", "ESDS")
    '                    End If
    '                    If MyRow.IsNull("None_InSpection") = True Then
    '                        BTFormat.SetNamedSubStringValue("None_InSpection", "")
    '                    ElseIf MyRow.IsNull("None_InSpection") = False And Convert.ToInt32(MyRow.Item("None_InSpection")) = 1 Then
    '                        BTFormat.SetNamedSubStringValue("None_InSpection", "Non-Insp")

    '                    Else
    '                        BTFormat.SetNamedSubStringValue("None_InSpection", "")
    '                    End If

    '                    BTFormat.PrintOut()


    '                Next

    '            Next

    '            '   BTFormat.Close(BarTender.BtSaveOptions.btSaveChanges)
    '            '   BTFormat.PrintOut()
    '            BTFormat.Close(BarTender.BtSaveOptions.btDoNotSaveChanges)

    '            ' BTFormat.Close()
    '            System.Runtime.InteropServices.Marshal.ReleaseComObject(BTFormat)
    '            BTFormat = Nothing
    '            CleanUp()
    '        Catch ex As Exception
    '            MessageBox.Show(ex.Message)

    '        End Try

    '    End If
    'End Sub

    Private Sub frmUpdate_Closing(ByVal sender As Object, ByVal e As System.Windows.Forms.FormClosingEventArgs) Handles Me.FormClosing
        ' btaPP.Quit(BarTender.BtSaveOptions.btSaveChanges)

        btaPP.DBtApplication_Quit()
        System.Runtime.InteropServices.Marshal.ReleaseComObject(btaPP)
        btaPP = Nothing



    End Sub

    Private Sub btnPrint_Click(ByVal sender As System.Object, ByVal e As System.EventArgs) Handles btnPrint.Click
        Save()
    End Sub

    Private Sub txtQtyPackage_TextChanged(ByVal sender As System.Object, ByVal e As System.EventArgs) Handles txtQtyPackage.TextChanged
        txtOriginQty.Text = txtQtyPackage.Text
    End Sub

    Private Sub frmReturnFromProduct_Load(ByVal sender As System.Object, ByVal e As System.EventArgs) Handles MyBase.Load
        radpcb.Checked = True
        radRTN.Checked = True
        ChkUnigenPN.Checked = True
        ModVar.Return_Product = "OK"
        lblUser.text=Datalayer.LoginName 
        chkDEV.Checked = False
        InitDevMslCombo()

    End Sub

    Private Sub txtComponentID_TextChanged(ByVal sender As System.Object, ByVal e As System.EventArgs) Handles txtComponentID.TextChanged
        If Not String.Equals(loadedComponent, txtComponentID.Text.Trim(), StringComparison.OrdinalIgnoreCase) Then
            loadedComponent = ""
            loadedOriginalMsl = ""
            ResetDevMslChoice()
        End If
    End Sub


    Dim remaintime As String = ""
    Dim opentime As String = ""
    Dim closetime As String = ""
    Dim delta As String = ""
    Dim days As String = ""
    Dim hours As String = ""
    Dim minutes As String = ""
    Dim seconds As String = ""
    Dim RemainingExposure As String = ""
    Dim msl_ As String = ""
    Private Sub TextBox1_KeyPress(ByVal sender As System.Object, ByVal e As System.Windows.Forms.KeyPressEventArgs) Handles TextBox1.KeyPress
        If (Asc(e.KeyChar)) = Keys.Enter Then
            Try
                Dim status As String = ""
                connection = New SqlConnection(Datalayer.GetConnectionUS().ConnectionString)
                cmd = New SqlCommand("SP_Get_ComponentExposure_Print", connection)
                cmd.CommandType = System.Data.CommandType.StoredProcedure
                connection.Open()
                cmd.Parameters.Add(New SqlParameter("@ComponentID", TextBox1.Text.Trim))
                Dim dt_us As DataTable = New DataTable()
                dt_us.Load(cmd.ExecuteReader())
                connection.Dispose()
                connection.Close()
                If dt_us.Rows.Count > 0 Then
                    opentime = dt_us.Rows(0)("LastOpen").ToString().Trim()
                    closetime = dt_us.Rows(0)("LastClosed").ToString().Trim()
                    RemainingExposure = dt_us.Rows(0)("RemainingExposure").ToString().Trim()
                    msl_ = dt_us.Rows(0)("DisplayMSL").ToString().Trim()

                    If opentime = "" Or closetime = "" Then
                        MessageBox.Show("Chưa có thời gian mở hoặc thời gian đóng cho componentID: " + TextBox1.Text + ", làm ơn vào open hoặc close cho componentID này!")
                    Else
                        txtopentime.Text = opentime
                        txtclosetime.Text = closetime
                        txtMSL_.Text = msl_
                        ' get total seconds between the times
                        delta = RemainingExposure / 1000
                        '// calculate (and subtract) whole days
                        days = Math.Floor(delta / 86400)
                        delta -= days * 86400
                        '// calculate (and subtract) whole hours
                        hours = Math.Floor(delta / 3600) Mod 24
                        delta -= hours * 3600
                        ' // calculate (and subtract) whole minutes
                        minutes = Math.Floor(delta / 60) Mod 60
                        delta -= minutes * 60
                        '// what's left is seconds
                        seconds = Math.Floor(delta Mod 60)
                        ' // in theory the modulus is not required
                        remaintime = days + " d " + hours + " h " + minutes + " m " + seconds + " s "
                        txtRemainTime.Text = remaintime

                    End If

                Else
                    ' RemainingExposure = ""
                End If
            Catch ex As Exception

            End Try
        End If
    End Sub
    Private Sub ClearAll()
        TextBox1.Clear()
        TextBox1.SelectAll()
        txtMSL_.Clear()
        txtopentime.Clear()
        txtclosetime.Clear()
        txtRemainTime.Clear()
    End Sub


    Private Sub btnPrintRemainTime_Click(ByVal sender As System.Object, ByVal e As System.EventArgs) Handles btnPrintRemainTime.Click
        Dim numberOfLabels As Integer = CInt(nudCopiesOfLabel1.Value)

        Try
            '========================
            ' 1) Insert log print vào DB (đúng dữ liệu: dùng .Text, không dùng .ToString)
            '========================
            Using cn As SqlConnection = Datalayer.GetConnection()
                Using cmd As New SqlCommand("p_InsertPrint_MSL_Remaintime", cn)
                    cmd.CommandType = CommandType.StoredProcedure
                    cmd.CommandTimeout = 60

                    cmd.Parameters.Add("@ComponentID", SqlDbType.NVarChar, 50).Value = SafeText(TextBox1)
                    cmd.Parameters.Add("@Opentime", SqlDbType.NVarChar, 50).Value = SafeText(txtopentime)
                    cmd.Parameters.Add("@Closetime", SqlDbType.NVarChar, 50).Value = SafeText(txtclosetime)
                    cmd.Parameters.Add("@Remaintime", SqlDbType.NVarChar, 50).Value = SafeText(txtRemainTime)
                    cmd.Parameters.Add("@MSL", SqlDbType.NVarChar, 50).Value = SafeText(txtMSL_)

                    cn.Open()
                    ' SP của anh chỉ INSERT, không trả resultset => ExecuteNonQuery là đúng nhất
                    cmd.ExecuteNonQuery()
                End Using
            End Using

            '========================
            ' 2) In tem BarTender
            '========================
            Dim path As String = System.IO.Path.Combine(Application.StartupPath, "remaintime.btw")
            BTFormat = btaPP.Formats.Open(path)

            For i As Integer = 1 To numberOfLabels
                BTFormat.SetNamedSubStringValue("OPENTIME", txtopentime.Text)
                BTFormat.SetNamedSubStringValue("CLOSETIME", txtclosetime.Text)
                BTFormat.SetNamedSubStringValue("REMAINTTIME", txtRemainTime.Text)
                BTFormat.SetNamedSubStringValue("MSL_", txtMSL_.Text)
                BTFormat.PrintOut()
            Next

        Catch ex As Exception
            MessageBox.Show(ex.Message)
        Finally
            '========================
            ' 3) Cleanup COM BarTender (đảm bảo luôn giải phóng, kể cả khi lỗi)
            '========================
            Try
                If BTFormat IsNot Nothing Then
                    BTFormat.Close(BarTender.BtSaveOptions.btDoNotSaveChanges)
                    System.Runtime.InteropServices.Marshal.FinalReleaseComObject(BTFormat)
                    BTFormat = Nothing
                End If
            Catch
                ' không throw tiếp để tránh treo UI
            End Try

            ClearAll()
        End Try
    End Sub

    '========================
    ' Helper: lấy text an toàn, trim, không bị Nothing
    '========================
    Private Function SafeText(tb As TextBox) As String
        If tb Is Nothing Then Return ""
        Return If(tb.Text, "").Trim()
    End Function

    'Private Sub btnPrintRemainTime_Click(ByVal sender As System.Object, ByVal e As System.EventArgs) Handles btnPrintRemainTime.Click
    '    Dim NumBerOfLabels1 As Integer = 0
    '    NumBerOfLabels1 = nudCopiesOfLabel1.Value
    '    Try
    '        connection = Datalayer.GetConnection()
    '        cmd = New SqlCommand("p_InsertPrint_MSL_Remaintime", connection)
    '        cmd.CommandType = System.Data.CommandType.StoredProcedure
    '        connection.Open()
    '        cmd.Parameters.Add(New SqlParameter("@ComponentID", TextBox1.ToString.Trim))
    '        cmd.Parameters.Add(New SqlParameter("@Openttime", txtopentime.ToString.Trim))
    '        cmd.Parameters.Add(New SqlParameter("@Closetime", txtclosetime.ToString.Trim))
    '        cmd.Parameters.Add(New SqlParameter("@Remainttime", txtRemainTime.ToString.Trim))
    '        cmd.Parameters.Add(New SqlParameter("@MSL", txtMSL_.ToString.Trim))
    '        Dim dt_us As DataTable = New DataTable()
    '        dt_us.Load(cmd.ExecuteReader())
    '        connection.Dispose()
    '        connection.Close()
    '    Catch ex As Exception
    '        MessageBox.Show(ex.Message)
    '    End Try
    '    Dim ReptCnt1 As Integer = 0
    '    Dim Path As String = Application.StartupPath & "\remaintime.btw"
    '    ' BTFormat = btaPP.Formats.Open("C:\Barcode\componentID.btw")
    '    BTFormat = btaPP.Formats.Open(Path)


    '    For ReptCnt1 = 0 To NumBerOfLabels1 - 1
    '        'Dim SEQ As String
    '        'SEQ = (ReptCnt + 1).ToString / NumBerOfLabels1
    '        '' MessageBox.Show(ComponentID)
    '        BTFormat.SetNamedSubStringValue("OPENTIME", txtopentime.Text)
    '        BTFormat.SetNamedSubStringValue("CLOSETIME", txtclosetime.Text)
    '        BTFormat.SetNamedSubStringValue("REMAINTTIME", txtRemainTime.Text)
    '        BTFormat.SetNamedSubStringValue("MSL_", txtMSL_.Text)
    '        BTFormat.PrintOut()
    '    Next
    '    BTFormat.Close(BarTender.BtSaveOptions.btDoNotSaveChanges)
    '    ' BTFormat.Close()
    '    System.Runtime.InteropServices.Marshal.ReleaseComObject(BTFormat)
    '    BTFormat = Nothing
    '    ClearAll()

    'End Sub

    Private Sub ChkUnigenPN_CheckedChanged(ByVal sender As System.Object, ByVal e As System.EventArgs) Handles ChkUnigenPN.CheckedChanged

        If ChkUnigenPN.Checked = True Then
            txtPN.ReadOnly = True
        Else
            txtPN.ReadOnly = False
        End If

    End Sub
End Class