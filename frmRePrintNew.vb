Imports System.Data.SqlClient
Public Class frmRePrintNew
    Dim dsComponentInfo As DataSet
    Dim Mydata As New Datalayer
    Dim ControlID As Integer
    Dim btaPP As New BarTender.ApplicationClass
    Dim MSG As BarTender.Message
    Dim DsUnigenPN As DataSet
    Dim OriginQty As Integer
    Dim dsComponentInfo1 As DataSet
    Dim connection As SqlConnection
    Dim cmd As SqlCommand
    Private Sub frmRePrintNew_Load(ByVal sender As System.Object, ByVal e As System.EventArgs) Handles MyBase.Load
        txtComponetIDParents.Enabled = False
        lblIDcomponet.Enabled = False
        radpcb.Checked = True
        radSPL.Checked = True
        ChkUnigenPN.Checked = True
        chkDEV.Checked = False
        lblUser.Text = Datalayer.LoginName.ToUpperInvariant()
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
            Dim componentId As String = SafeTrim(txtComponentID.Text)

            '========================
            ' 1) Lấy data: new -> old
            '========================
            dsComponentInfo = Mydata.GetdsComponentinfoByComponentID_Product(componentId)
            If Not HasRow(dsComponentInfo) Then
                dsComponentInfo1 = Mydata.GetdsComponentinfoByComponentID_Reprint(componentId)
            Else
                dsComponentInfo1 = Nothing
            End If

            Dim dsUse As DataSet = If(HasRow(dsComponentInfo), dsComponentInfo, dsComponentInfo1)

            If Not HasRow(dsUse) Then
                txtComponentID.Focus()
                Return
            End If

            Dim r As DataRow = dsUse.Tables(0).Rows(0)

            '========================
            ' 2) Đổ dữ liệu UI (đúng cột/đúng trường, DBNull-safe)
            '========================
            FillComponentUIFromRow(r)

            '========================
            ' 3) MSL (giữ logic cũ: radOther => Cloud; else => WI)
            '========================
            Dim msl As String = ""

            If radOther.Checked Then
                msl = NormalizeMSL(GetMSLFromCloud_Safely(SafeTrim(txtPN.Text)))
                txtMSL.Text = msl
            Else
                Dim ugpn As String = GetStr(r, "UGPN")
                Dim mfgpn As String = GetStr(r, "MfgPN")

                msl = GetMSLFromWI_Safely(ugpn, mfgpn, chkDEV.Checked)

                If String.IsNullOrWhiteSpace(msl) Then
                    MessageBox.Show("Không tồn tại UGPN:" & SafeTrim(txtPN.Text) &
                                " trong WIsystem, làm ơn liên hệ bộ phận QA để add thêm thông tin mới cho Mã linh kiện này!")
                    txtMSL.Text = ""
                    Exit Sub
                End If

                txtMSL.Text = msl
            End If
            ParentComponentID = ""

            txtComponentID.Focus()

        Catch ex As Exception
            MessageBox.Show(ex.Message)
        End Try
    End Sub

    '======================================================
    ' Fill UI từ DataRow (không thiếu dữ liệu, không crash DBNull)
    '======================================================
    Private Sub FillComponentUIFromRow(r As DataRow)
        txtPO.Text = GetStr(r, "PO")
        txtMfgPN.Text = GetStr(r, "MfgPN")
        txtPN.Text = GetStr(r, "UGPN")
        txtMfger.Text = GetStr(r, "Mfger")
        txtLotCode.Text = GetStr(r, "LotCode")
        txtDateCode.Text = GetStr(r, "DateCode")
        txtFirmware.Text = GetStr(r, "FirmWareVersion")

        txtQtyPackage.Text = GetStr(r, "QtyPerPackage")
        txtOriginQty.Text = GetStr(r, "OriginQty")

        txtLoc.Text = GetStr(r, "StorageLoc")

        ControlID = GetInt(r, "ControlID", 0)

        txtCOO.Text = GetStr(r, "COO")
        txtTier.Text = GetStr(r, "TIER")
        txtReceipt_num.Text = GetStr(r, "Receipt_num")

        txtDescription.Text = GetStr(r, "Description")
        txtvendor.Text = GetStr(r, "Vendor")
    End Sub

    '======================================================
    ' Helpers: DataSet/DataRow safe
    '======================================================
    Private Function HasRow(ds As DataSet) As Boolean
        Return ds IsNot Nothing AndAlso ds.Tables IsNot Nothing AndAlso ds.Tables.Count > 0 AndAlso
           ds.Tables(0) IsNot Nothing AndAlso ds.Tables(0).Rows IsNot Nothing AndAlso ds.Tables(0).Rows.Count > 0
    End Function

    Private Function GetStr(r As DataRow, col As String) As String
        If r Is Nothing OrElse r.Table Is Nothing Then Return ""
        If Not r.Table.Columns.Contains(col) Then Return ""
        If r.IsNull(col) Then Return ""
        Return Convert.ToString(r(col)).Trim()
    End Function

    Private Function GetInt(r As DataRow, col As String, Optional defaultVal As Integer = 0) As Integer
        If r Is Nothing OrElse r.Table Is Nothing Then Return defaultVal
        If Not r.Table.Columns.Contains(col) Then Return defaultVal
        If r.IsNull(col) Then Return defaultVal
        Dim n As Integer
        If Integer.TryParse(Convert.ToString(r(col)).Trim(), n) Then Return n
        Return defaultVal
    End Function

    '======================================================
    ' MSL: Cloud
    '======================================================
    Private Function GetMSLFromCloud_Safely(unigenPN As String) As String
        Try
            Dim raw As String = ""
            Try
                raw = Mydata.GetMSLfromCloud(unigenPN)
            Catch
                raw = ""
            End Try
            Return SafeTrim(raw)
        Catch
            Return ""
        End Try
    End Function

    '======================================================
    ' MSL: Normalize (sửa lỗi logic "Case MSL.Trim.Contains("5A")")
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
    ' MSL: WI (dùng Using, đúng SP name theo code anh: spGetMSL_ComponentID)
    '======================================================
    Private Function GetMSLFromWI_Safely(unigenPN As String, mfgPN As String, isDev As Boolean) As String
        Try
            Using cn As New SqlConnection(Datalayer.GetConnection1().ConnectionString)
                Using cmd As New SqlCommand("spGetMSL_ComponentID", cn)
                    cmd.CommandType = CommandType.StoredProcedure
                    cmd.CommandTimeout = 60

                    cmd.Parameters.Add("@UnigenPN", SqlDbType.NVarChar, 40).Value = SafeTrim(unigenPN)
                    cmd.Parameters.Add("@MfgPN", SqlDbType.NVarChar, 50).Value = SafeTrim(mfgPN)
                    cmd.Parameters.Add("@DEV", SqlDbType.Int).Value = If(isDev, 1, 0)

                    cn.Open()
                    Dim dt As New DataTable()
                    Using rd = cmd.ExecuteReader()
                        dt.Load(rd)
                    End Using

                    If dt.Rows.Count > 0 AndAlso dt.Columns.Contains("msllevel") Then
                        Return Convert.ToString(dt.Rows(0)("msllevel")).Trim()
                    End If
                End Using
            End Using

            Return ""
        Catch
            Return ""
        End Try
    End Function

    'Private Sub Search()
    '    Try
    '        dsComponentInfo = Mydata.GetdsComponentinfoByComponentID_Product(txtComponentID.Text.Trim) 'new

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

    '            If dsComponentInfo.Tables(0).Rows(0).IsNull("QtyPerPackage") Then
    '                txtQtyPackage.Text = ""
    '            Else
    '                txtQtyPackage.Text = dsComponentInfo.Tables(0).Rows(0)("QtyPerPackage")
    '            End If

    '            If dsComponentInfo.Tables(0).Rows(0).IsNull("OriginQty") Then
    '                txtOriginQty.Text = ""
    '            Else
    '                txtOriginQty.Text = dsComponentInfo.Tables(0).Rows(0)("OriginQty")
    '            End If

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


    '            txtDescription.Text = IIf(dsComponentInfo.Tables(0).Rows(0).IsNull("Description"), "", dsComponentInfo.Tables(0).Rows(0)("Description"))
    '            txtvendor.Text = IIf(dsComponentInfo.Tables(0).Rows(0).IsNull("Vendor"), "", dsComponentInfo.Tables(0).Rows(0)("Vendor"))
    '            Dim MSL As String = ""



    '            If radOther.Checked = True Then
    '                Try

    '                    '' Dim dsMSL As DataSet = Mydata.dsGetMSLFromOracleAgile(txtPN.Text)
    '                    'If dsMSL.Tables(0).Rows.Count > 0 Then
    '                    '    MYMSL = IIf(dsMSL.Tables(0).Rows(0).IsNull("MSL"), "", dsMSL.Tables(0).Rows(0)("MSL")).ToString.Trim.ToUpper
    '                    '    '  MessageBox.Show(MSL)
    '                    'End If
    '                    Dim MYCurrentMSL As String = ""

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
    '                    cmd = New SqlCommand("spGetMSL_ComponentID", connection)
    '                    cmd.CommandType = System.Data.CommandType.StoredProcedure
    '                    connection.Open()

    '                    'MessageBox.Show(dsComponentInfo.Tables(0).Rows(0)("UGPN").Trim())
    '                    ' MessageBox.Show(dsComponentInfo.Tables(0).Rows(0)("MfgPN").Trim())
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

    '            ParentComponentID = ""

    '            'txtComponentID.Text = ""
    '            txtComponentID.Focus()
    '        Else
    '            dsComponentInfo1 = Mydata.GetdsComponentinfoByComponentID_Reprint(txtComponentID.Text.Trim) 'old

    '            If dsComponentInfo1.Tables(0).Rows.Count > 0 Then

    '                If dsComponentInfo1.Tables(0).Rows(0).IsNull("PO") Then
    '                    txtPO.Text = ""
    '                Else
    '                    txtPO.Text = dsComponentInfo1.Tables(0).Rows(0)("PO")
    '                End If

    '                If dsComponentInfo1.Tables(0).Rows(0).IsNull("PO") Then
    '                    txtPO.Text = ""
    '                Else
    '                    txtPO.Text = dsComponentInfo1.Tables(0).Rows(0)("PO")
    '                End If

    '                If dsComponentInfo1.Tables(0).Rows(0).IsNull("MfgPN") Then
    '                    txtMfgPN.Text = ""
    '                Else
    '                    txtMfgPN.Text = dsComponentInfo1.Tables(0).Rows(0)("MfgPN")
    '                End If

    '                If dsComponentInfo1.Tables(0).Rows(0).IsNull("UGPN") Then
    '                    txtPN.Text = ""
    '                Else
    '                    txtPN.Text = dsComponentInfo1.Tables(0).Rows(0)("UGPN")
    '                End If

    '                If dsComponentInfo1.Tables(0).Rows(0).IsNull("Mfger") Then
    '                    txtMfger.Text = ""
    '                Else
    '                    txtMfger.Text = dsComponentInfo1.Tables(0).Rows(0)("Mfger")
    '                End If

    '                If dsComponentInfo1.Tables(0).Rows(0).IsNull("LotCode") Then
    '                    txtLotCode.Text = ""
    '                Else
    '                    txtLotCode.Text = dsComponentInfo1.Tables(0).Rows(0)("LotCode")
    '                End If

    '                If dsComponentInfo1.Tables(0).Rows(0).IsNull("DateCode") Then
    '                    txtDateCode.Text = ""
    '                Else
    '                    txtDateCode.Text = dsComponentInfo1.Tables(0).Rows(0)("DateCode")
    '                End If
    '                If dsComponentInfo1.Tables(0).Rows(0).IsNull("FirmWareVersion") Then
    '                    txtFirmware.Text = ""
    '                Else
    '                    txtFirmware.Text = dsComponentInfo1.Tables(0).Rows(0)("FirmWareVersion")
    '                End If

    '                If dsComponentInfo1.Tables(0).Rows(0).IsNull("QtyPerPackage") Then
    '                    txtQtyPackage.Text = ""
    '                Else
    '                    txtQtyPackage.Text = dsComponentInfo1.Tables(0).Rows(0)("QtyPerPackage")
    '                End If

    '                'If dsComponentInfo.Tables(0).Rows(0).IsNull("OriginQty") Then
    '                '    txtOriginQty.Text = ""
    '                'Else
    '                '    txtOriginQty.Text = dsComponentInfo.Tables(0).Rows(0)("OriginQty")
    '                'End If

    '                If dsComponentInfo1.Tables(0).Rows(0).IsNull("StorageLoc") Then
    '                    txtLoc.Text = ""
    '                Else
    '                    txtLoc.Text = dsComponentInfo1.Tables(0).Rows(0)("StorageLoc")
    '                End If

    '                If dsComponentInfo1.Tables(0).Rows(0).IsNull("ControlID") Then
    '                    ControlID = 0
    '                Else
    '                    ControlID = dsComponentInfo1.Tables(0).Rows(0)("ControlID")
    '                End If

    '                If dsComponentInfo1.Tables(0).Rows(0).IsNull("COO") Then
    '                    txtCOO.Text = ""
    '                Else
    '                    txtCOO.Text = dsComponentInfo1.Tables(0).Rows(0)("COO")
    '                End If

    '                If dsComponentInfo1.Tables(0).Rows(0).IsNull("TIER") Then
    '                    txtTier.Text = ""
    '                Else
    '                    txtTier.Text = dsComponentInfo1.Tables(0).Rows(0)("TIER")
    '                End If
    '                If dsComponentInfo.Tables(0).Rows(0).IsNull("Receipt_num") Then
    '                    txtReceipt_num.Text = ""
    '                Else
    '                    txtReceipt_num.Text = dsComponentInfo.Tables(0).Rows(0)("Receipt_num")
    '                End If


    '                txtDescription.Text = IIf(dsComponentInfo1.Tables(0).Rows(0).IsNull("Description"), "", dsComponentInfo1.Tables(0).Rows(0)("Description"))
    '                txtvendor.Text = IIf(dsComponentInfo1.Tables(0).Rows(0).IsNull("Vendor"), "", dsComponentInfo1.Tables(0).Rows(0)("Vendor"))
    '                Dim MSL As String = ""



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
    '                Else
    '                    Try
    '                        Dim status As String = ""
    '                        connection = New SqlConnection(Datalayer.GetConnection1().ConnectionString)
    '                        cmd = New SqlCommand("spGetMSL_ComponentID", connection)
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


    '                ParentComponentID = ""

    '                'txtComponentID.Text = ""
    '                txtComponentID.Focus()
    '            Else

    '            End If


    '            ParentComponentID = ""
    '        End If
    '    Catch ex As Exception
    '        MessageBox.Show(ex.Message)

    '    End Try

    'End Sub

    Private Sub tbnSearch_Click(ByVal sender As System.Object, ByVal e As System.EventArgs) Handles tbnSearch.Click
        Search()
    End Sub

    Private Sub txtComponentID_Click(ByVal sender As System.Object, ByVal e As System.EventArgs) Handles txtComponentID.Click
      
    End Sub

    Private Sub txtComponentID_KeyPress(ByVal sender As System.Object, ByVal e As System.Windows.Forms.KeyPressEventArgs) Handles txtComponentID.KeyPress
        If (Asc(e.KeyChar)) = Keys.Enter Then
            Search()
            TextBox1.Text = String.Empty
        End If
    End Sub

    Private Sub Save()
        Dim auditReason As String = Microsoft.VisualBasic.Interaction.InputBox("Enter the business reason:", "Change audit").Trim()
        If auditReason.Length = 0 OrElse auditReason.Length > 400 Then Return
        Using scope As IDisposable = Datalayer.BeginAuditOperation(auditReason)
            SaveCore()
        End Using
    End Sub

    Private Sub SaveCore()
        If Validation() <> True Then Exit Sub
        Dim BTFormat As BarTender.Format
        Dim areaValue As String =
        If(radSPL.Checked, "SPL",
           If(radRTN.Checked, "RTN",
              If(radRCV.Checked, "RCV", "")))

        Dim NumBerOfSerlized As Integer = CInt(NudSerializedLabel.Value)
        Dim NumBerOfLabels As Integer = CInt(nudCopiesOfLabel.Value)

        Dim dsControlID As DataSet = Nothing
        Dim dsControlID1 As DataSet = Nothing

        Dim dsLoc As DataSet = Nothing
        Dim dsIncreate As DataSet = Nothing
        Dim dsComponent_reduce As DataSet = Nothing
        Dim dsOriginQty As DataSet = Nothing

        Dim Qty_reduce As Integer = 0

        ' cache user
        Dim userName As String = lblUser.Text.Trim().ToUpperInvariant()

        ' cache template path (lịch sử)
        Dim templatePath As String = System.IO.Path.Combine(Application.StartupPath, "componentID.btw")
        Dim TwoD As String = ""
        '========================
        ' 0) Check exist UGPN in WIsystem (giữ nguyên)
        '========================
        Try
            Using cn As New SqlConnection(Datalayer.GetConnection1().ConnectionString)
                Using cmd As New SqlCommand("spGetMSL_ComponentID1", cn)
                    cmd.CommandType = CommandType.StoredProcedure
                    cmd.CommandTimeout = 60
                    cmd.Parameters.Add("@UnigenPN", SqlDbType.NVarChar, 40).Value = SafeTrim(txtPN.Text)
                    cmd.Parameters.Add("@MfgPN", SqlDbType.NVarChar, 50).Value = SafeTrim(txtMfgPN.Text)
                    cmd.Parameters.Add("@DEV", SqlDbType.Int).Value = If(chkDEV.Checked, 1, 0)

                    cn.Open()
                    Using rd = cmd.ExecuteReader()
                        If Not rd.Read() Then
                            MessageBox.Show("Không tồn tại UGPN:" & txtPN.Text.Trim() &
                                        " trong WIsystem, làm ơn liên hệ QA để add thêm thông tin mới cho Mã linh kiện này!")
                            Exit Sub
                        End If
                    End Using
                End Using
            End Using
        Catch
            ' giữ nguyên hành vi: trước đây catch trống
        End Try


        Try
            '========================
            ' 1) Get data NEW / fallback OLD (giữ nguyên)
            '========================
            dsControlID = Mydata.GetdsComponentinfoByComponentID_Product(SafeTrim(txtComponentID.Text))

            Dim isNew As Boolean = HasRow(dsControlID)
            Dim dsUse As DataSet = dsControlID

            If Not isNew Then
                dsControlID1 = Mydata.GetdsComponentinfoByComponentID_Reprint(SafeTrim(txtComponentID.Text))
                dsUse = dsControlID1
            End If

            If Not HasRow(dsUse) Then
                MessageBox.Show("Không tìm thấy dữ liệu ComponentID.")
                Exit Sub
            End If

            '========================
            ' 2) Mở BarTender 1 lần (giữ nguyên)
            '========================
            BTFormat = btaPP.Formats.Open(templatePath)

            '========================
            ' 3) Cache UI values (giữ nguyên)
            '========================
            Dim PN_UI As String = SafeTrim(txtPN.Text)
            Dim MfgPN_UI As String = SafeTrim(txtMfgPN.Text)
            Dim Mfger_UI As String = SafeTrim(txtMfger.Text)
            Dim Loc_UI As String = SafeTrim(txtLoc.Text)
            Dim Lot_UI As String = SafeTrim(txtLotCode.Text)
            Dim Date_UI As String = SafeTrim(txtDateCode.Text)
            Dim QtyPack_UI As String = SafeTrim(txtQtyPackage.Text)

            Dim Cust As String = If(String.IsNullOrWhiteSpace(txtCustomer.Text), "", txtCustomer.Text.Trim().ToUpperInvariant())

            ' Parse qty input 1 lần
            Dim qtyPackInt As Integer = 0
            Dim hasQtyPack As Boolean = Integer.TryParse(QtyPack_UI, qtyPackInt)

            ' Origin_UI textbox -> int (dùng cho branch new khi insert reduce/update origin)
            Dim originUIText As String = SafeTrim(txtOriginQty.Text)
            Dim originUIInt As Integer = 0
            Integer.TryParse(originUIText, originUIInt)

            ' MSL (giữ nguyên logic)
            Dim MSL_Print As String = ""
            If radOther.Checked = True Then
                MSL_Print = SafeTrim(txtMSL.Text)
            ElseIf radpcb.Checked = True Then
                MSL_Print = GetMSLLevelFromWI_Safely(PN_UI, MfgPN_UI, If(chkDEV.Checked, 1, 0))
                If String.IsNullOrWhiteSpace(MSL_Print) Then
                    MessageBox.Show("Không tồn tại UGPN:" & PN_UI & " trong WIsystem, vui lòng liên hệ QA!")
                    Exit Sub
                End If
            End If

            '========================
            ' 4) Duyệt từng row
            '========================
            For Each MyRow As DataRow In dsUse.Tables(0).Rows

                Dim ComponentID As String = GetRowStr(MyRow, "ComponentID")
                Dim ControlID As Integer = GetRowInt(MyRow, "ControlID", 0)

                Dim OriginQty As Integer =
                If(isNew, GetRowInt(MyRow, "OriginQty", 0),
                         GetRowInt(MyRow, "QtyPerPackage", 0))

                Dim ESDS As Integer = 0
                If Not IsDBNull(MyRow("ESDS")) Then
                    ESDS = If(CBool(MyRow("ESDS")), 1, 0)
                End If

                Dim NonInsp As Integer = 0
                If Not IsDBNull(MyRow("None_InSpection")) Then
                    NonInsp = If(CBool(MyRow("None_InSpection")), 1, 0)
                End If
                'Dim ESDS As Integer = GetRowInt(MyRow, "ESDS", 0)
                'Dim NonInsp As Integer = GetRowInt(MyRow, "None_InSpection", 0)

                Dim qtyBefore As Integer? = OriginQty
                Dim qtyAfter As Integer? = OriginQty

                '========================
                ' 4.1) Update Qty (giữ nguyên)
                '========================
                If ChkQty.Checked Then
                    If hasQtyPack AndAlso OriginQty <> 0 Then
                        Qty_reduce = OriginQty - qtyPackInt

                        If Qty_reduce < 0 Then
                            MessageBox.Show("Over Qty!! You must check Qty Again!")
                            Exit Sub
                        Else
                            If isNew Then
                                dsOriginQty = Mydata.Update_Qty_reduce_new(qtyPackInt, qtyPackInt, userName, ControlID)
                            Else
                                dsOriginQty = Mydata.Update_Qty_reduce_old(qtyPackInt, userName, ControlID)
                            End If

                            qtyAfter = Qty_reduce

                            ' Increase parent (giữ nguyên nguyên lý)
                            Try
                                Using cn As SqlConnection = Datalayer.GetConnection()
                                    Using cmd As New SqlCommand("p_Select_ControlID", cn)
                                        cmd.CommandType = CommandType.StoredProcedure
                                        cmd.CommandTimeout = 60
                                        cmd.Parameters.Add("@ComponentID", SqlDbType.NVarChar, 50).Value = SafeTrim(txtComponetIDParents.Text)

                                        cn.Open()
                                        Dim dtParent As New DataTable()
                                        Using rd = cmd.ExecuteReader()
                                            dtParent.Load(rd)
                                        End Using

                                        If dtParent.Rows.Count > 0 Then
                                            Dim parentOrigin As Integer = CInt(Val(dtParent.Rows(0)("OriginQty").ToString().Trim()))
                                            Dim totalParent As Integer = Qty_reduce + parentOrigin

                                            Dim parentControlIdInt As Integer = 0
                                            Integer.TryParse(dtParent.Rows(0)("ControllID").ToString().Trim(), parentControlIdInt)

                                            If parentControlIdInt > 0 Then
                                                dsIncreate = Mydata.Update_Qty_reduce_new(totalParent, totalParent, userName, parentControlIdInt)
                                            End If
                                        End If
                                    End Using
                                End Using
                            Catch
                            End Try
                        End If
                    End If
                Else
                    ' Không nối liệu – giữ nguyên new branch
                    If isNew Then
                        If hasQtyPack AndAlso OriginQty <> 0 Then
                            dsOriginQty = Mydata.Update_Qty_reduce_new(qtyPackInt, originUIInt, userName, ControlID)
                            qtyAfter = originUIInt
                        End If
                    End If
                End If

                '========================
                ' 4.2) Update Location/Info (anh đang gọi chung 1 hàm -> bỏ if isNew)
                '========================
                Try
                    dsLoc = Mydata.Update_infor_componentid("p_updateLoc_new", Loc_UI, PN_UI, MfgPN_UI, Mfger_UI, Lot_UI, Date_UI, ControlID, userName)
                Catch

                End Try

                '========================
                ' 4.3) Insert Component_reduce (tối ưu: bỏ lặp + chuẩn Qty_Origin_reduce int)
                '========================
                Try
                    If ChkQty.Checked Then
                        Dim qtyOriginReduce As Integer = If(isNew, originUIInt, OriginQty)

                        dsComponent_reduce = Mydata.InsertComponent_reduce(
                        ComponentID_reduce:=SafeTrim(txtComponentID.Text),
                        componentID_Increase:=SafeTrim(txtComponetIDParents.Text),
                        UGPN:=PN_UI,
                        MfgPN:=MfgPN_UI,
                        Mfger:=Mfger_UI,
                        Qty_reduce:=Qty_reduce,
                        Qty_Oregin_reduce:=qtyOriginReduce,
                        UserName:=userName
                    )
                    End If
                Catch
                End Try

                '========================
                ' 4.4) Print (giữ nguyên, chỉ thay AREA)
                '========================
                If chkSaveOrNot.Checked = True Then
                    ' do nothing
                Else
                    getInforHF_FromWI(PN_UI.Trim(), MfgPN_UI.Trim())

                    For ReptCnt As Integer = 0 To NumBerOfLabels - 1
                        Dim SEQ As String = (ReptCnt + 1).ToString() & "/" & NumBerOfLabels.ToString()
                        TwoD = ComponentID & "P" & PN_UI & "Q" & OriginQty.ToString()
                        BTFormat.SetNamedSubStringValue("UnigenPN", PN_UI)
                        BTFormat.SetNamedSubStringValue("ComponentID", ComponentID)
                        BTFormat.SetNamedSubStringValue("Description", MfgPN_UI)
                        BTFormat.SetNamedSubStringValue("StorageLoc", Loc_UI)

                        BTFormat.SetNamedSubStringValue("QtyPerPack", OriginQty.ToString())

                        BTFormat.SetNamedSubStringValue("LotCode", Lot_UI)
                        BTFormat.SetNamedSubStringValue("DateCode", Date_UI)
                        BTFormat.SetNamedSubStringValue("Customer", Cust)
                        BTFormat.SetNamedSubStringValue("SEQ", SEQ)
                        BTFormat.SetNamedSubStringValue("TIER", Mfger_UI)

                        BTFormat.SetNamedSubStringValue("MSL", MSL_Print)
                        BTFormat.SetNamedSubStringValue("HF", SafeTrim(HF))
                        BTFormat.SetNamedSubStringValue("2D", TwoD)
                        ' ✅ tối ưu: 1 dòng, có RCV
                        If radSPL.Checked = True Then
                            BTFormat.SetNamedSubStringValue("AREA", "SPL")
                        ElseIf radRTN.Checked = True Then
                            BTFormat.SetNamedSubStringValue("AREA", "RTN")
                        Else
                            BTFormat.SetNamedSubStringValue("AREA", "")
                        End If


                        If ESDS <= 0 Then
                            BTFormat.SetNamedSubStringValue("ESDS", "")
                        Else
                            BTFormat.SetNamedSubStringValue("ESDS", "ESDS")
                        End If

                        If NonInsp <= 0 Then
                            BTFormat.SetNamedSubStringValue("None_InSpection", "")
                        Else
                            BTFormat.SetNamedSubStringValue("None_InSpection", "Non-Insp")
                        End If

                        BTFormat.PrintOut()
                    Next
                End If

                '========================
                ' 4.5) Lưu lịch sử (job-level) - không đổi nguyên lý
                '========================
                Try
                    Mydata.InsertPrintJobHistory(
                    CreatedBy:=userName,
                    ComponentID:=SafeTrim(txtComponentID.Text),
                    ControlID:=ControlID,
                    UGPN:=PN_UI,
                    MfgPN:=MfgPN_UI,
                    Mfger:=Mfger_UI,
                    LotCode:=Lot_UI,
                    DateCode:=Date_UI,
                    StorageLoc:=Loc_UI,
                    QtyBefore:=qtyBefore,
                    QtyAfter:=qtyAfter,
                    QtyInput:=If(hasQtyPack, qtyPackInt, CType(Nothing, Integer?)),
                    ParentComponentID:=SafeTrim(txtComponetIDParents.Text),
                    Area:=areaValue,
                    MSL:=MSL_Print,
                    HF:=SafeTrim(HF),
                    Copies:=NumBerOfLabels,
                    Template:=templatePath,
                    IsNewData:=isNew,
                    Status:=If(chkSaveOrNot.Checked, "SKIP_PRINT", "SUCCESS"),
                    ErrorMsg:=Nothing
                )
                Catch ex As Exception
                    MessageBox.Show("InsertPrintJobHistory FAIL: " & ex.Message)
                End Try

            Next ' MyRow

        Catch ex As Exception
            ' log FAILED
            Try
                Mydata.InsertPrintJobHistory(
                CreatedBy:=userName,
                ComponentID:=SafeTrim(txtComponentID.Text),
                ControlID:=Nothing,
                UGPN:=SafeTrim(txtPN.Text),
                MfgPN:=SafeTrim(txtMfgPN.Text),
                Mfger:=SafeTrim(txtMfger.Text),
                LotCode:=SafeTrim(txtLotCode.Text),
                DateCode:=SafeTrim(txtDateCode.Text),
                StorageLoc:=SafeTrim(txtLoc.Text),
                QtyBefore:=Nothing,
                QtyAfter:=Nothing,
                QtyInput:=Nothing,
                ParentComponentID:=SafeTrim(txtComponetIDParents.Text),
                Area:=areaValue,
                MSL:=SafeTrim(txtMSL.Text),
                HF:=SafeTrim(HF),
                Copies:=NumBerOfLabels,
                Template:=templatePath,
                IsNewData:=Nothing,
                Status:="FAILED",
                ErrorMsg:=ex.Message
            )
            Catch
                MessageBox.Show("InsertPrintJobHistory FAIL: " & ex.Message)
            End Try

            MessageBox.Show(ex.Message)

        Finally
            '========================
            ' 5) Cleanup BarTender (giữ nguyên)
            '========================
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


    'Private Sub Save()
    '    If Validation() <> True Then Exit Sub

    '    Dim areaValue As String =
    '    If(radSPL.Checked, "SPL",
    '       If(radRTN.Checked, "RTN",
    '          If(radRCV.Checked, "RCV", "")))

    '    Dim NumBerOfSerlized As Integer = CInt(NudSerializedLabel.Value)
    '    Dim NumBerOfLabels As Integer = CInt(nudCopiesOfLabel.Value)

    '    Dim dsControlID As DataSet = Nothing
    '    Dim dsControlID1 As DataSet = Nothing

    '    Dim dsLoc As DataSet = Nothing
    '    Dim dsIncreate As DataSet = Nothing
    '    Dim dsComponent_reduce As DataSet = Nothing
    '    Dim dsOriginQty As DataSet = Nothing

    '    Dim Qty_reduce As Integer = 0

    '    '========================
    '    ' 0) Check exist UGPN in WIsystem 
    '    '========================
    '    Try
    '        Using cn As New SqlConnection(Datalayer.GetConnection1().ConnectionString)
    '            Using cmd As New SqlCommand("spGetMSL_ComponentID1", cn)
    '                cmd.CommandType = CommandType.StoredProcedure
    '                cmd.CommandTimeout = 60
    '                cmd.Parameters.Add("@UnigenPN", SqlDbType.NVarChar, 40).Value = SafeTrim(txtPN.Text)
    '                cmd.Parameters.Add("@MfgPN", SqlDbType.NVarChar, 50).Value = SafeTrim(txtMfgPN.Text)
    '                cmd.Parameters.Add("@DEV", SqlDbType.Int).Value = If(chkDEV.Checked, 1, 0)

    '                cn.Open()
    '                Using rd = cmd.ExecuteReader()
    '                    If Not rd.Read() Then
    '                        MessageBox.Show("Không tồn tại UGPN:" & txtPN.Text.Trim() &
    '                                    " trong WIsystem, làm ơn liên hệ QA để add thêm thông tin mới cho Mã linh kiện này!")
    '                        Exit Sub
    '                    End If
    '                End Using
    '            End Using
    '        End Using
    '    Catch

    '    End Try

    '    Try
    '        '========================
    '        ' 1) Get data NEW 
    '        '========================
    '        dsControlID = Mydata.GetdsComponentinfoByComponentID_Product(SafeTrim(txtComponentID.Text))

    '        Dim isNew As Boolean = HasRow(dsControlID)
    '        Dim dsUse As DataSet = dsControlID

    '        If Not isNew Then
    '            ' fallback OLD 
    '            dsControlID1 = Mydata.GetdsComponentinfoByComponentID_Reprint(SafeTrim(txtComponentID.Text))
    '            dsUse = dsControlID1
    '        End If

    '        If Not HasRow(dsUse) Then
    '            MessageBox.Show("Không tìm thấy dữ liệu ComponentID.")
    '            Exit Sub
    '        End If

    '        '========================
    '        ' 2) Mở BarTender 1 lần 
    '        '========================
    '        Dim Path As String = Application.StartupPath & "\componentID.btw"
    '        BTFormat = btaPP.Formats.Open(Path)

    '        '========================
    '        ' 3) Cache UI values 
    '        '========================
    '        Dim PN_UI As String = SafeTrim(txtPN.Text)
    '        Dim MfgPN_UI As String = SafeTrim(txtMfgPN.Text)
    '        Dim Mfger_UI As String = SafeTrim(txtMfger.Text)
    '        Dim Loc_UI As String = SafeTrim(txtLoc.Text)
    '        Dim Lot_UI As String = SafeTrim(txtLotCode.Text)
    '        Dim Date_UI As String = SafeTrim(txtDateCode.Text)
    '        Dim QtyPack_UI As String = SafeTrim(txtQtyPackage.Text)
    '        Dim Origin_UI As String = SafeTrim(txtOriginQty.Text)

    '        Dim Cust As String = If(String.IsNullOrWhiteSpace(txtCustomer.Text), "", txtCustomer.Text.Trim().ToUpper())

    '        ' MSL: 
    '        ' - radOther: lấy từ textbox
    '        ' - radpcb: lấy từ WI (msllevel)
    '        '  nếu radpcb thì lấy 1 lần dùng cho toàn bộ in tem
    '        Dim MSL_Print As String = ""
    '        If radOther.Checked = True Then
    '            MSL_Print = SafeTrim(txtMSL.Text)
    '        ElseIf radpcb.Checked = True Then
    '            MSL_Print = GetMSLLevelFromWI_Safely(PN_UI, MfgPN_UI, If(chkDEV.Checked, 1, 0))
    '            If String.IsNullOrWhiteSpace(MSL_Print) Then
    '                MessageBox.Show("Không tồn tại UGPN:" & PN_UI & " trong WIsystem, vui lòng liên hệ QA!")
    '                Exit Sub
    '            End If
    '        End If

    '        '========================
    '        ' 4) Duyệt từng row 
    '        '========================
    '        For Each MyRow As DataRow In dsUse.Tables(0).Rows

    '            ' Values from row (DBNull-safe) 
    '            Dim ComponentID As String = GetRowStr(MyRow, "ComponentID")
    '            Dim ControlID As Integer = GetRowInt(MyRow, "ControlID", 0)

    '            ' OriginQty: 
    '            Dim OriginQty As Integer
    '            If isNew Then
    '                OriginQty = GetRowInt(MyRow, "OriginQty", 0)
    '            Else
    '                OriginQty = GetRowInt(MyRow, "QtyPerPackage", 0)
    '            End If

    '            ' ESDS / None_InSpection (để in)
    '            Dim ESDS As Integer = GetRowInt(MyRow, "ESDS", 0)
    '            Dim NonInsp As Integer = GetRowInt(MyRow, "None_InSpection", 0)

    '            '========================
    '            ' 4.1) Update Qty 
    '            '========================
    '            If ChkQty.Checked Then
    '                If IsNumeric(QtyPack_UI) = True AndAlso OriginQty <> 0 Then
    '                    Qty_reduce = OriginQty - CInt(QtyPack_UI)

    '                    If Qty_reduce < 0 Then
    '                        MessageBox.Show("Over Qty!! You must check Qty Again!")
    '                        Exit Sub
    '                    Else
    '                        If isNew Then
    '                            dsOriginQty = Mydata.Update_Qty_reduce_new(QtyPack_UI, QtyPack_UI, lblUser.Text.ToUpper.Trim(), ControlID)
    '                        Else
    '                            dsOriginQty = Mydata.Update_Qty_reduce_old(QtyPack_UI, lblUser.Text.ToUpper.Trim(), ControlID)
    '                        End If

    '                        ' Increase parent: giữ nguyên p_Select_ControlID + Update_Qty_reduce_new
    '                        Try
    '                            Using cn As SqlConnection = Datalayer.GetConnection()
    '                                Using cmd As New SqlCommand("p_Select_ControlID", cn)
    '                                    cmd.CommandType = CommandType.StoredProcedure
    '                                    cmd.CommandTimeout = 60
    '                                    cmd.Parameters.Add("@ComponentID", SqlDbType.NVarChar, 50).Value = SafeTrim(txtComponetIDParents.Text)

    '                                    cn.Open()
    '                                    Dim dtParent As New DataTable()
    '                                    Using rd = cmd.ExecuteReader()
    '                                        dtParent.Load(rd)
    '                                    End Using

    '                                    If dtParent.Rows.Count > 0 Then
    '                                        Dim Qty_New_Parent As Integer = CInt(Val(dtParent.Rows(0)("OriginQty").ToString().Trim()))
    '                                        Dim TotalQty_parent As Integer = Qty_reduce + Qty_New_Parent
    '                                        dsIncreate = Mydata.Update_Qty_reduce_new(TotalQty_parent, TotalQty_parent, lblUser.Text.ToUpper.Trim(),
    '                                                                              dtParent.Rows(0)("ControllID").ToString().Trim())
    '                                    End If
    '                                End Using
    '                            End Using
    '                        Catch
    '                        End Try
    '                    End If
    '                End If
    '            Else
    '                ' Không nối liệu – giữ nguyên new branch
    '                If isNew Then
    '                    If IsNumeric(QtyPack_UI) = True AndAlso OriginQty <> 0 Then
    '                        dsOriginQty = Mydata.Update_Qty_reduce_new(QtyPack_UI, Origin_UI, lblUser.Text.ToUpper.Trim(), ControlID)
    '                    End If
    '                End If
    '            End If

    '            '========================
    '            ' 4.2) Update Location/Info 
    '            '========================
    '            Try
    '                If isNew Then
    '                    dsLoc = Mydata.Update_infor_componentid(Loc_UI, PN_UI, MfgPN_UI, Mfger_UI, Lot_UI, Date_UI, ControlID, lblUser.Text.ToUpper.Trim())
    '                Else
    '                    dsLoc = Mydata.Update_infor_componentid(Loc_UI, PN_UI, MfgPN_UI, Mfger_UI, Lot_UI, Date_UI, ControlID, lblUser.Text.ToUpper.Trim())
    '                End If
    '            Catch
    '            End Try

    '            '========================
    '            ' 4.3) Insert Component_reduce
    '            '========================
    '            Try
    '                If ChkQty.Checked = True Then
    '                    If isNew Then
    '                        dsComponent_reduce = Mydata.InsertComponent_reduce(SafeTrim(txtComponentID.Text), SafeTrim(txtComponetIDParents.Text), PN_UI, MfgPN_UI, Mfger_UI, Qty_reduce, Origin_UI, lblUser.Text.ToUpper.Trim())
    '                    Else
    '                        dsComponent_reduce = Mydata.InsertComponent_reduce(SafeTrim(txtComponentID.Text), SafeTrim(txtComponetIDParents.Text), PN_UI, MfgPN_UI, Mfger_UI, Qty_reduce, OriginQty, lblUser.Text.ToUpper.Trim())
    '                    End If
    '                End If
    '            Catch
    '            End Try

    '            '========================
    '            ' 4.4) Print 
    '            '========================
    '            If chkSaveOrNot.Checked = True Then
    '                ' do nothing
    '            Else
    '                ' HF: 
    '                getInforHF_FromWI(PN_UI.Trim(), MfgPN_UI.Trim())

    '                For ReptCnt As Integer = 0 To NumBerOfLabels - 1
    '                    Dim SEQ As String = (ReptCnt + 1).ToString() & "/" & NumBerOfLabels.ToString()

    '                    BTFormat.SetNamedSubStringValue("UnigenPN", PN_UI)
    '                    BTFormat.SetNamedSubStringValue("ComponentID", ComponentID)
    '                    BTFormat.SetNamedSubStringValue("Description", MfgPN_UI)
    '                    BTFormat.SetNamedSubStringValue("StorageLoc", Loc_UI)

    '                    ' GIỮ NGUYÊN: in QtyPerPack = OriginQty
    '                    BTFormat.SetNamedSubStringValue("QtyPerPack", OriginQty.ToString())

    '                    BTFormat.SetNamedSubStringValue("LotCode", Lot_UI)
    '                    BTFormat.SetNamedSubStringValue("DateCode", Date_UI)
    '                    BTFormat.SetNamedSubStringValue("Customer", Cust)
    '                    BTFormat.SetNamedSubStringValue("SEQ", SEQ)
    '                    BTFormat.SetNamedSubStringValue("TIER", Mfger_UI)

    '                    BTFormat.SetNamedSubStringValue("MSL", MSL_Print)
    '                    BTFormat.SetNamedSubStringValue("HF", SafeTrim(HF))

    '                    If radSPL.Checked = True Then
    '                        BTFormat.SetNamedSubStringValue("AREA", "SPL")
    '                    ElseIf radRTN.Checked = True Then
    '                        BTFormat.SetNamedSubStringValue("AREA", "RTN")
    '                    Else
    '                        BTFormat.SetNamedSubStringValue("AREA", "")
    '                    End If

    '                    ' ESDS
    '                    If ESDS <= 0 Then
    '                        BTFormat.SetNamedSubStringValue("ESDS", "")
    '                    Else
    '                        BTFormat.SetNamedSubStringValue("ESDS", "ESDS")
    '                    End If

    '                    ' None_InSpection
    '                    If NonInsp <= 0 Then
    '                        BTFormat.SetNamedSubStringValue("None_InSpection", "")
    '                    Else
    '                        BTFormat.SetNamedSubStringValue("None_InSpection", "Non-Insp")
    '                    End If

    '                    BTFormat.PrintOut()
    '                Next
    '            End If

    '        Next ' MyRow

    '    Catch ex As Exception
    '        MessageBox.Show(ex.Message)

    '    Finally
    '        '========================
    '        ' 5) Cleanup BarTender 
    '        '========================
    '        Try
    '            If BTFormat IsNot Nothing Then
    '                BTFormat.Close(BarTender.BtSaveOptions.btDoNotSaveChanges)
    '                System.Runtime.InteropServices.Marshal.FinalReleaseComObject(BTFormat)
    '                BTFormat = Nothing
    '            End If
    '        Catch
    '        End Try

    '        CleanUp()
    '    End Try
    'End Sub

    '========================
    ' Helpers 
    '========================
    Private Function SafeTrim(s As String) As String
        Return If(s, "").Trim()
    End Function

    Private Function GetRowStr(r As DataRow, col As String) As String
        If r Is Nothing OrElse r.Table Is Nothing OrElse Not r.Table.Columns.Contains(col) OrElse r.IsNull(col) Then Return ""
        Return Convert.ToString(r(col)).Trim()
    End Function

    Private Function GetRowInt(r As DataRow, col As String, Optional defaultVal As Integer = 0) As Integer
        If r Is Nothing OrElse r.Table Is Nothing OrElse Not r.Table.Columns.Contains(col) OrElse r.IsNull(col) Then Return defaultVal
        Dim n As Integer
        If Integer.TryParse(Convert.ToString(r(col)).Trim(), n) Then Return n
        Return defaultVal
    End Function

    Private Function GetMSLLevelFromWI_Safely(unigenPN As String, mfgPN As String, dev As Integer) As String
        Try
            Using cn As New SqlConnection(Datalayer.GetConnection1().ConnectionString)
                Using cmd As New SqlCommand("spGetMSL_ComponentID1", cn)
                    cmd.CommandType = CommandType.StoredProcedure
                    cmd.CommandTimeout = 60
                    cmd.Parameters.Add("@UnigenPN", SqlDbType.NVarChar, 40).Value = SafeTrim(unigenPN)
                    cmd.Parameters.Add("@MfgPN", SqlDbType.NVarChar, 50).Value = SafeTrim(mfgPN)
                    cmd.Parameters.Add("@DEV", SqlDbType.Int).Value = dev

                    cn.Open()
                    Dim dt As New DataTable()
                    Using rd = cmd.ExecuteReader()
                        dt.Load(rd)
                    End Using

                    If dt.Rows.Count > 0 AndAlso dt.Columns.Contains("msllevel") Then
                        Return Convert.ToString(dt.Rows(0)("msllevel")).Trim()
                    End If
                End Using
            End Using
        Catch
        End Try
        Return ""
    End Function

    '   Private Sub Save()
    '       If Validation() = True Then

    '           Dim NumBerOfSerlized, NumBerOfLabels As Integer
    '           NumBerOfLabels = nudCopiesOfLabel.Value
    '           NumBerOfSerlized = NudSerializedLabel.Value
    '           Dim dsControlID As DataSet
    '           Dim dsControlID1 As DataSet
    '           Dim dsLoc As DataSet
    '           Dim dsIncreate As DataSet
    '           Dim dsComponent_reduce As DataSet
    '           Dim dsOriginQty As DataSet
    '           Dim Qty_reduce As Integer

    '''Check exist  UGPN in WIsystem


    '           Try
    '               Dim status As String = ""
    '               connection = New SqlConnection(Datalayer.GetConnection1().ConnectionString)
    '               cmd = New SqlCommand("spGetMSL_ComponentID1", connection)
    '               cmd.CommandType = System.Data.CommandType.StoredProcedure
    '               connection.Open()
    '               cmd.Parameters.Add(New SqlParameter("@UnigenPN", txtPN.Text.Trim()))
    '               cmd.Parameters.Add(New SqlParameter("@MfgPN", txtMfgPN.Text.Trim()))
    '               If chkDEV.Checked = True Then
    '                   cmd.Parameters.Add(New SqlParameter("@DEV", 1))
    '               Else
    '                   cmd.Parameters.Add(New SqlParameter("@DEV", 0))
    '               End If
    '               Dim dt_ As DataTable = New DataTable()
    '               dt_.Load(cmd.ExecuteReader())
    '               connection.Dispose()
    '               connection.Close()
    '               If dt_.Rows.Count > 0 Then
    '               Else
    '                   MessageBox.Show("Không tồn tại UGPN:" + txtPN.Text.Trim() + " trong WIsystem, làm ơn liên hệ mới bộ phận QA để add thêm thông tin mới cho Mã linh kiện này!")
    '                   Exit Sub
    '               End If
    '           Catch ex As Exception
    '           End Try




    '           Try
    '               'dsControlID = Mydata.InsertNewComponent2_fromproduct(NumBerOfSerlized, txtQtyPackage.Text.Trim, txtPO.Text.Trim.ToUpper, txtPN.Text.Trim, txtMfgPN.Text.Trim, txtMfger.Text.Trim, txtLotCode.Text.Trim, txtDateCode.Text.Trim, txtFirmware.Text.Trim, lblUser.Text.Trim.ToUpper.Trim, txtLoc.Text.Trim.ToUpper, ParentComponentID, txtCOO.Text.Trim.ToUpper, txtTier.Text.Trim.ToUpper)
    '               dsControlID = Mydata.GetdsComponentinfoByComponentID_Product(txtComponentID.Text.Trim) 'new

    '               If dsControlID.Tables(0).Rows.Count > 0 Then
    '                   Dim ReptCnt As Integer
    '                   Dim Path As String = Application.StartupPath & "\componentID.btw"
    '                   ' BTFormat = btaPP.Formats.Open("C:\Barcode\componentID.btw")
    '                   BTFormat = btaPP.Formats.Open(Path)
    '                   Dim MyRow As DataRow

    '                   For Each MyRow In dsControlID.Tables(0).Rows
    '                       For ReptCnt = 0 To NumBerOfLabels - 1
    '                           'do nothing
    '                       Next
    '                   Next
    '                   For ReptCnt = 0 To NumBerOfLabels - 1


    '                       Dim ComponentID As String
    '                       Dim QtyPerPack As String
    '                       Dim LotCode As String
    '                       Dim Loc As String
    '                       Dim PN As String
    '                       Dim MfgPN As String

    '                       Dim DateCode As String
    '                       Dim Cust As String
    '                       Dim SEQ As String
    '                       Dim MyTier As String

    '                       Dim MSL As String
    '                       Dim ControlID As Integer
    '                       Dim Qty_New_Parent As Integer


    '                       ComponentID = MyRow.Item("ComponentID")
    '                       ControlID = MyRow.Item("ControlID")
    '                       OriginQty = MyRow.Item("OriginQty")
    '                       ' txtQtyPackage.Text = MyRow.Item("QtyPerPackage")
    '                       'PN = MyRow.Item("UGPN")
    '                       PN = txtPN.Text
    '                       'txtLotCode.Text = MyRow.Item("LotCode")
    '                       'Loc = MyRow.Item("StorageLoc")
    '                       Loc = txtLoc.Text
    '                       'MfgPN = MyRow.Item("MfgPN")
    '                       MfgPN = txtMfgPN.Text
    '                       'MyTier = IIf(MyRow.IsNull("TIER"), "", MyRow.Item("TIER"))
    '                       MyTier = txtMfger.Text
    '                       'txtDateCode.Text = MyRow.Item("DateCode")
    '                       QtyPerPack = txtQtyPackage.Text
    '                       LotCode = txtLotCode.Text


    '                       If radOther.Checked = True Then
    '                           MSL = txtMSL.Text
    '                       End If


    '                       'MSL = IIf(MyRow.IsNull("MSL"), "", MyRow.Item("MSL"))


    '                       DateCode = txtDateCode.Text


    '                       If txtCustomer.Text.Trim.ToUpper = "" Then
    '                           Cust = ""
    '                       Else
    '                           Cust = txtCustomer.Text.Trim.ToUpper
    '                       End If

    '                       SEQ = (ReptCnt + 1).ToString / NumBerOfLabels
    '                       '' MessageBox.Show(ComponentID)
    '                       'Update so luong cho Componentid_reduce & Increate



    '                       If ChkQty.Checked Then  'loi lieu

    '                           If IsNumeric(txtQtyPackage.Text.Trim) = True And OriginQty <> 0 Then
    '                               Qty_reduce = OriginQty - CInt(txtQtyPackage.Text)

    '                               If Qty_reduce < 0 Then
    '                                   MessageBox.Show("Over Qty!! You must check Qty Again!")

    '                                   Return
    '                               Else
    '                                   dsOriginQty = Mydata.Update_Qty_reduce_new(txtQtyPackage.Text, txtQtyPackage.Text, lblUser.Text.ToUpper.Trim, ControlID)
    '                                   ' get controlID Component Increate qty
    '                                   Try

    '                                       connection = Datalayer.GetConnection()
    '                                       cmd = New SqlCommand("p_Select_ControlID", connection)
    '                                       cmd.CommandType = System.Data.CommandType.StoredProcedure
    '                                       connection.Open()
    '                                       cmd.Parameters.Add(New SqlParameter("@ComponentID", txtComponetIDParents.Text.Trim()))
    '                                       Dim dt_ As DataTable = New DataTable()
    '                                       dt_.Load(cmd.ExecuteReader())
    '                                       connection.Dispose()
    '                                       connection.Close()

    '                                       If dt_.Rows.Count > 0 Then
    '                                           Qty_New_Parent = dt_.Rows(0)("OriginQty").ToString().Trim()

    '                                           Dim TotalQty_parent As Integer
    '                                           TotalQty_parent = Qty_reduce + Qty_New_Parent
    '                                           're update qty parent
    '                                           dsIncreate = Mydata.Update_Qty_reduce_new(TotalQty_parent, TotalQty_parent, lblUser.Text.ToUpper.Trim, dt_.Rows(0)("ControllID").ToString().Trim())
    '                                       Else
    '                                           Qty_New_Parent = 0
    '                                       End If
    '                                   Catch ex As Exception

    '                                   End Try

    '                               End If
    '                           End If
    '                           'end update qty
    '                       Else 'khong noi lieu

    '                           If IsNumeric(txtQtyPackage.Text.Trim) = True And OriginQty <> 0 Then
    '                               'dsOriginQty = Mydata.Update_Qty_reduce_new(txtQtyPackage.Text, txtQtyPackage.Text, lblUser.Text.ToUpper.Trim, ControlID)
    '                               dsOriginQty = Mydata.Update_Qty_reduce_new(txtQtyPackage.Text, txtOriginQty.Text, lblUser.Text.ToUpper.Trim, ControlID)
    '                           End If

    '                       End If


    '                       'Update Location
    '                       Try
    '                           dsLoc = Mydata.Update_infor_componentid_New(txtLoc.Text, txtPN.Text, txtMfgPN.Text, txtMfger.Text, txtLotCode.Text, txtDateCode.Text, ControlID)

    '                       Catch ex As Exception

    '                       End Try
    '                       'End update
    '                       'Insert into tblCOmponent_reduce 
    '                       Try

    '                           If ChkQty.Checked = True Then
    '                               dsComponent_reduce = Mydata.InsertComponent_reduce(txtComponentID.Text, txtComponetIDParents.Text, PN, MfgPN, MyTier, Qty_reduce, txtOriginQty.Text)


    '                           Else
    '                               'do nothing
    '                           End If

    '                       Catch ex As Exception

    '                       End Try

    '                       'end 

    '                       If chkSaveOrNot.Checked = True Then

    '                           ' do nothing khong in temp
    '                       Else
    '                           BTFormat.SetNamedSubStringValue("UnigenPN", txtPN.Text)
    '                           BTFormat.SetNamedSubStringValue("ComponentID", ComponentID)
    '                           BTFormat.SetNamedSubStringValue("Description", txtMfgPN.Text)
    '                           BTFormat.SetNamedSubStringValue("StorageLoc", txtLoc.Text)
    '                           'BTFormat.SetNamedSubStringValue("QtyPerPack", QtyPerPack)
    '                           BTFormat.SetNamedSubStringValue("QtyPerPack", OriginQty)
    '                           BTFormat.SetNamedSubStringValue("LotCode", txtLotCode.Text)
    '                           BTFormat.SetNamedSubStringValue("DateCode", txtDateCode.Text)
    '                           BTFormat.SetNamedSubStringValue("Customer", Cust)
    '                           BTFormat.SetNamedSubStringValue("SEQ", SEQ)
    '                           BTFormat.SetNamedSubStringValue("TIER", MyTier)


    '                           If radpcb.Checked = True Then
    '                               ''Jerry Add new MSL
    '                               Try
    '                                   Dim status As String = ""
    '                                   connection = New SqlConnection(Datalayer.GetConnection1().ConnectionString)
    '                                   cmd = New SqlCommand("spGetMSL_ComponentID1", connection)
    '                                   cmd.CommandType = System.Data.CommandType.StoredProcedure
    '                                   connection.Open()
    '                                   cmd.Parameters.Add(New SqlParameter("@UnigenPN", PN.Trim()))
    '                                   'MessageBox.Show(PN)
    '                                   cmd.Parameters.Add(New SqlParameter("@MfgPN", MfgPN.Trim()))
    '                                   If chkDEV.Checked = True Then
    '                                       cmd.Parameters.Add(New SqlParameter("@DEV", 1))
    '                                   Else
    '                                       cmd.Parameters.Add(New SqlParameter("@DEV", 0))
    '                                   End If
    '                                   Dim dt_ As DataTable = New DataTable()
    '                                   dt_.Load(cmd.ExecuteReader())
    '                                   connection.Dispose()
    '                                   connection.Close()

    '                                   If dt_.Rows.Count > 0 Then
    '                                       MSL = dt_.Rows(0)("msllevel").ToString().Trim()
    '                                   Else
    '                                       MessageBox.Show("Không tồn tại UGPN:" + txtPN.Text.Trim() + " trong WIsystem, làm ơn liên hệ mới bộ phận QA để add thêm thông tin mới cho Mã linh kiện này!")
    '                                       MSL = ""
    '                                       Exit Sub
    '                                   End If

    '                               Catch ex As Exception

    '                               End Try
    '                               'end jerry add get MSL
    '                           End If




    '                           BTFormat.SetNamedSubStringValue("MSL", MSL)

    '                           getInforHF_FromWI(PN.Trim(), MfgPN.Trim())
    '                           BTFormat.SetNamedSubStringValue("HF", HF)

    '                           If radSPL.Checked = True Then
    '                               BTFormat.SetNamedSubStringValue("AREA", "SPL")
    '                           ElseIf radRTN.Checked = True Then
    '                               BTFormat.SetNamedSubStringValue("AREA", "RTN")
    '                           ElseIf radRCV.Checked = True Then
    '                               BTFormat.SetNamedSubStringValue("AREA", "")
    '                           Else
    '                               BTFormat.SetNamedSubStringValue("AREA", "")
    '                           End If
    '                           If MyRow.IsNull("ESDS") = True Then
    '                               BTFormat.SetNamedSubStringValue("ESDS", "")
    '                           ElseIf MyRow.IsNull("ESDS") = False And Convert.ToInt32(MyRow.Item("ESDS")) = 0 Then
    '                               BTFormat.SetNamedSubStringValue("ESDS", "")
    '                           Else

    '                               BTFormat.SetNamedSubStringValue("ESDS", "ESDS")
    '                           End If

    '                           If MyRow.IsNull("None_InSpection") = True Then
    '                               BTFormat.SetNamedSubStringValue("None_InSpection", "")
    '                           ElseIf MyRow.IsNull("None_InSpection") = False And Convert.ToInt32(MyRow.Item("None_InSpection")) = 0 Then
    '                               BTFormat.SetNamedSubStringValue("None_InSpection", "")
    '                           Else

    '                               BTFormat.SetNamedSubStringValue("None_InSpection", "Non-Insp")
    '                           End If


    '                           ''Print the document
    '                           'Dim btPrintRtn As BarTender.BtPrintResult
    '                           'Dim btMsgs As BarTender.Messages = Nothing
    '                           'btPrintRtn = BTFormat.Print("Job1", True, -1, btMsgs)
    '                           ''Check to see if there are any error messages
    '                           'Dim msg As BarTender.Message

    '                           'If (btPrintRtn <> BarTender.BtPrintResult.btSuccess) Then

    '                           '    For Each msg In btMsgs

    '                           '        MessageBox.Show(msg.Message)

    '                           '    Next msg

    '                           'End If

    '                           BTFormat.PrintOut()


    '                       End If


    '                   Next

    '                   '   BTFormat.Close(BarTender.BtSaveOptions.btSaveChanges)
    '                   '   BTFormat.PrintOut()
    '                   BTFormat.Close(BarTender.BtSaveOptions.btDoNotSaveChanges)

    '                   ' BTFormat.Close()
    '                   System.Runtime.InteropServices.Marshal.ReleaseComObject(BTFormat)
    '                   BTFormat = Nothing
    '                   CleanUp()
    '               Else
    '                   dsControlID1 = Mydata.GetdsComponentinfoByComponentID_Reprint(txtComponentID.Text.Trim) 'Old
    '                   Dim ReptCnt As Integer
    '                   Dim Path As String = Application.StartupPath & "\componentID.btw"
    '                   ' BTFormat = btaPP.Formats.Open("C:\Barcode\componentID.btw")
    '                   BTFormat = btaPP.Formats.Open(Path)
    '                   Dim MyRow As DataRow
    '                   For Each MyRow In dsControlID1.Tables(0).Rows
    '                       For ReptCnt = 0 To NumBerOfLabels - 1
    '                       Next
    '                   Next
    '                   For ReptCnt = 0 To NumBerOfLabels - 1


    '                       Dim ComponentID As String
    '                       Dim QtyPerPack As String
    '                       Dim LotCode As String
    '                       Dim Loc As String
    '                       Dim PN As String
    '                       Dim MfgPN As String

    '                       Dim DateCode As String
    '                       Dim Cust As String
    '                       Dim SEQ As String
    '                       Dim MyTier As String = ""

    '                       Dim MSL As String = ""

    '                       Dim ControlID As Integer
    '                       Dim QtyOrigin As Integer
    '                       ComponentID = MyRow.Item("ComponentID")
    '                       ControlID = MyRow.Item("ControlID")
    '                       QtyOrigin = MyRow.Item("QtyPerPackage")
    '                       ' txtQtyPackage.Text = MyRow.Item("QtyPerPackage")
    '                       'PN = MyRow.Item("UGPN")
    '                       PN = txtPN.Text
    '                       'txtLotCode.Text = MyRow.Item("LotCode")
    '                       'Loc = MyRow.Item("StorageLoc")
    '                       Loc = txtLoc.Text
    '                       'MfgPN = MyRow.Item("MfgPN")
    '                       MfgPN = txtMfgPN.Text
    '                       'MyTier = IIf(MyRow.IsNull("TIER"), "", MyRow.Item("TIER"))
    '                       MyTier = txtMfger.Text
    '                       'txtDateCode.Text = MyRow.Item("DateCode")
    '                       QtyPerPack = txtQtyPackage.Text
    '                       LotCode = txtLotCode.Text
    '                       If (radOther.Checked = True) Then
    '                           MSL = txtMSL.Text
    '                       End If


    '                       'MSL = IIf(MyRow.IsNull("MSL"), "", MyRow.Item("MSL"))


    '                       DateCode = txtDateCode.Text


    '                       If txtCustomer.Text.Trim.ToUpper = "" Then
    '                           Cust = ""
    '                       Else
    '                           Cust = txtCustomer.Text.Trim.ToUpper
    '                       End If

    '                       SEQ = (ReptCnt + 1).ToString / NumBerOfLabels
    '                       '' MessageBox.Show(ComponentID)
    '                       'pdate so luong cho Componentid_reduce & Increate
    '                       If IsNumeric(txtQtyPackage.Text.Trim) = True And OriginQty <> 0 Then
    '                           Qty_reduce = OriginQty - CInt(txtQtyPackage.Text)

    '                           If Qty_reduce < 0 Then
    '                               MessageBox.Show("Over Qty!! You must check Qty Again!")
    '                           Else
    '                               dsOriginQty = Mydata.Update_Qty_reduce_old(txtQtyPackage.Text, lblUser.Text.ToUpper.Trim, ControlID)
    '                           End If
    '                       End If
    '                       'end update qty

    '                       'Update Location
    '                       Try
    '                           dsLoc = Mydata.Update_infor_componentid_Old(txtLoc.Text, txtPN.Text, txtMfgPN.Text, txtMfger.Text, txtLotCode.Text, txtDateCode.Text, ControlID)

    '                       Catch ex As Exception

    '                       End Try
    '                       'End update
    '                       'Insert into tblCOmponent_reduce 
    '                       Try

    '                           If ChkQty.Checked = True Then
    '                               dsComponent_reduce = Mydata.InsertComponent_reduce(txtComponentID.Text, txtComponetIDParents.Text, PN, MfgPN, MyTier, Qty_reduce, OriginQty)
    '                           Else
    '                               'do nothing
    '                           End If

    '                       Catch ex As Exception

    '                       End Try

    '                       'end 
    '                       If chkSaveOrNot.Checked = True Then
    '                           'do nothing  - khong in temp
    '                       Else
    '                           BTFormat.SetNamedSubStringValue("UnigenPN", txtPN.Text)
    '                           BTFormat.SetNamedSubStringValue("ComponentID", ComponentID)
    '                           BTFormat.SetNamedSubStringValue("Description", txtMfgPN.Text)
    '                           BTFormat.SetNamedSubStringValue("StorageLoc", txtLoc.Text)
    '                           BTFormat.SetNamedSubStringValue("QtyPerPack", OriginQty)
    '                           'BTFormat.SetNamedSubStringValue("QtyPerPack", QtyPerPack)

    '                           BTFormat.SetNamedSubStringValue("LotCode", txtLotCode.Text)
    '                           BTFormat.SetNamedSubStringValue("DateCode", txtDateCode.Text)
    '                           BTFormat.SetNamedSubStringValue("Customer", Cust)
    '                           BTFormat.SetNamedSubStringValue("SEQ", SEQ)
    '                           BTFormat.SetNamedSubStringValue("TIER", MyTier)

    '                           If radpcb.Checked = True Then
    '                               'Jerry Add new MSL
    '                               Try
    '                                   Dim status As String = ""
    '                                   connection = New SqlConnection(Datalayer.GetConnection1().ConnectionString)
    '                                   cmd = New SqlCommand("spGetMSL_ComponentID", connection)
    '                                   cmd.CommandType = System.Data.CommandType.StoredProcedure
    '                                   connection.Open()
    '                                   cmd.Parameters.Add(New SqlParameter("@UnigenPN", PN.Trim()))
    '                                   'MessageBox.Show(PN)
    '                                   cmd.Parameters.Add(New SqlParameter("@MfgPN", MfgPN.Trim()))

    '                                   If chkDEV.Checked = True Then
    '                                       cmd.Parameters.Add(New SqlParameter("@DEV", 1))
    '                                   Else
    '                                       cmd.Parameters.Add(New SqlParameter("@DEV", 0))
    '                                   End If

    '                                   Dim dt_ As DataTable = New DataTable()

    '                                   dt_.Load(cmd.ExecuteReader())
    '                                   connection.Dispose()
    '                                   connection.Close()

    '                                   If dt_.Rows.Count > 0 Then
    '                                       MSL = dt_.Rows(0)("msllevel").ToString().Trim()
    '                                   Else
    '                                       MSL = ""
    '                                   End If

    '                               Catch ex As Exception

    '                               End Try

    '                               'end jerry add get MSL
    '                           End If


    '                           BTFormat.SetNamedSubStringValue("MSL", MSL)
    '                           getInforHF_FromWI(PN.Trim(), MfgPN.Trim())
    '                           BTFormat.SetNamedSubStringValue("HF", HF)

    '                           If radSPL.Checked = True Then
    '                               BTFormat.SetNamedSubStringValue("AREA", "SPL")
    '                           ElseIf radRTN.Checked = True Then
    '                               BTFormat.SetNamedSubStringValue("AREA", "RTN")
    '                           ElseIf radRCV.Checked = True Then
    '                               BTFormat.SetNamedSubStringValue("AREA", "")
    '                           Else
    '                               BTFormat.SetNamedSubStringValue("AREA", "")
    '                           End If

    '                           BTFormat.PrintOut()
    '                       End If

    '                   Next

    '                   '   BTFormat.Close(BarTender.BtSaveOptions.btSaveChanges)
    '                   '   BTFormat.PrintOut()
    '                   BTFormat.Close(BarTender.BtSaveOptions.btDoNotSaveChanges)

    '                   ' BTFormat.Close()
    '                   System.Runtime.InteropServices.Marshal.ReleaseComObject(BTFormat)
    '                   BTFormat = Nothing
    '                   CleanUp()
    '               End If


    '           Catch ex As Exception
    '               MessageBox.Show(ex.Message)

    '           End Try

    '       End If
    '   End Sub

    Dim HF As String = ""

    Private Sub getInforHF_FromWI(ByVal PN As String, ByVal MfgPN As String)
        'Jerry add check HF
        Try
            Dim status As String = ""
            connection = New SqlConnection(Datalayer.GetConnection1().ConnectionString)
            cmd = New SqlCommand("spGetMSL_ComponentID", connection)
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

    Private Sub btnPrint_Click(ByVal sender As System.Object, ByVal e As System.EventArgs) Handles btnPrint.Click
        Save()
        TextBox1.Text = String.Empty
    End Sub

    Private Sub chkLoc_CheckedChanged(ByVal sender As System.Object, ByVal e As System.EventArgs) Handles chkLoc.CheckedChanged

    End Sub

    Private Sub ChkQty_CheckedChanged(ByVal sender As System.Object, ByVal e As System.EventArgs) Handles ChkQty.CheckedChanged

        If ChkQty.Checked = True Then
            txtComponetIDParents.Enabled = True
            lblIDcomponet.Enabled = True
        Else
            txtComponetIDParents.Enabled = False
            lblIDcomponet.Enabled = False
        End If

    End Sub

    Private Sub ChkUnigenPN_CheckedChanged(ByVal sender As System.Object, ByVal e As System.EventArgs) Handles ChkUnigenPN.CheckedChanged

        If ChkUnigenPN.Checked = True Then
            txtPN.ReadOnly = True
        Else
            txtPN.ReadOnly = False
        End If

    End Sub

    Private Sub btnGetInfor_Click(ByVal sender As System.Object, ByVal e As System.EventArgs) Handles btnGetInfor.Click
        Dim barcode2d As String = String.Empty

        barcode2d = TextBox1.Text.Replace(" ", ",")
        Dim subs As String() = barcode2d.Split(",")
        lblqty_.Text = subs(56).ToString()
        lblLot.Text = subs(61).ToString()
        lblDate_code.Text = subs(70).ToString()
        Dim qty As Integer = Integer.Parse(lblqty_.Text.Substring(0, 8).ToString())
        txtQtyPackage.Text = qty.ToString()
        txtLotCode.Text = lblLot.Text.Substring(8, 6).ToString()
        txtDateCode.Text = lblDate_code.Text.Substring(0, 4).ToString()
        TextBox1.Clear()
    End Sub

    Private Sub TextBox1_KeyPress(ByVal sender As System.Object, ByVal e As System.Windows.Forms.KeyPressEventArgs) Handles TextBox1.KeyPress
        If (Asc(e.KeyChar)) = Keys.Enter Then
            Dim barcode2d As String = String.Empty
            barcode2d = TextBox1.Text.Replace(" ", ",")
            Dim subs As String() = barcode2d.Split(",")
            lblqty_.Text = subs(56).ToString()
            lblLot.Text = subs(61).ToString()
            lblDate_code.Text = subs(70).ToString()
            Dim qty As Integer = Integer.Parse(lblqty_.Text.Substring(0, 8).ToString())
            txtQtyPackage.Text = qty.ToString()
            txtLotCode.Text = lblLot.Text.Substring(8, 6).ToString()
            txtDateCode.Text = lblDate_code.Text.Substring(0, 4).ToString()
            TextBox1.Clear()
        End If
    End Sub
End Class