
Imports System.Data.SqlClient
Public Class Re_PrintComponentID

    Dim mydaya As New Datalayer
    Dim dsComponent As DataSet

    Dim btaPP As New BarTender.ApplicationClass
    Dim BTFormat As BarTender.Format
    Dim Mydata As New Datalayer

    Dim connection As SqlConnection
    Dim cmd As SqlCommand

    Private Sub txtComponentID_KeyPress(ByVal sender As System.Object, ByVal e As System.Windows.Forms.KeyPressEventArgs) Handles txtComponentID.KeyPress, txtQtyPer.KeyPress, txtOriginQty.KeyPress
        If (Asc(e.KeyChar)) = Keys.Enter Then
            If txtComponentID.Text.Trim = "" Then
                MessageBox.Show("What's ComponentID?", "Missing ComponentID", MessageBoxButtons.YesNo, MessageBoxIcon.Exclamation)
                txtComponentID.Focus()
                Exit Sub
            Else
                dsComponent = mydaya.GetdsReprintLabel(txtComponentID.Text.Trim)
                DGV.DataSource = dsComponent.Tables(0)
            End If
            '  PrintLabel()
        End If
    End Sub



    Private Sub PrintLabel()


        If txtComponentID.Text.Trim = "" Then
            MessageBox.Show("What's ComponentID?", "Missing ComponentID", MessageBoxButtons.YesNo, MessageBoxIcon.Exclamation)
            txtComponentID.Focus()
            Exit Sub
        End If
        Try

            Dim NumBerOfLabels As Integer

            NumBerOfLabels = nudCopiesOfLabel.Value
            Dim ReptCnt As Integer

            Dim Path As String = Application.StartupPath & "\componentID.btw"
            ' BTFormat = btaPP.Formats.Open("C:\Barcode\componentID.btw")
            BTFormat = btaPP.Formats.Open(Path)


            For ReptCnt = 0 To NumBerOfLabels - 1



                dsComponent = mydaya.GetdsReprintLabel(txtComponentID.Text.Trim)
                DGV.DataSource = dsComponent.Tables(0)

                'Dim Path As String = Application.StartupPath & "\componentID.btw"
                '' BTFormat = btaPP.Formats.Open("C:\Barcode\componentID.btw")
                'BTFormat = btaPP.Formats.Open(Path)

                Dim MyRow As DataRow
                For Each MyRow In dsComponent.Tables(0).Rows
                    Dim Cust As String
                    Dim ComponentID As String
                    Dim QtyPerPack As String
                    Dim LotCode, DateCode As String
                    Dim Loc As String
                    Dim PN As String
                    Dim MfgPN As String
                    Dim SEQ As String
                    Dim None_InSpection As String

                    SEQ = "Reprint"

                    If MyRow.IsNull("ComponentID") = True Then
                        ComponentID = ""
                    Else
                        ComponentID = MyRow.Item("ComponentID")
                    End If

                    If MyRow.IsNull("QtyPerPackage") = True Then
                        QtyPerPack = ""
                    Else
                        QtyPerPack = MyRow.Item("QtyPerPackage")
                    End If


                    If MyRow.IsNull("UGPN") = True Then
                        PN = ""
                    Else
                        PN = MyRow.Item("UGPN")
                    End If


                    If MyRow.IsNull("LotCode") = True Then
                        LotCode = ""
                    Else
                        LotCode = MyRow.Item("LotCode")
                    End If


                    If MyRow.IsNull("StorageLoc") = True Then
                        Loc = ""
                    Else
                        Loc = MyRow.Item("StorageLoc")
                    End If


                    If MyRow.IsNull("MfgPN") = True Then
                        MfgPN = ""
                    Else
                        MfgPN = MyRow.Item("MfgPN")
                    End If



                    If MyRow.IsNull("DateCode") = True Then
                        DateCode = ""
                    Else
                        DateCode = MyRow.Item("DateCode")
                    End If


                    'If txtCustomer.Text.Trim.ToUpper = "" Then
                    '    Cust = ""
                    'Else
                    '    Cust = txtCustomer.Text.Trim.ToUpper
                    'End If


                    BTFormat.SetNamedSubStringValue("UnigenPN", PN)
                    BTFormat.SetNamedSubStringValue("ComponentID", ComponentID)
                    BTFormat.SetNamedSubStringValue("Description", MfgPN)
                    BTFormat.SetNamedSubStringValue("StorageLoc", Loc)
                    BTFormat.SetNamedSubStringValue("LotCode", LotCode)
                    BTFormat.SetNamedSubStringValue("DateCode", DateCode)
                    BTFormat.SetNamedSubStringValue("Customer", Cust)
                    BTFormat.SetNamedSubStringValue("SEQ", SEQ)
                    BTFormat.PrintOut()
                Next



            Next
            BTFormat.Close(BarTender.BtSaveOptions.btSaveChanges)

            '   BTFormat.Close(BarTender.BtSaveOptions.btDoNotSaveChanges)

            ' BTFormat.Close()
            System.Runtime.InteropServices.Marshal.ReleaseComObject(BTFormat)
            BTFormat = Nothing


            ' txtCustomer.Text = ""

            txtComponentID.Text = ""
            txtComponentID.Focus()
        Catch ex As Exception
            MessageBox.Show(ex.Message)

        End Try



    End Sub

    Private Sub Re_PrintComponentID_Load(ByVal sender As System.Object, ByVal e As System.EventArgs) Handles MyBase.Load
        lblUser.Text = Datalayer.LoginName
        ChkUnigenPN.Checked = True
        radSPL.Checked = True
    End Sub

    Private Sub DataGridView1_CellContentClick(ByVal sender As System.Object, ByVal e As System.Windows.Forms.DataGridViewCellEventArgs) Handles DGV.CellContentClick
        Try
            Me.lblControlID.Text = Me.DGV.CurrentRow.Cells(0).Value.ToString.Trim
            Me.txtComponentID.Text = Me.DGV.CurrentRow.Cells(1).Value.ToString.Trim
            Me.txtDateCode.Text = Me.DGV.CurrentRow.Cells(7).Value.ToString.Trim
            Me.txtLotCode.Text = Me.DGV.CurrentRow.Cells(4).Value.ToString.Trim
            Me.txtQtyPer.Text = Me.DGV.CurrentRow.Cells(2).Value.ToString.Trim
            Me.txtMfgPN.Text = Me.DGV.CurrentRow.Cells(6).Value.ToString.Trim
            Me.txtPO.Text = Me.DGV.CurrentRow.Cells(8).Value.ToString.Trim
            Me.txtPN.Text = Me.DGV.CurrentRow.Cells(3).Value.ToString.Trim
            Me.txtMfger.Text = Me.DGV.CurrentRow.Cells(9).Value.ToString.Trim
            Me.txtLoc.Text = Me.DGV.CurrentRow.Cells(5).Value.ToString.Trim
            Me.txtOriginQty.Text = Me.DGV.CurrentRow.Cells(10).Value.ToString.Trim
            If (Me.DGV.CurrentRow.Cells("ESDS").Value.ToString.Trim = "True") Then
                Me.checkbox_ESDS.Checked = True
            Else
                Me.checkbox_ESDS.Checked = False
            End If
            If (Me.DGV.CurrentRow.Cells("None_InSpection").Value.ToString.Trim = "True") Then
                Me.Checkbox_noneInspect.Checked = True
            Else
                Me.Checkbox_noneInspect.Checked = False
            End If
        Catch ex As Exception

        End Try
    End Sub

    Private Function Validation() As Boolean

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

        If txtQtyPer.Text = "" Then
            MessageBox.Show("Missing Qty per Package!")
            txtQtyPer.Focus()
            Return False
            Exit Function
        End If


        If Not IsNumeric(txtQtyPer.Text.Trim) Then
            MessageBox.Show("Qty per Package has to be an numeric integer number!")
            txtQtyPer.Text = ""
            txtQtyPer.Focus()
            Return False
            Exit Function
        End If

        If (CType(txtQtyPer.Text.Trim, Single) - CType(txtQtyPer.Text.Trim, Integer)) <> 0 Then
            MessageBox.Show("Qty per Package has to be an numeric intrger number!")

            txtQtyPer.Focus()
            Return False
            Exit Function
        ElseIf CType(txtQtyPer.Text.Trim, Single) < 0 Then
            MessageBox.Show("Qty per Package has to be a positive numeric integer!")

            txtQtyPer.Focus()
            Return False
            Exit Function
        End If

        Return True

    End Function
    Private Sub CleanUp()
        If chkLotCode.Checked = False Then
            txtLotCode.Text = ""
        End If

        If chkDateCode.Checked = False Then
            txtDateCode.Text = ""
        End If
        If ChkMfgPN.Checked = False Then
            txtMfgPN.Text = ""
        End If
        If chkpo.Checked = False Then
            txtPO.Text = ""
        End If
        If ChkMfger.Checked = False Then
            txtMfger.Text = ""
        End If
        If chkLoc.Checked = False Then
            txtLoc.Text = ""
        End If
        If ChkUnigenPN.Checked = False Then
            txtPN.Text = ""
        End If
        txtComponentID.Text = ""

        txtQtyPer.Text = ""
        lblControlID.Text = ""

    End Sub


    Private Sub Save()
        Using scope As IDisposable = Datalayer.BeginAuditOperation("Reprint ComponentID labels.")
            SaveCore()
        End Using
    End Sub

    Private Sub SaveCore()
        If Validation() = True Then

            Dim NumBerOfSerlized, NumBerOfLabels As Integer
            NumBerOfLabels = CInt(nudCopiesOfLabel.Value)

            Dim dsControlID As DataSet

            ' === Bảo đảm đúng kiểu dữ liệu cho cột INT khi update ===
            Dim qtyPerPackage As Integer
            If Not Integer.TryParse(txtQtyPer.Text.Trim(), qtyPerPackage) Then
                MessageBox.Show("QtyPerPackage không hợp lệ (phải là số nguyên).", "Validation", MessageBoxButtons.OK, MessageBoxIcon.Warning)
                Exit Sub
            End If

            Dim originQty As Integer
            If Not Integer.TryParse(txtOriginQty.Text.Trim(), originQty) Then
                MessageBox.Show("OriginQty không hợp lệ (phải là số nguyên).", "Validation", MessageBoxButtons.OK, MessageBoxIcon.Warning)
                Exit Sub
            End If

            Try
                ' === 1) Update DB (giữ đúng thứ tự field cung cấp) ===
                dsControlID = Mydata.updateComponent_j(
                NumBerOfSerlized,
                txtPO.Text.Trim(),
                txtMfgPN.Text.Trim(),
                txtPN.Text.Trim(),
                txtMfger.Text.Trim(),
                txtLotCode.Text.Trim(),
                txtDateCode.Text.Trim(),
                qtyPerPackage,
                originQty,
                txtLoc.Text.Trim(),
                lblUser.Text.Trim().ToUpper().Trim(),
                lblControlID.Text.Trim()
            )

                ' === 2) Reload reprint label & bind DGV ===
                dsComponent = mydaya.GetdsReprintLabel(txtComponentID.Text.Trim())
                If dsComponent IsNot Nothing AndAlso dsComponent.Tables.Count > 0 Then
                    DGV.DataSource = dsComponent.Tables(0)
                Else
                    DGV.DataSource = Nothing
                End If

                ' === 3) In tem nếu tick ===
                If chkIntem.Checked = True Then
                    Dim ReptCnt As Integer

                    Dim Path As String = Application.StartupPath & "\componentID.btw"
                    BTFormat = btaPP.Formats.Open(Path)
                    Dim TwoD As String = ""
                    For ReptCnt = 0 To NumBerOfLabels - 1

                        Dim ComponentID As String
                        Dim QtyPerPack As String
                        Dim LotCode As String
                        Dim Loc As String
                        Dim PN As String
                        Dim MfgPN As String
                        Dim DateCode As String
                        Dim Cust As String
                        Dim SEQ As String
                        Dim MSL As String = ""
                        Dim Origin_Qty As String

                        ' === Lấy dữ liệu từ UI (giữ đúng như anh) ===
                        ComponentID = txtComponentID.Text.Trim()
                        QtyPerPack = txtQtyPer.Text.Trim()
                        PN = txtPN.Text.Trim()
                        LotCode = txtLotCode.Text.Trim()
                        Loc = txtLoc.Text.Trim()
                        MfgPN = txtMfgPN.Text.Trim()
                        Origin_Qty = txtOriginQty.Text.Trim()
                        DateCode = txtDateCode.Text.Trim()
                        TwoD = ComponentID & "P" & PN & "Q" & Origin_Qty.ToString()


                        ' Cust: chưa cấp nguồn => giữ rỗng
                        Cust = ""

                        SEQ = (ReptCnt + 1).ToString() & "/" & NumBerOfLabels.ToString()

                        ' === Map field vào Bartender đúng tên biến ===
                        BTFormat.SetNamedSubStringValue("UnigenPN", PN)
                        BTFormat.SetNamedSubStringValue("ComponentID", ComponentID)
                        BTFormat.SetNamedSubStringValue("Description", MfgPN)
                        BTFormat.SetNamedSubStringValue("StorageLoc", Loc)

                        ' Giữ đúng hành vi hiện tại: QtyPerPack in = OriginQty
                        BTFormat.SetNamedSubStringValue("QtyPerPack", Origin_Qty)

                        BTFormat.SetNamedSubStringValue("LotCode", LotCode)
                        BTFormat.SetNamedSubStringValue("DateCode", DateCode)
                        BTFormat.SetNamedSubStringValue("Customer", Cust)
                        BTFormat.SetNamedSubStringValue("SEQ", SEQ)
                        BTFormat.SetNamedSubStringValue("2D", TwoD)
                        ' === Jerry Add new MSL: giữ logic, sửa đóng kết nối chuẩn ===
                        Try
                            Using conn As New SqlConnection(Datalayer.GetConnection1().ConnectionString),
                              cmdMsl As New SqlCommand("spGetMSL_ComponentID", conn)

                                cmdMsl.CommandType = CommandType.StoredProcedure
                                cmdMsl.Parameters.Add(New SqlParameter("@UnigenPN", PN.Trim()))
                                cmdMsl.Parameters.Add(New SqlParameter("@MfgPN", MfgPN.Trim()))
                                cmdMsl.Parameters.Add(New SqlParameter("@DEV", If(chkDEV.Checked, 1, 0)))

                                conn.Open()

                                Dim dt_ As New DataTable()
                                Using rdr = cmdMsl.ExecuteReader()
                                    dt_.Load(rdr)
                                End Using

                                If dt_.Rows.Count > 0 Then
                                    MSL = dt_.Rows(0)("msllevel").ToString().Trim()
                                Else
                                    MessageBox.Show("Không tồn tại UGPN:" & PN.Trim() &
                                                " trong WIsystem, làm ơn liên hệ QA để add thêm thông tin mới cho mã linh kiện này!",
                                                "MSL Missing",
                                                MessageBoxButtons.OK,
                                                MessageBoxIcon.Warning)
                                    MSL = ""
                                    Exit Sub
                                End If
                            End Using

                        Catch ex As Exception
                            MessageBox.Show("Lỗi lấy MSL: " & ex.Message, "Error", MessageBoxButtons.OK, MessageBoxIcon.Error)
                            Return
                        End Try

                        BTFormat.SetNamedSubStringValue("MSL", MSL)

                        ' === HF ===
                        getInforHF_FromWI(PN.Trim(), MfgPN.Trim())
                        BTFormat.SetNamedSubStringValue("HF", HF)

                        ' === ESDS / None Inspection ===
                        If checkbox_ESDS.Checked = True Then
                            BTFormat.SetNamedSubStringValue("ESDS", "ESDS")
                        Else
                            BTFormat.SetNamedSubStringValue("ESDS", "")
                        End If

                        If Checkbox_noneInspect.Checked = True Then
                            BTFormat.SetNamedSubStringValue("None_InSpection", "Non-Insp")
                        Else
                            BTFormat.SetNamedSubStringValue("None_InSpection", "")
                        End If

                        ' === AREA ===
                        If radSPL.Checked = True Then
                            BTFormat.SetNamedSubStringValue("AREA", "SPL")
                        ElseIf radRTN.Checked = True Then
                            BTFormat.SetNamedSubStringValue("AREA", "RTN")
                        ElseIf radRCV.Checked = True Then
                            BTFormat.SetNamedSubStringValue("AREA", "")
                        Else
                            BTFormat.SetNamedSubStringValue("AREA", "")
                        End If

                        BTFormat.PrintOut()
                    Next

                    ' Close template
                    BTFormat.Close(BarTender.BtSaveOptions.btDoNotSaveChanges)
                    System.Runtime.InteropServices.Marshal.ReleaseComObject(BTFormat)
                    BTFormat = Nothing

                    CleanUp()
                Else
                    'Khong in tem
                End If

            Catch ex As Exception
                If Not Datalayer.TryRecordAuditFailure("Re-PrintComponentID operation error (may be partial)", Nothing, ex) Then MessageBox.Show("Failure audit could not be saved.")
                MessageBox.Show(ex.Message, "Error", MessageBoxButtons.OK, MessageBoxIcon.Error)
            End Try

        End If
    End Sub

    'Private Sub Save()
    '    If Validation() = True Then

    '        Dim NumBerOfSerlized, NumBerOfLabels As Integer

    '        NumBerOfLabels = nudCopiesOfLabel.Value
    '        Dim dsControlID As DataSet

    '        Try
    '            dsControlID = Mydata.updateComponent_j(NumBerOfSerlized, txtPO.Text.Trim, txtMfgPN.Text.Trim, txtPN.Text.Trim, txtMfger.Text.Trim, txtLotCode.Text.Trim, txtDateCode.Text.Trim, txtQtyPer.Text.Trim, txtOriginQty.Text, txtLoc.Text.Trim, lblUser.Text.Trim.ToUpper.Trim, lblControlID.Text.Trim)


    '            dsComponent = mydaya.GetdsReprintLabel(txtComponentID.Text.Trim)
    '            DGV.DataSource = dsComponent.Tables(0)

    '            If chkIntem.Checked = True Then
    '                Dim ReptCnt As Integer

    '                Dim Path As String = Application.StartupPath & "\componentID.btw"
    '                ' BTFormat = btaPP.Formats.Open("C:\Barcode\componentID.btw")
    '                BTFormat = btaPP.Formats.Open(Path)
    '                Dim MyRow As DataRow
    '                For Each MyRow In dsComponent.Tables(0).Rows
    '                    For ReptCnt = 0 To NumBerOfLabels - 1


    '                        'Dim ComponentID As String
    '                        'Dim QtyPerPack As String
    '                        'Dim LotCode As String
    '                        'Dim Loc As String
    '                        'Dim PN As String
    '                        'Dim MfgPN As String

    '                        'Dim DateCode As String
    '                        'Dim Cust As String
    '                        'Dim SEQ As String
    '                        'Dim MyTier As String = ""


    '                        'ComponentID = MyRow.Item("ComponentID")

    '                        'QtyPerPack = MyRow.Item("QtyPerPackage")
    '                        'PN = MyRow.Item("UGPN")
    '                        'LotCode = MyRow.Item("LotCode")
    '                        'Loc = MyRow.Item("StorageLoc")
    '                        'MfgPN = MyRow.Item("MfgPN")
    '                        '' MyTier = IIf(MyRow.IsNull("TIER"), "", MyRow.Item("TIER"))

    '                        'DateCode = MyRow.Item("DateCode")

    '                        ''If txtCustomer.Text.Trim.ToUpper = "" Then
    '                        ''    Cust = ""
    '                        ''Else
    '                        ''    Cust = txtCustomer.Text.Trim.ToUpper
    '                        ''End If

    '                        'SEQ = (ReptCnt + 1).ToString / NumBerOfLabels
    '                        ' '' MessageBox.Show(ComponentID)

    '                        'BTFormat.SetNamedSubStringValue("UnigenPN", PN)
    '                        'BTFormat.SetNamedSubStringValue("ComponentID", ComponentID)
    '                        'BTFormat.SetNamedSubStringValue("Description", MfgPN)
    '                        'BTFormat.SetNamedSubStringValue("StorageLoc", Loc)
    '                        'BTFormat.SetNamedSubStringValue("QtyPerPack", QtyPerPack)

    '                        'BTFormat.SetNamedSubStringValue("LotCode", LotCode)
    '                        'BTFormat.SetNamedSubStringValue("DateCode", DateCode)
    '                        'BTFormat.SetNamedSubStringValue("Customer", Cust)
    '                        'BTFormat.SetNamedSubStringValue("SEQ", SEQ)

    '                        'BTFormat.PrintOut()
    '                    Next

    '                Next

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
    '                    Dim Origin_Qty As String

    '                    'ComponentID = MyRow.Item("ComponentID")

    '                    'QtyPerPack = MyRow.Item("QtyPerPackage")
    '                    'PN = MyRow.Item("UGPN")
    '                    'LotCode = MyRow.Item("LotCode")
    '                    'Loc = MyRow.Item("StorageLoc")
    '                    'MfgPN = MyRow.Item("MfgPN")

    '                    ComponentID = txtComponentID.Text
    '                    QtyPerPack = txtQtyPer.Text
    '                    PN = txtPN.Text
    '                    LotCode = txtLotCode.Text
    '                    Loc = txtLoc.Text
    '                    MfgPN = txtMfgPN.Text
    '                    Origin_Qty = txtOriginQty.Text
    '                    ' MyTier = IIf(MyRow.IsNull("TIER"), "", MyRow.Item("TIER"))

    '                    ' DateCode = MyRow.Item("DateCode")
    '                    DateCode = txtDateCode.Text

    '                    'If txtCustomer.Text.Trim.ToUpper = "" Then
    '                    '    Cust = ""
    '                    'Else
    '                    '    Cust = txtCustomer.Text.Trim.ToUpper
    '                    'End If

    '                    SEQ = (ReptCnt + 1).ToString / NumBerOfLabels
    '                    '' MessageBox.Show(ComponentID)




    '                    BTFormat.SetNamedSubStringValue("UnigenPN", PN)
    '                    BTFormat.SetNamedSubStringValue("ComponentID", ComponentID)
    '                    BTFormat.SetNamedSubStringValue("Description", MfgPN)
    '                    BTFormat.SetNamedSubStringValue("StorageLoc", Loc)
    '                    'BTFormat.SetNamedSubStringValue("QtyPerPack", QtyPerPack)
    '                    BTFormat.SetNamedSubStringValue("QtyPerPack", Origin_Qty)
    '                    BTFormat.SetNamedSubStringValue("LotCode", LotCode)
    '                    BTFormat.SetNamedSubStringValue("DateCode", DateCode)
    '                    BTFormat.SetNamedSubStringValue("Customer", Cust)
    '                    BTFormat.SetNamedSubStringValue("SEQ", SEQ)

    '                    'Jerry Add new MSL
    '                    Try
    '                        Dim status As String = ""
    '                        connection = New SqlConnection(Datalayer.GetConnection1().ConnectionString)
    '                        cmd = New SqlCommand("spGetMSL_ComponentID", connection)
    '                        cmd.CommandType = System.Data.CommandType.StoredProcedure
    '                        connection.Open()
    '                        cmd.Parameters.Add(New SqlParameter("@UnigenPN", PN.Trim()))
    '                        cmd.Parameters.Add(New SqlParameter("@MfgPN", MfgPN.Trim()))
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
    '                        Else
    '                            MessageBox.Show("Không tồn tại UGPN:" + txtPN.Text.Trim() + " trong WIsystem, làm ơn liên hệ mới bộ phận QA để add thêm thông tin mới cho Mã linh kiện này!")
    '                            MSL = ""
    '                            Return
    '                        End If

    '                    Catch ex As Exception

    '                    End Try

    '                    'end jerry add get MSL
    '                    BTFormat.SetNamedSubStringValue("MSL", MSL)
    '                    getInforHF_FromWI(PN.Trim(), MfgPN.Trim())
    '                    BTFormat.SetNamedSubStringValue("HF", HF)

    '                    If checkbox_ESDS.Checked = True Then
    '                        BTFormat.SetNamedSubStringValue("ESDS", "ESDS")
    '                    Else
    '                        BTFormat.SetNamedSubStringValue("ESDS", "")
    '                    End If
    '                    If Checkbox_noneInspect.Checked = True Then
    '                        BTFormat.SetNamedSubStringValue("None_InSpection", "Non-Insp")
    '                    Else
    '                        BTFormat.SetNamedSubStringValue("None_InSpection", "")
    '                    End If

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


    '                '   BTFormat.Close(BarTender.BtSaveOptions.btSaveChanges)


    '                '   BTFormat.PrintOut()
    '                BTFormat.Close(BarTender.BtSaveOptions.btDoNotSaveChanges)

    '                ' BTFormat.Close()
    '                System.Runtime.InteropServices.Marshal.ReleaseComObject(BTFormat)
    '                BTFormat = Nothing





    '                CleanUp()
    '            Else
    '                'Khong in tem
    '            End If


    '        Catch ex As Exception
    '            MessageBox.Show(ex.Message)

    '        End Try

    '    End If
    'End Sub

    Dim HF As String = ""
    Dim ESDS As String = ""
    Dim None_InSpection As String = ""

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

                If dt_.Rows(0)("ESDS") IsNot DBNull.Value And Convert.ToInt32(dt_.Rows(0)("ESDS").ToString().Trim()) = 1 Then
                    ESDS = "ESDS"
                Else
                    ESDS = ""
                End If

                If dt_.Rows(0)("None_InSpection") IsNot DBNull.Value And Convert.ToInt32(dt_.Rows(0)("None_InSpection").ToString().Trim()) = 1 Then
                    None_InSpection = "Non-Insp"
                Else
                    None_InSpection = ""
                End If
            Else
                HF = ""
                ESDS = ""
                None_InSpection = ""
            End If


        Catch ex As Exception

        End Try
        'end check HF
    End Sub

    Private Sub btnPrint_Click(ByVal sender As System.Object, ByVal e As System.EventArgs) Handles btnPrint.Click
        Save()


    End Sub

    Private Sub ChkUnigenPN_CheckedChanged(ByVal sender As System.Object, ByVal e As System.EventArgs) Handles ChkUnigenPN.CheckedChanged

        If ChkUnigenPN.Checked = True Then
            txtPN.ReadOnly = True
        Else
            txtPN.ReadOnly = False
        End If

    End Sub
End Class