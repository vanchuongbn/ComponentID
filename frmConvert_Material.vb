Imports System.Data.SqlClient
Public Class frmConvert_Material
    Dim dsComponentInfo As DataSet
    Dim Mydata As New Datalayer
    Dim ControlID As Integer
    Dim btaPP As New BarTender.ApplicationClass
    Dim BTFormat As BarTender.Format
    Dim MSG As BarTender.Message
    Dim DsUnigenPN As DataSet
    Dim OriginQty As Integer
    Dim RemainingExposure As String = ""
    Dim connection As SqlConnection
    Dim cmd As SqlCommand

    Private Sub frmConvert_Material_Load(ByVal sender As System.Object, ByVal e As System.EventArgs) Handles MyBase.Load
        ' RadioButton2.Checked = True
        radpcb.Checked = True
        ChkUnigenPN.Checked = True
        lblUser.Text = Datalayer.LoginName
        radSPL.Checked = True
        chkDEV.Checked = False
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

    Private Function Validation() As Boolean
        Dim ExQty As Integer = 0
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
        If IsNumeric(SafeTrim(txtQtyPackage.Text)) = True AndAlso OriginQty <> 0 Then
            ExQty = OriginQty - CInt(SafeTrim(txtQtyPackage.Text))

            If ExQty < 0 Then
                MessageBox.Show("Over Qty!! You must check Qty Again!")
                Exit Function
            End If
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
        Using scope As IDisposable = Datalayer.BeginAuditOperation("Convert material and print ComponentID labels.")
            SaveCore()
        End Using
    End Sub

    Private Sub SaveCore()
        Dim NumBerOfLabels As Integer = CInt(nudCopiesOfLabel.Value)
        Dim NumBerOfSerlized As Integer = CInt(NudSerializedLabel.Value)

        Dim dsControlID As DataSet = Nothing
        Dim dsOriginQty As DataSet = Nothing
        Dim ExQty As Integer = 0
        If Validation() <> True Then Exit Sub
        If OriginQty <> 0 AndAlso IsNumeric(SafeTrim(txtQtyPackage.Text)) Then
            If OriginQty - CInt(SafeTrim(txtQtyPackage.Text)) < 0 Then
                MessageBox.Show("Over Qty!! You must check Qty Again!")
                Exit Sub
            End If
        End If
        Dim areaValue As String =
        If(radSPL.Checked, "SPL",
           If(radRTN.Checked, "RTN",
              If(radRCV.Checked, "RCV", "")))


        Try
            '========================
            ' 0) DEV flag
            '========================
            Dim DEV As Integer = If(chkDEV.Checked, 1, 0)

            '========================
            ' 1) Chuẩn hóa QtyPerPackage đúng kiểu Integer 
            '========================
            Dim qtyPerPackageInt As Integer = 0
            Integer.TryParse(SafeTrim(txtQtyPackage.Text), qtyPerPackageInt)

            '========================
            ' 2) INSERT New Component 
            '========================
            dsControlID = Mydata.InsertNewComponent2_fromproduct(
            DEV:=DEV,
            NoOfPackages:=NumBerOfSerlized,
            QtyPerPackage:=qtyPerPackageInt,
            PO:=SafeTrim(txtPO.Text).ToUpper(),
            UGPN:=SafeTrim(txtPN.Text),
            MfgPN:=SafeTrim(txtMfgPN.Text),
            Mfger:=SafeTrim(txtMfger.Text),
            LotCode:=SafeTrim(txtLotCode.Text),
            DateCode:=SafeTrim(txtDateCode.Text),
            FirmWare:=SafeTrim(txtFirmware.Text),
            UserName:=SafeTrim(lblUser.Text).ToUpper(),
            Loc:=SafeTrim(txtLoc.Text).ToUpper(),
            ParentComponentID:=SafeTrim(ParentComponentID),
            MSL:=SafeTrim(txtMSL.Text).ToUpper(),
            Tier:=SafeTrim(txtTier.Text).ToUpper(),
            Receipt_num:=SafeTrim(txtReceipt_num.Text),
            COO:=SafeTrim(txtCOO.Text).ToUpper(),
            DESC:=SafeTrim(txtDescription.Text),
            Vendor:=SafeTrim(txtvendor.Text),
            Area:=areaValue
        )

            '========================
            ' 3) Update OriginQty (convert material) - GIỮ NGUYÊN NGUYÊN LÝ
            '========================
            If IsNumeric(SafeTrim(txtQtyPackage.Text)) = True AndAlso OriginQty <> 0 Then
                ExQty = OriginQty - CInt(SafeTrim(txtQtyPackage.Text))

                If ExQty < 0 Then
                    MessageBox.Show("Over Qty!! You must check Qty Again!")
                    Exit Sub
                Else
                    If ExQty = 0 Then
                        dsOriginQty = Mydata.Dalete_Componetid_Convert_material(ControlID) ' delete old component id
                    Else
                        dsOriginQty = Mydata.Update_Qtypackage_Convert_material(
                        ExQty,
                        SafeTrim(lblUser.Text).ToUpper(),
                        ControlID,
                        ExQty
                    ) ' Update Qtyorigin & QtyPackage
                    End If
                End If
            End If

            '========================
            ' 4) Insert MDS 
            '========================
            If chkRemainExposure.Checked = True Then
                Try
                    Using cn As New SqlConnection(Datalayer.GetConnectionUS().ConnectionString)
                        Using cmd As New SqlCommand("SP_Get_ComponentExposure_Old_Insert", cn)
                            cmd.CommandType = CommandType.StoredProcedure
                            cmd.CommandTimeout = 60
                            cn.Open()

                            cmd.Parameters.Add(New SqlParameter("@ComponentID", SafeTrim(ParentComponentID)))

                            ' đọc an toàn từ dsControlID
                            Dim newComponentID As String = ""
                            Dim newUGPN As String = ""
                            If HasRow(dsControlID) Then
                                Dim r0 As DataRow = dsControlID.Tables(0).Rows(0)
                                newComponentID = GetRowStr(r0, "ComponentID")
                                newUGPN = GetRowStr(r0, "UGPN")
                            End If

                            cmd.Parameters.Add(New SqlParameter("@ComponentID_New", newComponentID))
                            cmd.Parameters.Add(New SqlParameter("@Ugpn", newUGPN))

                            Dim dt_us As New DataTable()
                            Using rd = cmd.ExecuteReader()
                                dt_us.Load(rd)
                            End Using
                        End Using
                    End Using
                Catch ex As Exception
                    If Not Datalayer.TryRecordAuditFailure("frmConvert_Material operation error (may be partial)", Nothing, ex) Then MessageBox.Show("Failure audit could not be saved.")
                    MessageBox.Show(ex.Message)
                End Try
            End If

            '========================
            ' 5) PRINT
            '========================
            Dim Path As String = Application.StartupPath & "\componentID.btw"
            BTFormat = btaPP.Formats.Open(Path)

            Dim cust As String = If(String.IsNullOrWhiteSpace(txtCustomer.Text), "", txtCustomer.Text.Trim().ToUpper())
            Dim TwoD As String = ""
            If HasRow(dsControlID) Then
                For Each MyRow As DataRow In dsControlID.Tables(0).Rows
                    For ReptCnt As Integer = 0 To NumBerOfLabels - 1

                        Dim ComponentID As String = GetRowStr(MyRow, "ComponentID")
                        Dim QtyPerPack As String = GetRowStr(MyRow, "QtyPerPackage")
                        Dim PN As String = GetRowStr(MyRow, "UGPN")
                        Dim LotCode As String = GetRowStr(MyRow, "LotCode")
                        Dim Loc As String = GetRowStr(MyRow, "StorageLoc")
                        Dim MfgPN As String = GetRowStr(MyRow, "MfgPN")
                        Dim DateCode As String = GetRowStr(MyRow, "DateCode")
                        Dim FW As String = GetRowStr(MyRow, "FirmWareVersion")

                        Dim MyTier As String = If(MyRow.IsNull("TIER"), "", Convert.ToString(MyRow("TIER")).Trim())
                        Dim MSL As String = If(MyRow.IsNull("MSL"), "", Convert.ToString(MyRow("MSL")).Trim())

                        Dim SEQ As String = (ReptCnt + 1).ToString() & "/" & NumBerOfLabels.ToString()
                        TwoD = ComponentID & "P" & PN & "Q" & QtyPerPack.ToString()

                        BTFormat.SetNamedSubStringValue("2D", TwoD)
                        BTFormat.SetNamedSubStringValue("UnigenPN", PN)
                        BTFormat.SetNamedSubStringValue("ComponentID", ComponentID)
                        BTFormat.SetNamedSubStringValue("Description", MfgPN)
                        BTFormat.SetNamedSubStringValue("StorageLoc", Loc)
                        BTFormat.SetNamedSubStringValue("QtyPerPack", QtyPerPack)
                        BTFormat.SetNamedSubStringValue("LotCode", LotCode)
                        BTFormat.SetNamedSubStringValue("DateCode", DateCode)
                        BTFormat.SetNamedSubStringValue("Customer", cust)
                        BTFormat.SetNamedSubStringValue("SEQ", SEQ)
                        BTFormat.SetNamedSubStringValue("FW", FW)

                        ' ESDS
                        'Dim esds As Integer = GetRowInt(MyRow, "ESDS", 0)
                        Dim esds As Integer = 0
                        If Not IsDBNull(MyRow("ESDS")) Then
                            esds = If(CBool(MyRow("ESDS")), 1, 0)
                        End If

                        Dim NonInsp As Integer = 0
                        If Not IsDBNull(MyRow("None_InSpection")) Then
                            NonInsp = If(CBool(MyRow("None_InSpection")), 1, 0)
                        End If


                        If esds <= 0 Then
                            BTFormat.SetNamedSubStringValue("ESDS", "")
                        Else
                            BTFormat.SetNamedSubStringValue("ESDS", "ESDS")
                        End If

                        ' None_InSpection
                        ' Dim nonInsp As Integer = GetRowInt(MyRow, "None_InSpection", 0)
                        If NonInsp = 1 Then
                            BTFormat.SetNamedSubStringValue("None_InSpection", "Non-Insp")
                        Else
                            BTFormat.SetNamedSubStringValue("None_InSpection", "")
                        End If

                        BTFormat.SetNamedSubStringValue("MSL", MSL)

                        getInforHF_FromWI(PN.Trim(), MfgPN.Trim())
                        BTFormat.SetNamedSubStringValue("HF", SafeTrim(HF))

                        If radSPL.Checked = True Then
                            BTFormat.SetNamedSubStringValue("AREA", "SPL")
                        ElseIf radRTN.Checked = True Then
                            BTFormat.SetNamedSubStringValue("AREA", "RTN")
                        Else
                            BTFormat.SetNamedSubStringValue("AREA", "")
                        End If

                        BTFormat.PrintOut()
                    Next
                Next
            End If

        Catch ex As Exception
            If Not Datalayer.TryRecordAuditFailure("frmConvert_Material operation error (may be partial)", Nothing, ex) Then MessageBox.Show("Failure audit could not be saved.")
            MessageBox.Show(ex.Message)

        Finally
            '========================
            ' 6) Cleanup BarTender COM 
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

    Private Function SafeTrim(s As String) As String
        Return If(s, "").Trim()
    End Function

    Private Function HasRow(ds As DataSet) As Boolean
        Return ds IsNot Nothing AndAlso ds.Tables.Count > 0 AndAlso ds.Tables(0).Rows.Count > 0
    End Function




    'Private Sub Save()
    '    If Validation() = True Then

    '        Dim NumBerOfSerlized, NumBerOfLabels As Integer

    '        NumBerOfLabels = nudCopiesOfLabel.Value
    '        NumBerOfSerlized = NudSerializedLabel.Value
    '        Dim dsControlID As DataSet
    '        Dim dsOriginQty As DataSet
    '        Dim ExQty As Integer


    '        'If RadioButton2.Checked = True Then 'Create new idcomponent
    '        Try

    '            Dim DEV As Integer = 0
    '            If chkDEV.Checked = True Then
    '                DEV = 1
    '            Else
    '                DEV = 0
    '            End If

    '            dsControlID = Mydata.InsertNewComponent2_fromproduct(DEV, NumBerOfSerlized, txtQtyPackage.Text.Trim, txtPO.Text.Trim.ToUpper, txtPN.Text.Trim, txtMfgPN.Text.Trim, txtMfger.Text.Trim, txtLotCode.Text.Trim, txtDateCode.Text.Trim, txtFirmware.Text.Trim, lblUser.Text.Trim.ToUpper.Trim, txtLoc.Text.Trim.ToUpper, ParentComponentID, txtMSL.Text.Trim.ToUpper, txtTier.Text.Trim.ToUpper, txtReceipt_num.Text.Trim)
    '            'jerry add new update oringin qty
    '            If IsNumeric(txtQtyPackage.Text.Trim) = True And OriginQty <> 0 Then
    '                ExQty = OriginQty - CInt(txtQtyPackage.Text)

    '                If ExQty < 0 Then
    '                    MessageBox.Show("Over Qty!! You must check Qty Again!")
    '                    Return
    '                Else
    '                    If ExQty = 0 Then
    '                        dsOriginQty = Mydata.Dalete_Componetid_Convert_material(ControlID) ' delete old component id
    '                    Else
    '                        dsOriginQty = Mydata.Update_Qtypackage_Convert_material(ExQty, lblUser.Text.Trim.ToUpper.Trim, ControlID, ExQty) ' Update Qtyorigin & QtyPackage
    '                    End If
    '                End If
    '            End If
    '            'Insert MDS
    '            If chkRemainExposure.Checked = True Then
    '                Try

    '                    connection = New SqlConnection(Datalayer.GetConnectionUS().ConnectionString)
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
    '                    Dim FW As String = ""

    '                    ComponentID = MyRow.Item("ComponentID")

    '                    QtyPerPack = MyRow.Item("QtyPerPackage")
    '                    PN = MyRow.Item("UGPN")
    '                    LotCode = MyRow.Item("LotCode")
    '                    Loc = MyRow.Item("StorageLoc")
    '                    MfgPN = MyRow.Item("MfgPN")
    '                    MyTier = IIf(MyRow.IsNull("TIER"), "", MyRow.Item("TIER"))
    '                    'MSL = txtMSL.Text
    '                    MSL = IIf(MyRow.IsNull("MSL"), "", MyRow.Item("MSL"))

    '                    DateCode = MyRow.Item("DateCode")
    '                    FW = MyRow.Item("FirmWareVersion")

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
    '                    BTFormat.SetNamedSubStringValue("Customer", FW)
    '                    BTFormat.SetNamedSubStringValue("SEQ", SEQ)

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
    '                    'Jerry Add new MSL
    '                    'Try
    '                    '    Dim status As String = ""
    '                    '    connection = New SqlConnection(Datalayer.GetConnection1().ConnectionString)
    '                    '    cmd = New SqlCommand("spGetMSL_ComponentID", connection)
    '                    '    cmd.CommandType = System.Data.CommandType.StoredProcedure
    '                    '    connection.Open()
    '                    '    cmd.Parameters.Add(New SqlParameter("@UnigenPN", PN.Trim()))
    '                    '    cmd.Parameters.Add(New SqlParameter("@MfgPN", MfgPN.Trim()))
    '                    '    Dim dt_ As DataTable = New DataTable()
    '                    '    dt_.Load(cmd.ExecuteReader())
    '                    '    connection.Dispose()
    '                    '    connection.Close()

    '                    '    If dt_.Rows.Count > 0 Then
    '                    '        MSL = dt_.Rows(0)("msllevel").ToString().Trim()
    '                    '    Else
    '                    '        ' MSL = ""
    '                    '    End If

    '                    'Catch ex As Exception

    '                    'End Try

    '                    'end jerry add get MSL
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

    '        'Else 'Reprint ID component


    '        'End If



    '    End If
    'End Sub

    Private Sub frmUpdate_Closing(ByVal sender As Object, ByVal e As System.Windows.Forms.FormClosingEventArgs) Handles Me.FormClosing
        ' btaPP.Quit(BarTender.BtSaveOptions.btSaveChanges)

        btaPP.DBtApplication_Quit()
        System.Runtime.InteropServices.Marshal.ReleaseComObject(btaPP)
        btaPP = Nothing

    End Sub

    Private Sub Search()
        Try
            dsComponentInfo = Mydata.GetdsComponentinfoByComponentID_Product(txtComponentID.Text.Trim)

            If dsComponentInfo Is Nothing OrElse dsComponentInfo.Tables.Count = 0 OrElse dsComponentInfo.Tables(0).Rows.Count = 0 Then
                ParentComponentID = txtComponentID.Text
                Exit Sub
            End If

            Dim r As DataRow = dsComponentInfo.Tables(0).Rows(0)

            '========================
            ' 1) Fill fields (DBNull-safe) 
            '========================
            txtPO.Text = GetRowStr(r, "PO")
            txtMfgPN.Text = GetRowStr(r, "MfgPN")
            txtPN.Text = GetRowStr(r, "UGPN")
            txtMfger.Text = GetRowStr(r, "Mfger")
            txtLotCode.Text = GetRowStr(r, "LotCode")
            txtDateCode.Text = GetRowStr(r, "DateCode")
            txtFirmware.Text = GetRowStr(r, "FirmWareVersion")

            ' QtyPerPackage + OriginQty
            If IsDBNullField(r, "QtyPerPackage") Then
                txtQtyPackage.Text = ""
                txtOriginQty.Text = ""
            Else
                txtQtyPackage.Text = GetRowStr(r, "QtyPerPackage")
            End If

            If IsDBNullField(r, "OriginQty") Then
                txtQtyPackage.Text = ""
                txtOriginQty.Text = ""
            Else
                OriginQty = GetRowInt(r, "OriginQty", 0)
                txtOriginQty.Text = GetRowStr(r, "OriginQty")
            End If

            txtLoc.Text = GetRowStr(r, "StorageLoc")

            If IsDBNullField(r, "ControlID") Then
                ControlID = 0
            Else
                ControlID = GetRowInt(r, "ControlID", 0)
            End If

            txtCOO.Text = GetRowStr(r, "COO")
            txtTier.Text = GetRowStr(r, "TIER")
            txtReceipt_num.Text = GetRowStr(r, "Receipt_num")

            txtDescription.Text = GetRowStr(r, "Description")
            txtvendor.Text = GetRowStr(r, "Vendor")

            '========================
            ' 2) MSL
            '========================
            Dim MSL As String = ""

            If radOther.Checked = True Then
                Try
                    Dim MYCurrentMSL As String = ""
                    Try
                        MYCurrentMSL = Mydata.GetMSLfromCloud(txtPN.Text)
                    Catch
                        MYCurrentMSL = ""
                    End Try

                    If MYCurrentMSL.Length > 0 Then
                        Dim s As String = MYCurrentMSL.Trim().ToUpper()

                        Select Case True
                            Case s.StartsWith("2A")
                                MSL = "MSL 2a"
                            Case s.Contains("5A")
                                MSL = "MSL 5a"
                            Case Else
                                Select Case s.Substring(0, 1)
                                    Case "1" : MSL = "MSL 1"
                                    Case "2" : MSL = "MSL 2"
                                    Case "3" : MSL = "MSL 3"
                                    Case "4" : MSL = "MSL 4"
                                    Case "5" : MSL = "MSL 5"
                                    Case "6" : MSL = "MSL 6"
                                    Case Else
                                        If s.Contains("MANDATORY") Then
                                            MSL = "MSL 6"
                                        Else
                                            MSL = MYCurrentMSL
                                        End If
                                End Select
                        End Select
                    End If

                    txtMSL.Text = MSL
                Catch ex As Exception
                    MessageBox.Show(ex.Message.ToString)
                End Try

            Else
                Try
                    Using cn As New SqlConnection(Datalayer.GetConnection1().ConnectionString)
                        Using cmd As New SqlCommand("spGetMSL_ComponentID", cn)
                            cmd.CommandType = CommandType.StoredProcedure
                            cmd.CommandTimeout = 60

                            cmd.Parameters.Add("@UnigenPN", SqlDbType.NVarChar, 40).Value = GetRowStr(r, "UGPN").Trim()
                            cmd.Parameters.Add("@MfgPN", SqlDbType.NVarChar, 50).Value = GetRowStr(r, "MfgPN").Trim()
                            cmd.Parameters.Add("@DEV", SqlDbType.Int).Value = If(chkDEV.Checked, 1, 0)

                            cn.Open()
                            Dim dt_ As New DataTable()
                            Using rd = cmd.ExecuteReader()
                                dt_.Load(rd)
                            End Using

                            If dt_.Rows.Count > 0 Then
                                MSL = Convert.ToString(dt_.Rows(0)("msllevel")).Trim()
                                txtMSL.Text = MSL
                            Else
                                MessageBox.Show("Không tồn tại UGPN:" & txtPN.Text.Trim() &
                                            " trong WIsystem, làm ơn liên hệ mới bộ phận QA để add thêm thông tin mới cho Mã linh kiện này!")
                                txtMSL.Text = ""
                                Exit Sub
                            End If
                        End Using
                    End Using
                Catch
                End Try
            End If

            txtComponentID.Focus()

            '========================
            ' 3) RemainingExposure 
            '========================
            If chkRemainExposure.Checked = True Then
                Try
                    Using cn As New SqlConnection(Datalayer.GetConnectionUS().ConnectionString)
                        Using cmd As New SqlCommand("SP_Get_ComponentExposure_Old", cn)
                            cmd.CommandType = CommandType.StoredProcedure
                            cmd.CommandTimeout = 60

                            cn.Open()
                            cmd.Parameters.Add(New SqlParameter("@ComponentID", txtComponentID.Text.Trim))

                            Dim dt_us As New DataTable()
                            Using rd = cmd.ExecuteReader()
                                dt_us.Load(rd)
                            End Using

                            If dt_us.Rows.Count > 0 Then
                                RemainingExposure = Convert.ToString(dt_us.Rows(0)("RemainingExposure")).Trim()
                                txtRemainingExposure.Text = RemainingExposure
                            Else
                                RemainingExposure = ""
                                txtRemainingExposure.Text = ""
                            End If
                        End Using
                    End Using
                Catch
                End Try
            End If

            '========================
            ' 4) ParentComponentID 
            '========================
            ParentComponentID = txtComponentID.Text

        Catch ex As Exception
            MessageBox.Show(ex.Message)
        End Try
    End Sub

    '========================
    ' Helpers: chống DBNull/empty
    '========================
    Private Function GetRowStr(r As DataRow, col As String) As String
        If r Is Nothing OrElse r.Table Is Nothing Then Return ""
        If Not r.Table.Columns.Contains(col) Then Return ""
        If r.IsNull(col) Then Return ""
        Return Convert.ToString(r(col)).Trim()
    End Function

    Private Function GetRowInt(r As DataRow, col As String, Optional defaultVal As Integer = 0) As Integer
        If r Is Nothing OrElse r.Table Is Nothing Then Return defaultVal
        If Not r.Table.Columns.Contains(col) Then Return defaultVal
        If r.IsNull(col) Then Return defaultVal
        Dim n As Integer
        If Integer.TryParse(Convert.ToString(r(col)).Trim(), n) Then Return n
        Return defaultVal
    End Function

    Private Function IsDBNullField(r As DataRow, col As String) As Boolean
        If r Is Nothing OrElse r.Table Is Nothing OrElse Not r.Table.Columns.Contains(col) Then Return True
        Return r.IsNull(col)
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

    '            If dsComponentInfo.Tables(0).Rows(0).IsNull("QtyPerPackage") Then
    '                txtQtyPackage.Text = ""
    '                txtOriginQty.Text = ""
    '            Else
    '                'OriginQty = dsComponentInfo.Tables(0).Rows(0)("QtyPerPackage")
    '                txtQtyPackage.Text = dsComponentInfo.Tables(0).Rows(0)("QtyPerPackage")
    '            End If
    '            If dsComponentInfo.Tables(0).Rows(0).IsNull("OriginQty") Then
    '                txtQtyPackage.Text = ""
    '                txtOriginQty.Text = ""
    '            Else
    '                OriginQty = dsComponentInfo.Tables(0).Rows(0)("OriginQty")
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
    '            ' ParentComponentID = txtComponentID.Text
    '            'ParentComponentID = ""
    '            If dsComponentInfo.Tables(0).Rows(0).IsNull("Receipt_num") Then
    '                txtReceipt_num.Text = ""
    '            Else
    '                txtReceipt_num.Text = dsComponentInfo.Tables(0).Rows(0)("Receipt_num")
    '            End If
    '            txtDescription.Text = IIf(dsComponentInfo.Tables(0).Rows(0).IsNull("Description"), "", dsComponentInfo.Tables(0).Rows(0)("Description"))
    '            txtvendor.Text = IIf(dsComponentInfo.Tables(0).Rows(0).IsNull("Vendor"), "", dsComponentInfo.Tables(0).Rows(0)("Vendor"))

    '            '' Dim dsMSL As DataSet = Mydata.dsGetMSLFromOracleAgile(txtPN.Text)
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
    '                        Exit Sub
    '                    End If

    '                Catch ex As Exception

    '                End Try
    '            End If
    '            'txtComponentID.Text = ""
    '            txtComponentID.Focus()

    '            ' Get RemainingExposure 

    '            If chkRemainExposure.Checked = True Then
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
    '            End If


    '            'End RemainingExposure 

    '        Else

    '        End If
    '        ' ParentComponentID = ""
    '        ParentComponentID = txtComponentID.Text
    '    Catch ex As Exception
    '        MessageBox.Show(ex.Message)

    '    End Try

    'End Sub

    Private Sub tbnSearch_Click(ByVal sender As System.Object, ByVal e As System.EventArgs) Handles tbnSearch.Click
        Search()
    End Sub

    Private Sub btnPrint_Click(ByVal sender As System.Object, ByVal e As System.EventArgs) Handles btnPrint.Click
        Save()
    End Sub

    Private Sub txtQtyPackage_TextChanged(ByVal sender As System.Object, ByVal e As System.EventArgs) Handles txtQtyPackage.TextChanged
        'txtOriginQty.Text = txtQtyPackage.Text
    End Sub

    Private Sub txtComponentID_KeyPress(ByVal sender As System.Object, ByVal e As System.Windows.Forms.KeyPressEventArgs) Handles txtComponentID.KeyPress
        If (Asc(e.KeyChar)) = Keys.Enter Then
            Search()
        End If
    End Sub

    Private Sub ChkUnigenPN_CheckedChanged(ByVal sender As System.Object, ByVal e As System.EventArgs) Handles ChkUnigenPN.CheckedChanged

        If ChkUnigenPN.Checked = True Then
            txtPN.ReadOnly = True
        Else
            txtPN.ReadOnly = False
        End If

    End Sub
End Class