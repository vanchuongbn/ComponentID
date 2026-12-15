Imports System.Data.SqlClient
Imports System.Globalization
Public Class frmUpdate
    Dim dsComponentInfo As DataSet
    Dim dsComponentInfo1 As DataSet
    Dim dscheckfifo As DataSet
    Dim Mydata As New Datalayer
    Dim ControlID As Integer
    Dim ControlID1 As Integer
    Dim btaPP As New BarTender.ApplicationClass
    Dim BTFormat As BarTender.Format
    Dim MSG As BarTender.Message

    Dim DsUnigenPN As DataSet
    Dim OriginQty As Integer

    Dim connection As SqlConnection
    Dim cmd As SqlCommand


    Dim Date_Code_Standar As Date
    Dim ex_date_code As Date
    Dim DateCode_Using As String
    'Dim interval As DateTime
    Dim Date_contrac As Integer
    Dim DAL_common As DAL_Common

    Public Sub Check_DateCode_FIFO()
        ' Kiểm tra datecode FIFO
        Try
            Dim componentId As String = txtComponentID.Text.Trim()
            Dim ugpn As String = txtPN.Text.Trim()

            dscheckfifo = Mydata.GetdsDateCode_FIFO(componentId, ugpn)

            If dscheckfifo Is Nothing _
           OrElse dscheckfifo.Tables.Count = 0 _
           OrElse dscheckfifo.Tables(0).Rows.Count = 0 Then
                Exit Sub
            End If

            Dim row = dscheckfifo.Tables(0).Rows(0)

            ' Lấy Ex_DateCode (chuẩn FIFO nhỏ nhất) và DateCode (gợi ý datecode cần cấp)
            Dim exDateCodeStandard As Date
            Dim dateCodeUsing As String = ""

            If Not IsDBNull(row("Ex_DateCode")) AndAlso Date.TryParse(row("Ex_DateCode").ToString(), exDateCodeStandard) Then
                ' ok
            Else
                Throw New ApplicationException("Dữ liệu Ex_DateCode không hợp lệ hoặc bị rỗng.")
            End If

            If Not IsDBNull(row("DateCode")) Then
                dateCodeUsing = row("DateCode").ToString()
            End If
            Dim issueExDateCode As Date
            If Not Date.TryParse(Convert.ToString(ex_date_code), issueExDateCode) Then
                Throw New ApplicationException("ex_date_code (datecode đang cấp) không hợp lệ.")
            End If

            ' FIFO: nếu date đang cấp (issueExDateCode) "mới hơn" chuẩn FIFO (exDateCodeStandard)
            ' thì vi phạm FIFO -> DateDiff âm khi (issueExDateCode > exDateCodeStandard)
            Dim daysDiff As Integer = CInt((exDateCodeStandard - issueExDateCode).TotalDays)

            If daysDiff < 0 Then
                MessageBox.Show(
                "Kiểm tra lại datecode. Datecode cần cấp là: " & dateCodeUsing,
                "FIFO DateCode",
                MessageBoxButtons.OK,
                MessageBoxIcon.Warning
            )
                Exit Sub
            End If

            ' Hợp lệ FIFO -> tiếp tục quy trình (giữ nguyên)
        Catch ex As Exception

            MessageBox.Show(
            "Lỗi kiểm tra FIFO DateCode: " & ex.Message,
            "Error",
            MessageBoxButtons.OK,
            MessageBoxIcon.Error
        )
        End Try
    End Sub

    'Public Sub check_datecode_fifo()
    '    ''Kiem tra datecode fifo
    '    Try
    '        dscheckfifo = Mydata.GetdsDateCode_FIFO(txtComponentID.Text.Trim, txtPN.Text.Trim)
    '        If dscheckfifo.Tables(0).Rows.Count > 0 Then
    '            Date_Code_Standar = dscheckfifo.Tables(0).Rows(0)("Ex_DateCode")
    '            DateCode_Using = dscheckfifo.Tables(0).Rows(0)("DateCode")
    '        End If


    '        Date_contrac = DateDiff(DateInterval.Day, ex_date_code, Date_Code_Standar)
    '        'Date_contrac = DateDiff(DateInterval.Day, "2019-03-10", "2019-10-20")
    '        'MessageBox.Show(Date_contrac.ToString)

    '        If Date_contrac < 0 Then
    '            MessageBox.Show("Kiểm tra lại datecode, Datecode cần cấp là : " + DateCode_Using.ToString + "")
    '            'CleanUp()
    '            'Return
    '        Else
    '            ''
    '        End If

    '    Catch ex As Exception

    '    End Try
    'End Sub


    Private Sub tbnSearch_Click(ByVal sender As System.Object, ByVal e As System.EventArgs) Handles tbnSearch.Click
        Search()
        Search1()
        'check datecode fifo
        check_datecode_fifo()



    End Sub
    'jerry add new for origin qty
    Private Sub Search1()
        Try
            Dim compId As String = txtComponentID.Text.Trim()

            dsComponentInfo1 = Mydata.GetdsComponentinfoByComponentID_(compId)

            If dsComponentInfo1 Is Nothing OrElse dsComponentInfo1.Tables.Count = 0 OrElse dsComponentInfo1.Tables(0).Rows.Count = 0 Then
                ParentComponentID = ""
                Return
            End If

            Dim r As DataRow = dsComponentInfo1.Tables(0).Rows(0)

            ' OriginQty
            If r.IsNull("OriginQty") Then
                OriginQty = 0
                txtOriginQty.Text = ""
            Else
                ' an toàn kiểu dữ liệu
                If Not Integer.TryParse(Convert.ToString(r("OriginQty")).Trim(), OriginQty) Then OriginQty = 0
                txtOriginQty.Text = OriginQty.ToString()
            End If

            ' ControlID
            If r.IsNull("ControlID") Then
                ControlID1 = 0
            Else
                If Not Integer.TryParse(Convert.ToString(r("ControlID")).Trim(), ControlID1) Then ControlID1 = 0
            End If

            ParentComponentID = compId

            txtComponentID.Clear()
            txtComponentID.Focus()

        Catch ex As Exception
            MessageBox.Show(ex.Message)
        End Try
    End Sub


    Private Shared Function GetStr(r As DataRow, col As String) As String
        If r Is Nothing OrElse r.IsNull(col) Then Return ""
        Return Convert.ToString(r(col)).Trim()
    End Function

    Private Function TryGetMSLFromWI(unigenPN As String, mfgPN As String, dev As Integer, ByRef mslOut As String) As Boolean
        mslOut = ""
        Try
            Using cn As New SqlConnection(Datalayer.GetConnection1().ConnectionString),
              cmd As New SqlCommand("spGetMSL_ComponentID", cn)

                cmd.CommandType = CommandType.StoredProcedure
                cmd.Parameters.Add("@UnigenPN", SqlDbType.VarChar, 40).Value = unigenPN.Trim()
                cmd.Parameters.Add("@MfgPN", SqlDbType.VarChar, 50).Value = mfgPN.Trim()
                cmd.Parameters.Add("@DEV", SqlDbType.Int).Value = dev

                cn.Open()
                Using rdr As SqlDataReader = cmd.ExecuteReader(CommandBehavior.SingleRow)
                    If rdr.Read() Then
                        mslOut = Convert.ToString(rdr("msllevel")).Trim()
                        Return True
                    End If
                End Using
            End Using
        Catch
            ' nếu cần log thì AddWrr(...)
        End Try
        Return False
    End Function

    Private Sub Search()
        Dim remainingExposure As String = ""

        Try
            dsComponentInfo = Mydata.GetdsComponentinfoByComponentID_Product(txtComponentID.Text.Trim())

            If dsComponentInfo Is Nothing OrElse dsComponentInfo.Tables.Count = 0 OrElse dsComponentInfo.Tables(0).Rows.Count = 0 Then
                ' fallback old
                dsComponentInfo = Mydata.GetdsComponentinfoByComponentID(txtComponentID.Text.Trim())
                If dsComponentInfo Is Nothing OrElse dsComponentInfo.Tables.Count = 0 OrElse dsComponentInfo.Tables(0).Rows.Count = 0 Then
                    txtComponentID.Focus()
                    Return
                End If
            End If

            Dim r As DataRow = dsComponentInfo.Tables(0).Rows(0)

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
            txtCOO.Text = GetStr(r, "COO")
            txtTier.Text = GetStr(r, "TIER")
            txtReceipt_num.Text = GetStr(r, "Receipt_num")
            ex_date_code = GetStr(r, "Ex_DateCode")

            txtDescription.Text = GetStr(r, "Description")
            txtvendor.Text = GetStr(r, "Vendor")

            If Not Integer.TryParse(GetStr(r, "ControlID"), ControlID) Then ControlID = 0

            Dim msl As String = ""
            If radOther.Checked Then
                Try
                    Dim myCurrent As String = ""

                    Try
                        myCurrent = Convert.ToString(Mydata.GetMSLfromCloud(txtPN.Text))
                    Catch
                        myCurrent = ""
                    End Try

                    msl = ""

                    If Not String.IsNullOrWhiteSpace(myCurrent) Then
                        Dim s As String = myCurrent.Trim()
                        Dim u As String = s.ToUpperInvariant()

                        If u.StartsWith("2A") Then
                            msl = "MSL 2a"
                        ElseIf u.Contains("5A") Then
                            msl = "MSL 5a"
                        Else
                            Select Case u(0) ' Char
                                Case "1"c : msl = "MSL 1"
                                Case "2"c : msl = "MSL 2"
                                Case "3"c : msl = "MSL 3"
                                Case "4"c : msl = "MSL 4"
                                Case "5"c : msl = "MSL 5"
                                Case "6"c : msl = "MSL 6"
                                Case Else
                                    If u.Contains("MANDATORY") Then
                                        msl = "MSL 6"
                                    Else
                                        msl = s
                                    End If
                            End Select
                        End If
                    End If

                Catch ex As Exception
                    MessageBox.Show(ex.Message)
                    msl = ""
                End Try

                txtMSL.Text = msl

            Else
                Dim dev As Integer = If(chkDEV.Checked, 1, 0)

                If TryGetMSLFromWI(txtPN.Text, txtMfgPN.Text, dev, msl) Then
                    txtMSL.Text = msl
                Else
                    Dim pnVal As String = txtPN.Text.Trim()

                    If pnVal <> "" Then
                        DAL_Common.Components_Wating_WI_Create_Add(
                txtPO.Text.Trim(),
                pnVal,
                txtMfgPN.Text.Trim(),
                txtMfger.Text.Trim(),
                txtLotCode.Text.Trim(),
                txtDateCode.Text.Trim(),
                txtReceipt_num.Text.Trim(),
                "")
                    End If

                    MessageBox.Show("Không tồn tại UGPN:" & pnVal & " trong WIsystem, làm ơn liên hệ bộ phận QA để add thêm thông tin mới cho Mã linh kiện này!")
                    txtMSL.Text = ""
                    Exit Sub
                End If
            End If
            ' RemainingExposure (giữ nghiệp vụ)
            If chkRemainExposure.Checked Then
                Try
                    If radpcba_time.Checked Then
                        connection = New SqlConnection(Datalayer.GetConnection_70.ConnectionString)
                    Else
                        connection = New SqlConnection(Datalayer.GetConnectionUS().ConnectionString)
                    End If

                    Using connection
                        Using cmd As New SqlCommand("SP_Get_ComponentExposure_Old", connection)
                            cmd.CommandType = CommandType.StoredProcedure
                            cmd.Parameters.Add("@ComponentID", SqlDbType.NVarChar, 50).Value = txtComponentID.Text.Trim()

                            connection.Open()
                            Using rdr As SqlDataReader = cmd.ExecuteReader(CommandBehavior.SingleRow)
                                If rdr.Read() Then
                                    remainingExposure = Convert.ToString(rdr("RemainingExposure")).Trim()
                                End If
                            End Using
                        End Using
                    End Using

                    txtRemainingExposure.Text = remainingExposure
                Catch
                    txtRemainingExposure.Text = ""
                End Try
            Else
                txtRemainingExposure.Text = ""
            End If

            txtComponentID.Focus()

        Catch ex As Exception
            MessageBox.Show(ex.Message)
        End Try
    End Sub

    'dbo.ComponentIDController.ControlID,
    Private Sub frmUpdate_Load(ByVal sender As System.Object, ByVal e As System.EventArgs) Handles MyBase.Load
        ControlID = 0
        lblUser.Text = Datalayer.LoginName
        radpcb.Checked = True
        ChkUnigenPN.Checked = True
        radSPL.Checked = True
        chkDEV.Checked = False
        rabmaterial.Checked = True
        'ModVar.Area_Printed = "SPL"
        radpcb.Checked = True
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
    Private Sub MyUpdate()
        Try
            Mydata.UpdateComponentInfo(txtQtyPackage.Text,
         txtPO.Text, txtPN.Text, txtMfgPN.Text, txtMfger.Text, txtLotCode.Text,
         txtDateCode.Text, txtFirmware.Text, Datalayer.LoginName, txtLoc.Text,
         ControlID)

        Catch ex As Exception
            MessageBox.Show(ex.Message)

        End Try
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

        txtMSL.Text = ""
        txtDescription.Text = ""
        txtvendor.Text = ""
        txtFirmware.Text = ""

        txtComponentID.Text = ""
    End Sub

    Private Sub txtComponentID_KeyPress(ByVal sender As Object, ByVal e As System.Windows.Forms.KeyPressEventArgs) Handles txtComponentID.KeyPress
        If (Asc(e.KeyChar)) = Keys.Enter Then
            Search()
            Search1()

            check_datecode_fifo()
        End If
    End Sub

    Private Sub btnPrint_Click(ByVal sender As System.Object, ByVal e As System.EventArgs) Handles btnPrint.Click
        Save()
    End Sub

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


    Private Sub Save()
        Dim auditReason As String = Microsoft.VisualBasic.Interaction.InputBox("Enter the business reason:", "Change audit").Trim()
        If auditReason.Length = 0 OrElse auditReason.Length > 400 Then Return
        Using scope As IDisposable = Datalayer.BeginAuditOperation(auditReason)
            SaveCore()
        End Using
    End Sub

    Private Sub SaveCore()
        If Not Validation() Then Exit Sub

        Dim numLabels As Integer = CInt(nudCopiesOfLabel.Value)
        Dim numSerialized As Integer = CInt(NudSerializedLabel.Value)

        Dim areaValue As String =
        If(radSPL.Checked, "SPL",
           If(radRTN.Checked, "RTN",
              If(radRCV.Checked, "RCV", "")))
        ' ===== Parse QtyPerPackage =====
        Dim qtyPerPack As Integer
        If Not Integer.TryParse(txtQtyPackage.Text.Trim(), qtyPerPack) OrElse qtyPerPack <= 0 Then
            MessageBox.Show("QtyPerPackage không hợp lệ.")
            txtQtyPackage.Focus()
            Exit Sub
        End If

        Dim dsControlID As DataSet = Nothing

        Try
            ' ===== 1) Insert component (Named Arguments để không lệch cột Optional) =====
            dsControlID = Mydata.InsertNewComponent2(
            NoOfPackages:=numSerialized,
            QtyPerPackage:=qtyPerPack,
            PO:=txtPO.Text.Trim().ToUpperInvariant(),
            UGPN:=txtPN.Text.Trim(),
            MfgPN:=txtMfgPN.Text.Trim(),
            Mfger:=txtMfger.Text.Trim(),
            LotCode:=txtLotCode.Text.Trim(),
            DateCode:=txtDateCode.Text.Trim(),
            FirmWare:=txtFirmware.Text.Trim(),
            UserName:=lblUser.Text.Trim().ToUpperInvariant(),
            Loc:=txtLoc.Text.Trim().ToUpperInvariant(),
            ParentComponentID:=ParentComponentID,
            COO:=txtCOO.Text.Trim().ToUpperInvariant(),
            Tier:=txtTier.Text.Trim().ToUpperInvariant(),
            Receipt_num:=txtReceipt_num.Text.Trim(),
            MSL:=txtMSL.Text.Trim(),
            DESC:=txtDescription.Text,
            Vendor:=txtvendor.Text,
            Area:=areaValue
        )

            ' ===== 2) Validate output schema (không bắt buộc COO vì có thể SP không trả) =====
            ValidateDsControlID_ForPrint(dsControlID)

            ' ===== 3) Update OriginQty (logic cũ của anh) =====
            If OriginQty <> 0 Then
                Dim exQty As Integer = OriginQty - qtyPerPack
                If exQty < 0 Then
                    MessageBox.Show("Over Qty!! You must check Qty Again!")
                    Exit Sub
                End If

                If ControlID1 > 0 Then
                    Mydata.Update_OriginQty(exQty, lblUser.Text.Trim().ToUpperInvariant(), ControlID1)
                End If
            End If

            ' ===== 4) Insert MDS (Remaining Exposure) =====
            If chkRemainExposure.Checked Then
                Try
                    Dim connStr As String =
                    If(radpcba_time.Checked,
                       Datalayer.GetConnection_70.ConnectionString,
                       Datalayer.GetConnectionUS().ConnectionString)

                    Using cn As New SqlConnection(connStr),
                      cmd As New SqlCommand("SP_Get_ComponentExposure_Old_Insert", cn)

                        cmd.CommandType = CommandType.StoredProcedure
                        cn.Open()

                        cmd.Parameters.Add("@ComponentID", SqlDbType.NVarChar, 50).Value = If(ParentComponentID, "").Trim()

                        cmd.Parameters.Add("@ComponentID_New", SqlDbType.NVarChar, 50).Value =
                        dsControlID.Tables(0).Rows(0)("ComponentID").ToString().Trim()

                        cmd.Parameters.Add("@Ugpn", SqlDbType.NVarChar, 40).Value =
                        dsControlID.Tables(0).Rows(0)("UGPN").ToString().Trim()

                        cmd.ExecuteNonQuery()
                    End Using
                Catch ex As Exception
                    If Not Datalayer.TryRecordAuditFailure("frmUpdate operation error (may be partial)", Nothing, ex) Then MessageBox.Show("Failure audit could not be saved.")
                    MessageBox.Show(ex.Message)
                End Try
            End If

            ' ===== 5) Print BarTender =====
            Dim path As String = Application.StartupPath & "\componentID.btw"
            BTFormat = btaPP.Formats.Open(path)
            Dim TwoD As String = ""
            For Each row As DataRow In dsControlID.Tables(0).Rows
                For i As Integer = 1 To numLabels

                    ' --- values from ds ---
                    Dim componentId As String = row("ComponentID").ToString().Trim()
                    Dim ugpn As String = row("UGPN").ToString().Trim().ToUpperInvariant()
                    Dim mfgpn As String = row("MfgPN").ToString().Trim()
                    Dim lotCode As String = row("LotCode").ToString().Trim()
                    Dim storageLoc As String = row("StorageLoc").ToString().Trim()
                    Dim dateCode As String = row("DateCode").ToString().Trim()



                    Dim tier As String = If(row.IsNull("TIER"), "", row("TIER").ToString().Trim())
                    Dim receipt As String = If(row.Table.Columns.Contains("Receipt_num") AndAlso Not row.IsNull("Receipt_num"),
                                          row("Receipt_num").ToString().Trim(), "")

                    Dim fw As String = If(row.Table.Columns.Contains("FirmWareVersion") AndAlso Not row.IsNull("FirmWareVersion"),
                                      row("FirmWareVersion").ToString().Trim(), "")

                    Dim esdsFlag As Integer = 0
                    If row.Table.Columns.Contains("ESDS") AndAlso Not row.IsNull("ESDS") Then
                        esdsFlag = If(CBool(row("ESDS")), 1, 0)
                    End If

                    Dim nonInspFlag As Integer = 0
                    If row.Table.Columns.Contains("None_InSpection") AndAlso Not row.IsNull("None_InSpection") Then
                        nonInspFlag = If(CBool(row("None_InSpection")), 1, 0)
                    End If
                    'Dim esdsFlag As Integer = 0
                    'If row.Table.Columns.Contains("ESDS") AndAlso Not row.IsNull("ESDS") Then
                    '    Integer.TryParse(row("ESDS").ToString(), esdsFlag)
                    'End If

                    'Dim nonInspFlag As Integer = 0
                    'If row.Table.Columns.Contains("None_InSpection") AndAlso Not row.IsNull("None_InSpection") Then
                    '    Integer.TryParse(row("None_InSpection").ToString(), nonInspFlag)
                    'End If

                    Dim msl As String = If(row.Table.Columns.Contains("MSL") AndAlso Not row.IsNull("MSL"),
                                       row("MSL").ToString().Trim(), "")
                    If radOther.Checked Then msl = txtMSL.Text.Trim()

                    ' --- COO: ưu tiên lấy từ ds nếu SP có trả, nếu không thì lấy từ textbox ---
                    Dim coo As String = ""
                    If row.Table.Columns.Contains("COO") AndAlso Not row.IsNull("COO") Then
                        coo = row("COO").ToString().Trim()
                    Else
                        coo = txtCOO.Text.Trim().ToUpperInvariant()
                    End If

                    ' --- Customer & Seq ---
                    Dim cust As String = If(String.IsNullOrWhiteSpace(txtCustomer.Text),
                                        "",
                                        txtCustomer.Text.Trim().ToUpperInvariant())
                    Dim seq As String = i.ToString() & "/" & numLabels.ToString()
                    TwoD = componentId & "P" & ugpn & "Q" & qtyPerPack.ToString()
                    ' ===== Map to BarTender =====
                    BTFormat.SetNamedSubStringValue("UnigenPN", ugpn)
                    BTFormat.SetNamedSubStringValue("ComponentID", componentId)
                    BTFormat.SetNamedSubStringValue("Description", mfgpn)
                    BTFormat.SetNamedSubStringValue("StorageLoc", storageLoc)
                    BTFormat.SetNamedSubStringValue("QtyPerPack", qtyPerPack.ToString())
                    BTFormat.SetNamedSubStringValue("LotCode", lotCode)
                    BTFormat.SetNamedSubStringValue("DateCode", dateCode)
                    BTFormat.SetNamedSubStringValue("Customer", cust)
                    BTFormat.SetNamedSubStringValue("SEQ", seq)
                    BTFormat.SetNamedSubStringValue("TIER", tier)
                    BTFormat.SetNamedSubStringValue("2D", TwoD)
                    ' Nếu template BarTender có field COO thì set (không có cũng không sao)
                    Try
                        BTFormat.SetNamedSubStringValue("COO", coo)
                    Catch
                        ' ignore nếu template không có "COO"
                    End Try

                    ' ESDS
                    If esdsFlag <= 0 Then
                        BTFormat.SetNamedSubStringValue("ESDS", "")
                    Else
                        BTFormat.SetNamedSubStringValue("ESDS", "ESDS")
                    End If

                    ' Non-Insp
                    If nonInspFlag = 1 Then
                        BTFormat.SetNamedSubStringValue("None_InSpection", "Non-Insp")
                    Else
                        BTFormat.SetNamedSubStringValue("None_InSpection", "")
                    End If

                    ' Nếu radpcb: ưu tiên lấy MSL từ WI (giữ logic cũ của anh)
                    If radpcb.Checked Then
                        Dim wiMsl As String = ""
                        Dim dev As Integer = If(chkDEV.Checked, 1, 0)

                        If TryGetMSLFromWI(ugpn, mfgpn, dev, wiMsl) Then
                            msl = wiMsl
                        Else
                            MessageBox.Show("Không tồn tại UGPN:" & ugpn & " trong WIsystem, vui lòng liên hệ QA!")
                            Exit Sub
                        End If
                    End If

                    BTFormat.SetNamedSubStringValue("MSL", msl)

                    ' HF from WI
                    getInforHF_FromWI(ugpn, mfgpn)
                    BTFormat.SetNamedSubStringValue("HF", HF)

                    ' AREA
                    If radSPL.Checked Then
                        BTFormat.SetNamedSubStringValue("AREA", "SPL")
                    ElseIf radRTN.Checked Then
                        BTFormat.SetNamedSubStringValue("AREA", "RTN")
                    Else
                        BTFormat.SetNamedSubStringValue("AREA", "")
                    End If

                    BTFormat.PrintOut()
                Next
            Next

            ' ===== Close BarTender =====
            BTFormat.Close(BarTender.BtSaveOptions.btDoNotSaveChanges)
            System.Runtime.InteropServices.Marshal.ReleaseComObject(BTFormat)
            BTFormat = Nothing

            CleanUp()

        Catch ex As Exception
            If Not Datalayer.TryRecordAuditFailure("frmUpdate operation error (may be partial)", Nothing, ex) Then MessageBox.Show("Failure audit could not be saved.")
            MessageBox.Show(ex.Message)
        Finally
            ' Safety cleanup
            Try
                If BTFormat IsNot Nothing Then
                    BTFormat.Close(BarTender.BtSaveOptions.btDoNotSaveChanges)
                    System.Runtime.InteropServices.Marshal.ReleaseComObject(BTFormat)
                    BTFormat = Nothing
                End If
            Catch
            End Try
        End Try
    End Sub

    Private Sub ValidateDsControlID_ForPrint(ByVal ds As DataSet)
        If ds Is Nothing OrElse ds.Tables.Count = 0 Then
            Throw New Exception("InsertNewComponent2: dataset rỗng.")
        End If

        Dim t As DataTable = ds.Tables(0)
        If t.Rows.Count = 0 Then
            Throw New Exception("InsertNewComponent2: không trả row nào.")
        End If

        Dim requiredCols As String() = {
        "ComponentID",
        "QtyPerPackage",
        "UGPN",
        "LotCode",
        "StorageLoc",
        "MfgPN",
        "DateCode",
        "TIER",
        "Receipt_num",
        "FirmWareVersion",
        "MSL",
        "Description",
        "COO",
        "VENDOR",
        "ESDS",
        "None_InSpection", "Area"}

        For Each colName As String In requiredCols
            If Not t.Columns.Contains(colName) Then
                Throw New Exception("InsertNewComponent2: thiếu cột output '" & colName & "'.")
            End If
        Next
    End Sub


    'Private Sub Save()
    '    If Validation() = True Then

    '        Dim NumBerOfSerlized, NumBerOfLabels As Integer

    '        NumBerOfLabels = nudCopiesOfLabel.Value
    '        NumBerOfSerlized = NudSerializedLabel.Value
    '        Dim dsControlID As DataSet
    '        Dim dsOriginQty As DataSet
    '        Dim ExQty As Integer
    '        Try
    '            dsControlID = Mydata.InsertNewComponent2(NumBerOfSerlized, txtQtyPackage.Text.Trim, txtPO.Text.Trim.ToUpper, txtPN.Text.Trim, txtMfgPN.Text.Trim, txtMfger.Text.Trim, txtLotCode.Text.Trim, txtDateCode.Text.Trim, txtFirmware.Text.Trim, lblUser.Text.Trim.ToUpper.Trim, txtLoc.Text.Trim.ToUpper, ParentComponentID, txtCOO.Text.Trim.ToUpper, txtTier.Text.Trim.ToUpper, txtReceipt_num.Text.Trim, txtMSL.Text.Trim, txtDescription.Text, txtvendor.Text)
    '            'jerry add new update oringin qty
    '            If IsNumeric(txtQtyPackage.Text.Trim) = True And OriginQty <> 0 Then
    '                ExQty = OriginQty - CInt(txtQtyPackage.Text)

    '                If ExQty < 0 Then
    '                    MessageBox.Show("Over Qty!! You must check Qty Again!")
    '                    'txtQtyPackage.Focus()
    '                    'txtQtyPackage.Select()
    '                Else
    '                    dsOriginQty = Mydata.Update_OriginQty(ExQty, lblUser.Text.Trim.ToUpper.Trim, ControlID1)
    '                End If
    '            End If

    '            Dim ReptCnt As Integer
    '            'Insert MDS
    '            If chkRemainExposure.Checked = True Then
    '                Try
    '                    If radpcba_time.Checked = True Then
    '                        connection = New SqlConnection(Datalayer.GetConnection_70.ConnectionString)
    '                    Else
    '                        connection = New SqlConnection(Datalayer.GetConnectionUS().ConnectionString)
    '                    End If

    '                    cmd = New SqlCommand("SP_Get_ComponentExposure_Old_Insert", connection)
    '                    cmd.CommandType = System.Data.CommandType.StoredProcedure
    '                    connection.Open()
    '                    cmd.Parameters.Add(New SqlParameter("@ComponentID", ParentComponentID.Trim))
    '                    cmd.Parameters.Add(New SqlParameter("@ComponentID_New", dsControlID.Tables(0).Rows(0).Item("ComponentID")))
    '                    cmd.Parameters.Add(New SqlParameter("@Ugpn", dsControlID.Tables(0).Rows(0).Item("UGPN")))
    '                    Dim dt_us As DataTable = New DataTable()
    '                    dt_us.Load(cmd.ExecuteReader())
    '                    connection.Dispose()
    '                    connection.Close()
    '                Catch ex As Exception
    '                    MessageBox.Show(ex.Message)
    '                End Try

    '            End If 'end Insert mMDS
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
    '                    PN = MyRow.Item("UGPN").ToString.Trim.ToUpper
    '                    LotCode = MyRow.Item("LotCode")
    '                    Loc = MyRow.Item("StorageLoc")
    '                    MfgPN = MyRow.Item("MfgPN")
    '                    MyTier = IIf(MyRow.IsNull("TIER"), "", MyRow.Item("TIER"))
    '                    MSL = IIf(MyRow.IsNull("MSL"), "", MyRow.Item("MSL"))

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
    '                    '  BTFormat.SetNamedSubStringValue("MSL", MSL)
    '                    BTFormat.SetNamedSubStringValue("TIER", MyTier)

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

    '                    If radpcb.Checked = True Then
    '                        'Jerry Add new MSL
    '                        Try
    '                            Dim status As String = ""
    '                            connection = New SqlConnection(Datalayer.GetConnection1().ConnectionString)
    '                            cmd = New SqlCommand("spGetMSL_ComponentID", connection)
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
    '                                Return

    '                            End If

    '                        Catch ex As Exception

    '                        End Try

    '                    End If
    '                    'end jerry add get MSL
    '                    BTFormat.SetNamedSubStringValue("MSL", MSL)

    '                    getInforHF_FromWI(PN.Trim(), MfgPN.Trim())
    '                    BTFormat.SetNamedSubStringValue("HF", HF)
    '                    'Get the seal for area 
    '                    If radSPL.Checked = True Then
    '                        BTFormat.SetNamedSubStringValue("AREA", "SPL")
    '                    ElseIf radRTN.Checked = True Then
    '                        BTFormat.SetNamedSubStringValue("AREA", "RTN")
    '                    ElseIf radRCV.Checked = True Then
    '                        BTFormat.SetNamedSubStringValue("AREA", "")
    '                    Else
    '                        BTFormat.SetNamedSubStringValue("AREA", "")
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
    Private Sub btnPrintRemainTime_Click(ByVal sender As System.Object, ByVal e As System.EventArgs) Handles btnPrintRemainTime.Click
        Dim numLabels As Integer = CInt(nudCopiesOfLabel1.Value)

        ' 1) Insert log
        Try
            Using cn As SqlConnection = Datalayer.GetConnection(),
              cmd As New SqlCommand("p_InsertPrint_MSL_Remaintime", cn)

                cmd.CommandType = CommandType.StoredProcedure

                cmd.Parameters.Add("@ComponentID", SqlDbType.NVarChar, 50).Value = TextBox1.Text.Trim()
                cmd.Parameters.Add("@Opentime", SqlDbType.NVarChar, 50).Value = txtopentime.Text.Trim()
                cmd.Parameters.Add("@Closetime", SqlDbType.NVarChar, 50).Value = txtclosetime.Text.Trim()
                cmd.Parameters.Add("@Remaintime", SqlDbType.NVarChar, 50).Value = txtRemainTime.Text.Trim()
                cmd.Parameters.Add("@MSL", SqlDbType.NVarChar, 50).Value = txtMSL_.Text.Trim()

                cn.Open()
                cmd.ExecuteNonQuery()
            End Using

        Catch ex As Exception
            MessageBox.Show(ex.Message)
            Exit Sub
        End Try

        ' 2) Print BarTender
        Dim path As String = Application.StartupPath & "\remaintime.btw"

        Try
            BTFormat = btaPP.Formats.Open(path)

            For i As Integer = 1 To numLabels
                BTFormat.SetNamedSubStringValue("OPENTIME", txtopentime.Text)
                BTFormat.SetNamedSubStringValue("CLOSETIME", txtclosetime.Text)
                BTFormat.SetNamedSubStringValue("REMAINTTIME", txtRemainTime.Text)
                BTFormat.SetNamedSubStringValue("MSL_", txtMSL_.Text)
                BTFormat.PrintOut()
            Next

        Catch ex As Exception
            MessageBox.Show(ex.Message)

        Finally
            Try
                If BTFormat IsNot Nothing Then
                    BTFormat.Close(BarTender.BtSaveOptions.btDoNotSaveChanges)
                    System.Runtime.InteropServices.Marshal.ReleaseComObject(BTFormat)
                    BTFormat = Nothing
                End If
            Catch
            End Try
        End Try

        ClearAll()
    End Sub


    Private Sub ClearAll()
        TextBox1.Clear()
        TextBox1.SelectAll()
        txtMSL_.Clear()
        txtopentime.Clear()
        txtclosetime.Clear()
        txtRemainTime.Clear()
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
                If radpcba_time.Checked = True Then
                    connection = New SqlConnection(Datalayer.GetConnection_70().ConnectionString)
                Else
                    connection = New SqlConnection(Datalayer.GetConnectionUS().ConnectionString)
                End If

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
                    If radpcba_time.Checked = True Then
                        msl_ = dt_us.Rows(0)("MSL").ToString().Trim()
                    Else
                        msl_ = dt_us.Rows(0)("DisplayMSL").ToString().Trim()
                    End If


                    If opentime = "" Or closetime = "" Then
                        MessageBox.Show("Chưa có thời gian mở hoặc thời gian đóng cho componentID: " + TextBox1.Text + ", làm ơn vào open hoặc close cho componentID này!")
                    Else
                        txtopentime.Text = opentime
                        txtclosetime.Text = closetime
                        txtMSL_.Text = msl_
                        ' get total seconds between the times
                        If radpcba_time.Checked = True Then
                            delta = RemainingExposure
                        Else
                            delta = RemainingExposure / 1000
                        End If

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

    Private Sub ChkUnigenPN_CheckedChanged(ByVal sender As System.Object, ByVal e As System.EventArgs)

        If True Then

        End If

    End Sub

    Private Sub ChkUnigenPN_CheckedChanged_1(ByVal sender As System.Object, ByVal e As System.EventArgs) Handles ChkUnigenPN.CheckedChanged

        If ChkUnigenPN.Checked = True Then
            txtPN.ReadOnly = True
        Else
            txtPN.ReadOnly = False
        End If

    End Sub

    Private Sub rabmaterial_CheckedChanged(sender As Object, e As EventArgs) Handles rabmaterial.CheckedChanged
        If rabmaterial.Checked = True Then
            radpcb.Checked = False
        Else
            radpcb.Checked = True
        End If
    End Sub

    Private Sub radpcba_CheckedChanged(sender As Object, e As EventArgs) Handles radpcba_time.CheckedChanged
        If radpcb.Checked = True Then
            rabmaterial.Checked = False
        Else
            rabmaterial.Checked = True
        End If
    End Sub
End Class