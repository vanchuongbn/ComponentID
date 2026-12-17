Imports System.Data.SqlClient
Public Class frmPull2Print
    Dim dsinfo As DataSet
    Dim mydata As New Datalayer
    Dim btaPP As New BarTender.ApplicationClass
    Dim BTFormat As BarTender.Format
    Dim btaPP1 As New BarTender.ApplicationClass
    Dim BTFormat1 As BarTender.Format
    Dim btaPP2 As New BarTender.ApplicationClass
    Dim BTFormat2 As BarTender.Format
    Dim btaPP3 As New BarTender.ApplicationClass
    Dim BTFormat3 As BarTender.Format
    Dim MSG As BarTender.Message

    Dim dsUnigenPN As DataSet
    Dim dsDateExchange As DataSet
    Dim DAL_common As DAL_Common

    Private Sub btnPrintRec_Click(ByVal sender As System.Object, ByVal e As System.EventArgs) Handles btnPrintRec.Click
        Receipt()
    End Sub

    Private Sub Receipt()

        Try
            dsinfo = mydata.dsGetFromOracle(txtRecipt.Text.Trim(), "")

            If dsinfo Is Nothing OrElse dsinfo.Tables.Count = 0 Then Exit Sub
            If dsinfo.Tables(0).Rows.Count = 0 Then Exit Sub

            Dim dt As DataTable = dsinfo.Tables(0)

            DGV.AutoGenerateColumns = True
            DGV.DataSource = dt

            ' ===== ReadOnly như code cũ =====
            If DGV.Columns.Count > 0 Then
                If DGV.Columns.Count > 0 Then DGV.Columns(0).ReadOnly = True
                If DGV.Columns.Count > 1 Then DGV.Columns(1).ReadOnly = True
                If DGV.Columns.Count > 2 Then DGV.Columns(2).ReadOnly = True
                If DGV.Columns.Count > 3 Then DGV.Columns(3).ReadOnly = False
                If DGV.Columns.Count > 4 Then DGV.Columns(4).ReadOnly = False
                If DGV.Columns.Count > 5 Then DGV.Columns(5).ReadOnly = True
                If DGV.Columns.Count > 6 Then DGV.Columns(6).ReadOnly = True
                If DGV.Columns.Count > 7 Then DGV.Columns(7).ReadOnly = False
                If DGV.Columns.Count > 8 Then DGV.Columns(8).ReadOnly = False
                If DGV.Columns.Count > 9 Then DGV.Columns(9).ReadOnly = True
                If DGV.Columns.Count > 10 Then DGV.Columns(10).ReadOnly = False
                If DGV.Columns.Count > 11 Then DGV.Columns(11).ReadOnly = False
                If DGV.Columns.Count > 12 Then DGV.Columns(12).ReadOnly = False
                If DGV.Columns.Count > 13 Then DGV.Columns(13).ReadOnly = False
                If DGV.Columns.Count > 14 Then DGV.Columns(14).ReadOnly = False
                If DGV.Columns.Count > 15 Then DGV.Columns(15).ReadOnly = False
            End If

            txtRecipt.Text = ""
            txtRecipt.Focus()

            ' ===== Khai báo biến =====
            Dim PN As String = ""
            Dim mfgPN As String = ""
            Dim Mfger As String = ""
            Dim LotCode As String = ""
            Dim DateCode As String = ""
            Dim Loc As String = ""
            Dim PO As String = ""
            Dim Receipt_num As String = ""
            Dim TransactionDate As String = ""
            Dim COUNTRY_OF_ORIGIN_CODE As String = ""

            ' ===== Lấy dữ liệu  =====
            Dim I As Integer
            For I = 0 To dt.Rows.Count - 1

                PO = If(dt.Rows(I).IsNull("PO_NUMBER"), "", dt.Rows(I)("PO_NUMBER").ToString())
                PN = If(dt.Rows(I).IsNull("UNIGEN_ITEM_CODE"), "", dt.Rows(I)("UNIGEN_ITEM_CODE").ToString())
                mfgPN = If(dt.Rows(I).IsNull("MFG_PART_NUMBER"), "", dt.Rows(I)("MFG_PART_NUMBER").ToString())
                Mfger = If(dt.Rows(I).IsNull("MANUFACTURER"), "", dt.Rows(I)("MANUFACTURER").ToString())
                LotCode = If(dt.Rows(I).IsNull("MFR_LOT_CODE"), "", dt.Rows(I)("MFR_LOT_CODE").ToString())
                DateCode = If(dt.Rows(I).IsNull("MFR_DATE_CODE"), "", dt.Rows(I)("MFR_DATE_CODE").ToString())
                Loc = If(dt.Rows(I).IsNull("UG_LOCATOR"), "", dt.Rows(I)("UG_LOCATOR").ToString())
                Receipt_num = If(dt.Rows(I).IsNull("RECEIPT_NUM"), "", dt.Rows(I)("RECEIPT_NUM").ToString())
                COUNTRY_OF_ORIGIN_CODE = If(dt.Rows(I).IsNull("COUNTRY_OF_ORIGIN_CODE"), "", dt.Rows(I)("COUNTRY_OF_ORIGIN_CODE").ToString())

                If dt.Rows(I).IsNull("TRANSACTION_DATE") Then
                    TransactionDate = ""
                Else
                    Try
                        TransactionDate = Convert.ToDateTime(dt.Rows(I)("TRANSACTION_DATE")).ToString("yyyy-MM-dd 00:00")
                    Catch
                        TransactionDate = ""
                    End Try
                End If

                ModVar.UGPN_Origin = PN
                ModVar.MFG_Origin = mfgPN

            Next

            ' ===== Check exist UGPN in WI system =====
            ' ===== Check exist UGPN in WI system =====
            Try
                Dim dev As Integer = If(chkDEV.Checked, 1, 0)
                Dim pnVal As String = If(PN, "").Trim()
                Dim mfgVal As String = If(mfgPN, "").Trim()

                Using connection As New SqlConnection(Datalayer.GetConnection1().ConnectionString),
                      cmd As New SqlCommand("spGetMSL_ComponentID1", connection)

                    cmd.CommandType = CommandType.StoredProcedure
                    cmd.Parameters.Add("@UnigenPN", SqlDbType.VarChar, 40).Value = pnVal
                    cmd.Parameters.Add("@MfgPN", SqlDbType.VarChar, 50).Value = mfgVal
                    cmd.Parameters.Add("@DEV", SqlDbType.Int).Value = dev

                    connection.Open()

                    Dim exists As Boolean
                    Using rdr As SqlDataReader = cmd.ExecuteReader(CommandBehavior.SingleRow)
                        exists = rdr.Read()
                    End Using

                    If Not exists Then
                        If pnVal <> "" Then
                            Dim ok As Boolean = DAL_Common.Components_Wating_WI_Create_Add(
                                PO, pnVal, mfgVal, Mfger, LotCode, DateCode, Receipt_num, TransactionDate
                            )

                        End If

                        MessageBox.Show(
                            "Không tồn tại UGPN:" & pnVal &
                            " trong WIsystem, làm ơn liên hệ bộ phận QA để add thêm thông tin mới cho Mã linh kiện này!"
                        )
                        Exit Sub
                    End If
                End Using

            Catch ex As Exception
                AddWrr("Check UGPN error: " & ex.Message)
            End Try



        Catch ex As Exception
            AddWrr(ex.Message)
        End Try

    End Sub



    'Private Sub Receipt()


    '    Try
    '        dsinfo = mydata.dsGetFromOracle(txtRecipt.Text.Trim, "")
    '        DGV.DataSource = dsinfo.Tables(0)
    '        DGV.Columns(0).ReadOnly = True
    '        DGV.Columns(1).ReadOnly = True
    '        DGV.Columns(2).ReadOnly = True
    '        DGV.Columns(3).ReadOnly = false
    '        DGV.Columns(4).ReadOnly = false
    '        DGV.Columns(5).ReadOnly = True
    '        DGV.Columns(6).ReadOnly = True
    '        DGV.Columns(7).ReadOnly = False
    '        DGV.Columns(8).ReadOnly = False
    '        DGV.Columns(9).ReadOnly = True
    '        DGV.Columns(10).ReadOnly = False
    '        DGV.Columns(11).ReadOnly = False
    '        DGV.Columns(12).ReadOnly = False
    '        DGV.Columns(13).ReadOnly = False
    '        DGV.Columns(14).ReadOnly = False
    '        DGV.Columns(15).ReadOnly = False
    '        txtRecipt.Text = ""
    '        txtRecipt.Focus()

    '        'Jerry add check exist UGPN in WI system
    '        Dim PN As String = ""
    '        Dim mfgPN As String = ""
    '        Dim Mfger As String = ""
    '        Dim LotCode, DateCode, Loc, PO As String
    '        Dim Receipt_num As String = ""
    '        Dim TransactionDate As String = ""
    '        If dsinfo.Tables(0).Rows.Count > 0 Then
    '            Dim I As Integer
    '            For I = 0 To dsinfo.Tables(0).Rows.Count - 1

    '                If dsinfo.Tables(0).Rows(I).IsNull("PO_NUMBER") Then
    '                    PO = ""
    '                Else
    '                    PO = dsinfo.Tables(0).Rows(I)("PO_NUMBER")
    '                End If
    '                If dsinfo.Tables(0).Rows(I).IsNull("UNIGEN_ITEM_CODE") Then
    '                    PN = ""
    '                Else
    '                    PN = dsinfo.Tables(0).Rows(I)("UNIGEN_ITEM_CODE")
    '                    ModVar.UGPN_Origin = PN
    '                End If
    '                '  End If
    '                If dsinfo.Tables(0).Rows(I).IsNull("MFG_PART_NUMBER") Then
    '                    mfgPN = ""
    '                Else
    '                    mfgPN = dsinfo.Tables(0).Rows(I)("MFG_PART_NUMBER")
    '                    ModVar.MFG_Origin=mfgPN
    '                End If

    '                If dsinfo.Tables(0).Rows(I).IsNull("MANUFACTURER") Then
    '                    Mfger = ""
    '                Else
    '                    Mfger = dsinfo.Tables(0).Rows(I)("MANUFACTURER")
    '                End If
    '                If dsinfo.Tables(0).Rows(I).IsNull("MFR_LOT_CODE") Then
    '                    LotCode = ""
    '                Else
    '                    LotCode = dsinfo.Tables(0).Rows(I)("MFR_LOT_CODE")
    '                End If
    '                If dsinfo.Tables(0).Rows(I).IsNull("MFR_DATE_CODE") Then
    '                    DateCode = ""
    '                Else
    '                    DateCode = dsinfo.Tables(0).Rows(I)("MFR_DATE_CODE")
    '                End If
    '                If dsinfo.Tables(0).Rows(I).IsNull("UG_LOCATOR") Then
    '                    Loc = ""
    '                Else
    '                    Loc = dsinfo.Tables(0).Rows(I)("UG_LOCATOR")
    '                End If
    '                If dsinfo.Tables(0).Rows(I).IsNull("Receipt_num") Then
    '                    Receipt_num = ""
    '                Else
    '                    Receipt_num = dsinfo.Tables(0).Rows(I)("Receipt_num")
    '                End If
    '                If dsinfo.Tables(0).Rows(I).IsNull("TRANSACTION_DATE") Then
    '                    TransactionDate = ""
    '                Else
    '                    Try
    '                        TransactionDate = Convert.ToDateTime(dsinfo.Tables(0).Rows(I)("TRANSACTION_DATE")).ToString("yyyy-MM-dd 00:00")
    '                    Catch ex As Exception

    '                    End Try

    '                End If
    '            Next
    '        End If

    '        Try
    '            Dim status As String = ""
    '            connection = New SqlConnection(Datalayer.GetConnection1().ConnectionString)
    '            cmd = New SqlCommand("spGetMSL_ComponentID1", connection)
    '            cmd.CommandType = System.Data.CommandType.StoredProcedure
    '            connection.Open()
    '            cmd.Parameters.Add(New SqlParameter("@UnigenPN", PN.Trim()))
    '            cmd.Parameters.Add(New SqlParameter("@MfgPN", mfgPN.Trim()))

    '            If chkDEV.Checked = True Then
    '                cmd.Parameters.Add(New SqlParameter("@DEV", 1))
    '            Else
    '                cmd.Parameters.Add(New SqlParameter("@DEV", 0))
    '            End If

    '            Dim dt_ As DataTable = New DataTable()
    '            dt_.Load(cmd.ExecuteReader())
    '            connection.Dispose()
    '            connection.Close()
    '            If dt_.Rows.Count > 0 Then
    '            Else
    '                If (PN <> "") Then
    '                    DAL_common.Components_Wating_WI_Create_Add(PO, PN, mfgPN, Mfger, LotCode, DateCode, Receipt_num, TransactionDate)
    '                End If

    '                MessageBox.Show("Không tồn tại UGPN:" + PN + " trong WIsystem, làm ơn liên hệ mới bộ phận QA để add thêm thông tin mới cho Mã linh kiện này!")
    '                Exit Sub
    '            End If
    '        Catch ex As Exception

    '        End Try
    '        'end

    '    Catch ex As Exception
    '        AddWrr(ex.Message)
    '    End Try
    'End Sub

    Private Sub frmPull2Print_FormClosed(ByVal sender As Object, ByVal e As System.Windows.Forms.FormClosedEventArgs) Handles Me.FormClosed
        Try

            btaPP.DBtApplication_Quit()
            System.Runtime.InteropServices.Marshal.ReleaseComObject(btaPP)
            btaPP = Nothing

        Catch ex As Exception
            MessageBox.Show(ex.Message)
        End Try
    End Sub


    Private Sub btnPrint_Click(ByVal sender As System.Object, ByVal e As System.EventArgs) Handles btnPrint.Click
        PrintLabel()
    End Sub

    Dim connection As SqlConnection
    Dim cmd As SqlCommand

    Private Sub PrintLabel()
        '========================
        '  Optimized - same logic
        '========================
        Dim btComponent As BarTender.Format = Nothing   ' componentID.btw
        Dim btOpenBox1 As BarTender.Format = Nothing    ' openningbox1.btw
        Dim btOpenBox2 As BarTender.Format = Nothing    ' openningbox2.btw
        Dim btBroker As BarTender.Format = Nothing      ' Broker.btw
        Dim areaValue As String =
        If(radSPL.Checked, "SPL",
           If(radRTN.Checked, "RTN",
              If(radRCV.Checked, "RCV", "")))
        Try
            ' 1) Validate dataset
            If dsinfo Is Nothing OrElse dsinfo.Tables.Count = 0 OrElse dsinfo.Tables(0).Rows.Count = 0 Then
                AddWrr("Nothing to Print")
                Exit Sub
            End If

            If dsinfo.HasChanges() Then
                dsinfo.AcceptChanges()
            End If

            ' Validate NUM_OF_COPIES numeric
            For i As Integer = 0 To dsinfo.Tables(0).Rows.Count - 1
                Dim r As DataRow = dsinfo.Tables(0).Rows(i)
                If Not r.IsNull("NUM_OF_COPIES") Then
                    If Not IsNumeric(r("NUM_OF_COPIES")) Then
                        MessageBox.Show("NUM_OF_COPIES has to be a numeric integer!", "Error", MessageBoxButtons.OK, MessageBoxIcon.Stop)
                        Exit Sub
                    End If
                End If
            Next

            ' 2) Open BarTender formats ONCE
            Dim pathComponent As String = IO.Path.Combine(Application.StartupPath, "componentID.btw")
            Dim pathOpen1 As String = IO.Path.Combine(Application.StartupPath, "openningbox1.btw")
            Dim pathOpen2 As String = IO.Path.Combine(Application.StartupPath, "openningbox2.btw")
            Dim pathBroker As String = IO.Path.Combine(Application.StartupPath, "Broker.btw")

            btComponent = btaPP.Formats.Open(pathComponent)
            btOpenBox1 = btaPP1.Formats.Open(pathOpen1)
            btOpenBox2 = btaPP2.Formats.Open(pathOpen2)
            btBroker = btaPP3.Formats.Open(pathBroker)

            ' DEV flag
            Dim devFlag As Integer = If(chkDEV.Checked, 1, 0)
            Dim TwoD As String = ""
            ' 3) Main loop over dsinfo rows
            For i As Integer = 0 To dsinfo.Tables(0).Rows.Count - 1
                Dim r As DataRow = dsinfo.Tables(0).Rows(i)

                ' Read fields (same behavior)
                Dim qty As Integer = If(r.IsNull("QUANTITY"), 0, Convert.ToInt32(r("QUANTITY")))
                Dim po As String = Convert.ToString(r("PO_NUMBER"))
                Dim pn As String = Convert.ToString(r("UNIGEN_ITEM_CODE"))

                Dim mfgPN As String = If(r.IsNull("MFG_PART_NUMBER"), "", Convert.ToString(r("MFG_PART_NUMBER")))
                Dim mfger As String = If(r.IsNull("MANUFACTURER"), "", Convert.ToString(r("MANUFACTURER")))
                Dim lotCode As String = If(r.IsNull("MFR_LOT_CODE"), "", Convert.ToString(r("MFR_LOT_CODE")))
                Dim dateCode As String = If(r.IsNull("MFR_DATE_CODE"), "", Convert.ToString(r("MFR_DATE_CODE")))
                Dim loc As String = If(r.IsNull("UG_LOCATOR"), "", Convert.ToString(r("UG_LOCATOR")))
                Dim coo As String = If(r.IsNull("COUNTRY_OF_ORIGIN_CODE"), "", Convert.ToString(r("COUNTRY_OF_ORIGIN_CODE")))
                Dim copies As Integer
                If r.IsNull("NUM_OF_COPIES") Then
                    copies = 0
                Else
                    copies = Convert.ToInt32(r("NUM_OF_COPIES"))
                    If copies < 0 Then copies = 0
                End If

                Dim numOfSerial As Integer
                If r.IsNull("NUM_OF_SERIAL_LBL") Then
                    numOfSerial = 1
                ElseIf Convert.ToInt32(r("NUM_OF_SERIAL_LBL")) = 0 Then
                    numOfSerial = 1
                Else
                    numOfSerial = Convert.ToInt32(r("NUM_OF_SERIAL_LBL"))
                End If

                Dim tier As String = If(r.IsNull("TIER"), "", Convert.ToString(r("TIER")))
                Dim receiptNum As String = If(r.IsNull("Receipt_num"), "", Convert.ToString(r("Receipt_num")))
                Dim desc As String = If(r.IsNull("description"), "", Convert.ToString(r("description")))
                Dim vendor As String = If(r.IsNull("VENDOR_NAME"), "", Convert.ToString(r("VENDOR_NAME")))

                ' 4) Determine MSL (same logic)
                Dim msl As String = ""
                Dim shelfLife As String = ""

                If radOther.Checked Then
                    ' Cloud
                    Try
                        Dim currentMSL As String = mydata.GetMSLfromCloud(pn)
                        msl = NormalizeMSL_FromCloud(currentMSL)
                    Catch ex As Exception
                        MessageBox.Show(ex.Message.ToString())
                    End Try
                Else
                    ' WI system
                    Try
                        msl = GetMSLFromWI(pn.Trim(), ModVar.MFG_Origin.Trim(), devFlag)
                    Catch ex As Exception

                    End Try
                End If

                ' 5) InsertNewComponent (same signature currently used)
                Dim dsControlID As DataSet =
                    mydata.InsertNewComponent(
                        DEV:=devFlag,
                        NoOfPackages:=numOfSerial,
                        QtyPerPackage:=qty,
                        PO:=po,
                        UGPN:=pn,
                        MfgPN:=mfgPN,
                        Mfger:=mfger,
                        LotCode:=lotCode,
                        DateCode:=dateCode,
                        FirmWare:="",
                        User:=Datalayer.LoginName,
                        Loc:=loc,
                        ParentComponentID:="",
                        COO:=coo,
                        Tier:=tier,
                        Receipt_num:=receiptNum,
                        MSL:=msl.Trim(),
                        DESC:=desc,
                        Vendor:=vendor,
                        Area:=areaValue
                    )


                If dsControlID Is Nothing OrElse dsControlID.Tables.Count = 0 OrElse dsControlID.Tables(0).Rows.Count = 0 Then
                    ' keep quiet behavior - but safe guard
                    Continue For
                End If

                ' 6) For each generated ComponentID row
                For Each myRow As DataRow In dsControlID.Tables(0).Rows

                    Dim componentID As String = Convert.ToString(myRow("ComponentID"))
                    Dim qtyPerPack As String = Convert.ToString(myRow("QtyPerPackage"))
                    Dim myPN As String = Convert.ToString(myRow("UGPN")).Trim().ToUpperInvariant()
                    Dim myVendor As String = Convert.ToString(myRow("VENDOR"))

                    Dim esds As Integer = 0
                    If Not IsDBNull(myRow("ESDS")) Then
                        esds = If(CBool(myRow("ESDS")), 1, 0)
                    End If

                    Dim noneInspection As Integer = 0
                    If Not IsDBNull(myRow("None_InSpection")) Then
                        noneInspection = If(CBool(myRow("None_InSpection")), 1, 0)
                    End If

                    'Dim esds As Integer = Convert.ToInt32(myRow("ESDS"))
                    'Dim noneInspection As Integer = Convert.ToInt32(myRow("None_InSpection"))
                    Dim myTier As String = Convert.ToString(myRow("Tier"))

                    Dim cust As String = If(String.IsNullOrWhiteSpace(txtCustomer.Text), "", txtCustomer.Text.Trim().ToUpperInvariant())

                    ' Print component label for COPIES times (same loop)
                    For reptCnt As Integer = 0 To copies - 1

                        Dim seq As String = (reptCnt + 1).ToString() & "of" & copies.ToString()

                        ' If radpcb -> re-get MSL with myPN (same behavior)
                        If radpcb.Checked Then
                            Try
                                msl = GetMSLFromWI(myPN.Trim(), ModVar.MFG_Origin.Trim(), devFlag)
                            Catch ex As Exception
                                ' swallow as original
                            End Try
                        End If
                        TwoD = componentID & "P" & pn & "Q" & qtyPerPack.ToString()
                        ' Set fields
                        btComponent.SetNamedSubStringValue("UnigenPN", pn)
                        btComponent.SetNamedSubStringValue("ComponentID", componentID)
                        btComponent.SetNamedSubStringValue("Description", mfgPN)
                        btComponent.SetNamedSubStringValue("StorageLoc", loc)
                        btComponent.SetNamedSubStringValue("LotCode", lotCode)
                        btComponent.SetNamedSubStringValue("QtyPerPack", qtyPerPack)
                        btComponent.SetNamedSubStringValue("DateCode", dateCode)
                        btComponent.SetNamedSubStringValue("Customer", cust)
                        btComponent.SetNamedSubStringValue("SEQ", seq)
                        btComponent.SetNamedSubStringValue("MSL", msl)
                        btComponent.SetNamedSubStringValue("TIER", myTier)
                        btComponent.SetNamedSubStringValue("2D", TwoD)
                        ' HF
                        getInforHF_FromWI(pn.Trim(), mfgPN.Trim())
                        btComponent.SetNamedSubStringValue("HF", HF)

                        ' ESDS/Non-Insp
                        btComponent.SetNamedSubStringValue("ESDS", If(esds = 1, "ESDS", ""))
                        btComponent.SetNamedSubStringValue("None_InSpection", If(noneInspection = 1, "Non-Insp", ""))

                        ' AREA
                        If radSPL.Checked Then
                            btComponent.SetNamedSubStringValue("AREA", "SPL")
                        ElseIf radRTN.Checked Then
                            btComponent.SetNamedSubStringValue("AREA", "RTN")
                        ElseIf radRCV.Checked Then
                            btComponent.SetNamedSubStringValue("AREA", "")
                        Else
                            btComponent.SetNamedSubStringValue("AREA", "")
                        End If

                        btComponent.PrintOut()
                    Next

                    ' 7) Print stamps MSL opening box (same behavior)
                    If Len(msl) > 7 Then
                        btOpenBox1.SetNamedSubStringValue("MSL", msl)
                        btOpenBox1.PrintOut()
                    Else
                        ' Keep original condition as-is (even though logically redundant)
                        If msl.Trim <> "MSL 1" And (msl.Trim <> String.Empty Or msl.Trim <> "") And msl.Trim <> "None" Then
                            Try
                                shelfLife = GetLifeOpen(msl.Trim())
                            Catch ex As Exception
                                ' swallow
                            End Try

                            btOpenBox2.SetNamedSubStringValue("MSL", msl)
                            btOpenBox2.SetNamedSubStringValue("LIFE", shelfLife)
                            btOpenBox2.PrintOut()
                        End If
                    End If

                    ' 8) Print Broker stamp (same behavior)
                    Try
                        Dim brokerName As String = GetBrokerName(myVendor)
                        If brokerName <> "" Then
                            btBroker.SetNamedSubStringValue("BR", brokerName.Trim())
                            btBroker.PrintOut()
                        End If
                    Catch ex As Exception
                        ' swallow as original
                    End Try

                Next
            Next

        Catch ex As Exception
            MessageBox.Show(ex.Message.ToString())
        Finally
            ' Close & Release COM formats safely
            SafeCloseRelease(btComponent) : btComponent = Nothing
            SafeCloseRelease(btOpenBox1) : btOpenBox1 = Nothing
            SafeCloseRelease(btOpenBox2) : btOpenBox2 = Nothing
            SafeCloseRelease(btBroker) : btBroker = Nothing
        End Try
    End Sub

    '========================
    ' Helpers (same behavior)
    '========================

    Private Function NormalizeMSL_FromCloud(currentMSL As String) As String
        Dim msl As String = ""
        If String.IsNullOrWhiteSpace(currentMSL) Then Return msl

        Dim s As String = currentMSL.Trim()

        ' Same mapping logic
        If s.Length >= 2 AndAlso s.Substring(0, 2).ToUpperInvariant() = "2A" Then
            msl = "MSL 2a"
        ElseIf s.ToUpperInvariant().Contains("5A") Then
            msl = "MSL 5a"
        Else
            Dim firstChar As String = s.Substring(0, 1)
            Select Case firstChar
                Case "1" : msl = "MSL 1"
                Case "2" : msl = "MSL 2"
                Case "3" : msl = "MSL 3"
                Case "4" : msl = "MSL 4"
                Case "5" : msl = "MSL 5"
                Case "6" : msl = "MSL 6"
                Case Else
                    If s.ToUpperInvariant().Contains("MANDATORY") Then
                        msl = "MSL 6"
                    Else
                        msl = s
                    End If
            End Select
        End If

        Return msl
    End Function

    Private Function GetMSLFromWI(unigenPN As String, mfgOrigin As String, devFlag As Integer) As String
        Dim result As String = ""

        Using conn As New SqlConnection(Datalayer.GetConnection1().ConnectionString),
          cmd As New SqlCommand("spGetMSL_ComponentID1", conn)

            cmd.CommandType = CommandType.StoredProcedure
            cmd.Parameters.Add(New SqlParameter("@UnigenPN", unigenPN))
            cmd.Parameters.Add(New SqlParameter("@MfgPN", mfgOrigin))
            cmd.Parameters.Add(New SqlParameter("@DEV", devFlag))

            conn.Open()
            Dim dt As New DataTable()
            dt.Load(cmd.ExecuteReader())

            If dt.Rows.Count > 0 Then
                result = Convert.ToString(dt.Rows(0)("msllevel")).Trim()
            End If
        End Using

        Return result
    End Function

    Private Function GetLifeOpen(msl As String) As String
        Dim life As String = "'"

        Using conn As New SqlConnection(Datalayer.GetConnection1().ConnectionString),
          cmd As New SqlCommand("spGetMSL_lifeopen", conn)

            cmd.CommandType = CommandType.StoredProcedure
            cmd.Parameters.Add(New SqlParameter("@MSL", msl))

            conn.Open()
            Dim dt As New DataTable()
            dt.Load(cmd.ExecuteReader())

            If dt.Rows.Count > 0 Then
                life = Convert.ToString(dt.Rows(0)("LifeOpen")).Trim()
            End If
        End Using

        Return life
    End Function

    Private Function GetBrokerName(vendorName As String) As String
        Dim broker As String = ""

        Using conn As SqlConnection = Datalayer.GetConnection(),
          cmd As New SqlCommand("getBroker", conn)

            cmd.CommandType = CommandType.StoredProcedure
            cmd.Parameters.Add(New SqlParameter("@brobekname", vendorName.Trim()))

            conn.Open()
            Dim dt As New DataTable()
            dt.Load(cmd.ExecuteReader())

            If dt.Rows.Count > 0 Then
                broker = Convert.ToString(dt.Rows(0)("SupplierName")).Trim()
            End If
        End Using

        Return broker
    End Function

    Private Sub SafeCloseRelease(fmt As BarTender.Format)
        If fmt Is Nothing Then Exit Sub
        Try
            fmt.Close(BarTender.BtSaveOptions.btDoNotSaveChanges)
        Catch
            ' ignore
        End Try
        Try
            System.Runtime.InteropServices.Marshal.ReleaseComObject(fmt)
        Catch
            ' ignore
        End Try
    End Sub


    'Private Sub PrintLabel()
    '    Try
    '        If dsinfo.Tables(0).Rows.Count > 0 Then
    '            If dsinfo.HasChanges Then
    '                dsinfo.AcceptChanges()
    '            End If
    '            Dim I As Integer
    '            For I = 0 To dsinfo.Tables(0).Rows.Count - 1
    '                If Not dsinfo.Tables(0).Rows(I).IsNull("NUM_OF_COPIES") Then
    '                    If Not IsNumeric(dsinfo.Tables(0).Rows(I)("NUM_OF_COPIES")) Then
    '                        MessageBox.Show("NUM_OF_COPIES has to be a numeric integer!", "Error", MessageBoxButtons.OK, MessageBoxIcon.Stop)
    '                        Exit Sub
    '                    End If
    '                End If
    '            Next
    '            Dim dsControlID As DataSet
    '            Dim Path As String = Application.StartupPath & "\componentID.btw"
    '            BTFormat = btaPP.Formats.Open(Path)

    '            Dim Path1 As String = Application.StartupPath & "\openningbox1.btw"  ' PCB lever msl
    '            BTFormat1 = btaPP1.Formats.Open(Path1)  ' PCB lever msl
    '            Dim Path2 As String = Application.StartupPath & "\openningbox2.btw" ' > LV2 unigen partnumber
    '            BTFormat2 = btaPP2.Formats.Open(Path2) ' > LV2 unigen partnumber
    '            Dim Path3 As String = Application.StartupPath & "\Broker.btw" 'Print stamps broker 
    '            BTFormat3 = btaPP3.Formats.Open(Path3) 'Print stamps broker 

    '            Dim DEV As Integer = 0
    '            If chkDEV.Checked = True Then
    '                DEV = 1
    '            Else
    '                DEV = 0
    '            End If
    '            For I = 0 To dsinfo.Tables(0).Rows.Count - 1




    '                Dim Qty, COPIES As Integer
    '                Dim PO As String
    '                Dim PN, mfgPN, Mfger, LotCode, DateCode, Loc As String
    '                Dim NumOfSerial As Integer
    '                Dim Tier As String = ""
    '                Dim Receipt_num As String = ""
    '                Dim Desc As String = ""
    '                Dim Vendor As String = ""
    '                Dim MSL As String = ""
    '                Dim Shelflife As String = ""
    '                If dsinfo.Tables(0).Rows(I).IsNull("QUANTITY") Then
    '                    Qty = 0
    '                Else
    '                    Qty = dsinfo.Tables(0).Rows(I)("QUANTITY")
    '                End If
    '                'If dsinfo.Tables(0).Rows(I).IsNull("PO_NUMBER") Then
    '                '    PO = ""
    '                'Else
    '                PO = dsinfo.Tables(0).Rows(I)("PO_NUMBER")
    '                '  End If
    '                'If dsinfo.Tables(0).Rows(I).IsNull("UNIGEN_ITEM_CODE") Then
    '                '    PN = ""
    '                'Else
    '                PN = dsinfo.Tables(0).Rows(I)("UNIGEN_ITEM_CODE")
    '                '  End If
    '                If dsinfo.Tables(0).Rows(I).IsNull("MFG_PART_NUMBER") Then
    '                    mfgPN = ""
    '                Else
    '                    mfgPN = dsinfo.Tables(0).Rows(I)("MFG_PART_NUMBER")
    '                End If

    '                If dsinfo.Tables(0).Rows(I).IsNull("MANUFACTURER") Then
    '                    Mfger = ""
    '                Else
    '                    Mfger = dsinfo.Tables(0).Rows(I)("MANUFACTURER")
    '                End If
    '                If dsinfo.Tables(0).Rows(I).IsNull("MFR_LOT_CODE") Then
    '                    LotCode = ""
    '                Else
    '                    LotCode = dsinfo.Tables(0).Rows(I)("MFR_LOT_CODE")
    '                End If
    '                If dsinfo.Tables(0).Rows(I).IsNull("MFR_DATE_CODE") Then
    '                    DateCode = ""
    '                Else
    '                    DateCode = dsinfo.Tables(0).Rows(I)("MFR_DATE_CODE")
    '                End If
    '                If dsinfo.Tables(0).Rows(I).IsNull("UG_LOCATOR") Then
    '                    Loc = ""
    '                Else
    '                    Loc = dsinfo.Tables(0).Rows(I)("UG_LOCATOR")
    '                End If
    '                If dsinfo.Tables(0).Rows(I).IsNull("NUM_OF_COPIES") Then
    '                    COPIES = 0
    '                Else
    '                    COPIES = CType(dsinfo.Tables(0).Rows(I)("NUM_OF_COPIES"), Integer)
    '                    If COPIES < 0 Then
    '                        COPIES = 0
    '                    End If
    '                End If
    '                If dsinfo.Tables(0).Rows(I).IsNull("NUM_OF_SERIAL_LBL") Then
    '                    NumOfSerial = 1
    '                ElseIf dsinfo.Tables(0).Rows(I)("NUM_OF_SERIAL_LBL") = 0 Then
    '                    NumOfSerial = 1
    '                Else
    '                    NumOfSerial = CType(dsinfo.Tables(0).Rows(I)("NUM_OF_SERIAL_LBL"), Integer)
    '                End If
    '                If dsinfo.Tables(0).Rows(I).IsNull("TIER") Then
    '                    Tier = ""
    '                Else
    '                    Tier = dsinfo.Tables(0).Rows(I)("TIER")
    '                End If
    '                If dsinfo.Tables(0).Rows(I).IsNull("Receipt_num") Then
    '                    Receipt_num = ""
    '                Else
    '                    Receipt_num = dsinfo.Tables(0).Rows(I)("Receipt_num")
    '                End If
    '                Desc = IIf(dsinfo.Tables(0).Rows(I).IsNull("description"), "", dsinfo.Tables(0).Rows(I)("description"))
    '                Vendor = IIf(dsinfo.Tables(0).Rows(I).IsNull("VENDOR_NAME"), "", dsinfo.Tables(0).Rows(I)("VENDOR_NAME"))
    '                '---jerry add MSL ----
    '                If radOther.Checked = True Then
    '                    Dim MYCurrentMSL As String = ""
    '                    Try
    '                        MYCurrentMSL = mydata.GetMSLfromCloud(PN)
    '                    Catch ex As Exception
    '                        MessageBox.Show(ex.Message.ToString)
    '                    End Try
    '                    If MYCurrentMSL.Length > 0 Then
    '                        Select Case MYCurrentMSL.Trim.Substring(0, 2).ToUpper()
    '                            Case "2A"
    '                                MSL = "MSL 2a"
    '                            Case MYCurrentMSL.Trim.Contains("5A")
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

    '                Else 'WI system checked -10/5/2022
    '                    Try
    '                        Dim status As String = ""
    '                        connection = New SqlConnection(Datalayer.GetConnection1().ConnectionString)
    '                        cmd = New SqlCommand("spGetMSL_ComponentID1", connection)
    '                        cmd.CommandType = System.Data.CommandType.StoredProcedure
    '                        connection.Open()
    '                        cmd.Parameters.Add(New SqlParameter("@UnigenPN", PN.Trim()))
    '                        cmd.Parameters.Add(New SqlParameter("@MfgPN", ModVar.MFG_Origin.Trim()))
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
    '                            MSL = ""
    '                        End If
    '                    Catch ex As Exception
    '                    End Try
    '                End If
    '                ' ENd jerry add
    '                'If radDEV.Checked = True Then

    '                '    dsControlID = mydata.InsertNewComponent(NumOfSerial, Qty, PO, PN, ModVar.MFG_Origin, Mfger, LotCode, DateCode, "", Datalayer.LoginName, Loc, "", "", Tier, Receipt_num, MSL.Trim, Desc, Vendor)
    '                'Else

    '                '    dsControlID = mydata.InsertNewComponent(NumOfSerial, Qty, PO, PN, mfgPN, Mfger, LotCode, DateCode, "", Datalayer.LoginName, Loc, "", "", Tier, Receipt_num, MSL.Trim, Desc, Vendor)
    '                'End If

    '                dsControlID = mydata.InsertNewComponent(DEV, NumOfSerial, Qty, PO, PN, mfgPN, Mfger, LotCode, DateCode, "", Datalayer.LoginName, Loc, "", "", Tier, Receipt_num, MSL.Trim, Desc, Vendor)
    '                Dim ReptCnt As Integer
    '                BTFormat = btaPP.Formats.Open(Path)
    '                Dim MyRow As DataRow
    '                Dim myVendor As String = ""
    '                For Each MyRow In dsControlID.Tables(0).Rows
    '                    For ReptCnt = 0 To COPIES - 1

    '                        Dim SEQ As String
    '                        Dim ComponentID As String
    '                        ' Dim QtyPerPack As String
    '                        Dim myLotCode As String
    '                        Dim myLoc As String
    '                        Dim myPN As String
    '                        Dim myMfgPN As String
    '                        ''Dim MSL As String = ""
    '                        Dim myDateCode As String
    '                        Dim Cust As String
    '                        Dim QtyPerPack As String
    '                        Dim myTier As String
    '                        Dim ESDS As Integer = 0
    '                        Dim None_InSpection As Integer = 0
    '                        'Dim myVendor As String
    '                        ComponentID = MyRow.Item("ComponentID")
    '                        QtyPerPack = MyRow.Item("QtyPerPackage")
    '                        myPN = MyRow.Item("UGPN").ToString.Trim.ToUpper
    '                        myLotCode = MyRow.Item("LotCode")
    '                        myLoc = MyRow.Item("StorageLoc")
    '                        myMfgPN = MyRow.Item("MfgPN")
    '                        myDateCode = MyRow.Item("DateCode")
    '                        myTier = MyRow.Item("Tier")
    '                        myVendor = MyRow.Item("VENDOR")
    '                        ESDS = Convert.ToInt32(MyRow.Item("ESDS"))
    '                        None_InSpection = Convert.ToInt32(MyRow.Item("None_InSpection"))
    '                        If txtCustomer.Text.Trim.ToUpper = "" Then
    '                            Cust = ""
    '                        Else
    '                            Cust = txtCustomer.Text.Trim.ToUpper
    '                        End If
    '                        SEQ = (ReptCnt + 1).ToString & "of" & COPIES.ToString
    '                        BTFormat.SetNamedSubStringValue("UnigenPN", PN)
    '                        BTFormat.SetNamedSubStringValue("ComponentID", ComponentID)


    '                        'If radDEV.Checked = True Then
    '                        '    BTFormat.SetNamedSubStringValue("Description", ModVar.MFG_Origin)
    '                        'Else
    '                        '    BTFormat.SetNamedSubStringValue("Description", mfgPN)
    '                        'End If


    '                        BTFormat.SetNamedSubStringValue("Description", mfgPN)
    '                        BTFormat.SetNamedSubStringValue("StorageLoc", Loc)
    '                        BTFormat.SetNamedSubStringValue("LotCode", LotCode)
    '                        BTFormat.SetNamedSubStringValue("QtyPerPack", QtyPerPack)
    '                        BTFormat.SetNamedSubStringValue("DateCode", DateCode)
    '                        BTFormat.SetNamedSubStringValue("Customer", Cust)
    '                        BTFormat.SetNamedSubStringValue("SEQ", SEQ)
    '                        If radpcb.Checked = True Then
    '                            ''Jerry Add new MSL
    '                            Try
    '                                Dim status As String = ""
    '                                connection = New SqlConnection(Datalayer.GetConnection1().ConnectionString)
    '                                cmd = New SqlCommand("spGetMSL_ComponentID1", connection)
    '                                cmd.CommandType = System.Data.CommandType.StoredProcedure
    '                                connection.Open()
    '                                cmd.Parameters.Add(New SqlParameter("@UnigenPN", myPN.Trim()))
    '                                cmd.Parameters.Add(New SqlParameter("@MfgPN", ModVar.MFG_Origin.Trim()))
    '                                If chkDEV.Checked = True Then
    '                                    cmd.Parameters.Add(New SqlParameter("@DEV", 1))
    '                                Else
    '                                    cmd.Parameters.Add(New SqlParameter("@DEV", 0))
    '                                End If
    '                                Dim dt_ As DataTable = New DataTable()
    '                                dt_.Load(cmd.ExecuteReader())
    '                                connection.Dispose()
    '                                connection.Close()
    '                                If dt_.Rows.Count > 0 Then
    '                                    MSL = dt_.Rows(0)("msllevel").ToString().Trim()
    '                                Else
    '                                    MSL = ""
    '                                End If
    '                            Catch ex As Exception
    '                            End Try
    '                            'end jerry add get MSL
    '                        End If
    '                        BTFormat.SetNamedSubStringValue("MSL", MSL)
    '                        BTFormat.SetNamedSubStringValue("TIER", myTier)
    '                        getInforHF_FromWI(PN.Trim(), mfgPN.Trim())
    '                        BTFormat.SetNamedSubStringValue("HF", HF)
    '                        'Check ESDS
    '                        If ESDS = 1 Then
    '                            BTFormat.SetNamedSubStringValue("ESDS", "ESDS")
    '                        Else
    '                            BTFormat.SetNamedSubStringValue("ESDS", "")
    '                        End If
    '                        If None_InSpection = 1 Then
    '                            BTFormat.SetNamedSubStringValue("None_InSpection", "Non-Insp")
    '                        Else
    '                            BTFormat.SetNamedSubStringValue("None_InSpection", "")
    '                        End If




    '                        If radSPL.Checked = True Then
    '                            BTFormat.SetNamedSubStringValue("AREA", "SPL")
    '                        ElseIf radRTN.Checked = True Then
    '                            BTFormat.SetNamedSubStringValue("AREA", "RTN")
    '                        ElseIf radRCV.Checked = True Then
    '                            BTFormat.SetNamedSubStringValue("AREA", "")
    '                        Else
    '                            BTFormat.SetNamedSubStringValue("AREA", "")
    '                        End If
    '                        BTFormat.PrintOut()



    '                    Next 'for 1

    '                    'Print stamps MSL >2 opening box

    '                    If Len(MSL) > 7 Then ' PCB lever msl

    '                        BTFormat1.SetNamedSubStringValue("MSL", MSL)   ''get lifeopen
    '                        BTFormat1.PrintOut()
    '                    Else ' > LV2 unigen partnumber
    '                        If MSL.Trim <> "MSL 1" And (MSL.Trim <> String.Empty Or MSL.Trim <> "") And MSL.Trim <> "None" Then

    '                            Try
    '                                connection = New SqlConnection(Datalayer.GetConnection1().ConnectionString)
    '                                cmd = New SqlCommand("spGetMSL_lifeopen", connection)
    '                                cmd.CommandType = System.Data.CommandType.StoredProcedure
    '                                connection.Open()
    '                                cmd.Parameters.Add(New SqlParameter("@MSL", MSL.Trim))
    '                                Dim dt_open As DataTable = New DataTable()
    '                                dt_open.Load(cmd.ExecuteReader())
    '                                connection.Dispose()
    '                                connection.Close()
    '                                If dt_open.Rows.Count > 0 Then
    '                                    Shelflife = dt_open.Rows(0)("LifeOpen").ToString().Trim()
    '                                Else
    '                                    Shelflife = "'"
    '                                End If
    '                            Catch ex As Exception
    '                            End Try
    '                            'end
    '                            BTFormat2.SetNamedSubStringValue("MSL", MSL)
    '                            BTFormat2.SetNamedSubStringValue("LIFE", Shelflife)
    '                            BTFormat2.PrintOut()

    '                        End If
    '                    End If
    '                    'end

    '                    'Print stamps broker 
    '                    Try
    '                        connection = Datalayer.GetConnection()
    '                        cmd = New SqlCommand("getBroker", connection)
    '                        cmd.CommandType = System.Data.CommandType.StoredProcedure
    '                        connection.Open()
    '                        cmd.Parameters.Add(New SqlParameter("@brobekname", myVendor.Trim))
    '                        Dim dt_broker As DataTable = New DataTable()
    '                        dt_broker.Load(cmd.ExecuteReader())
    '                        connection.Dispose()
    '                        connection.Close()

    '                        If dt_broker.Rows.Count > 0 Then
    '                            BTFormat3 = btaPP.Formats.Open(Path3)
    '                            BTFormat3.SetNamedSubStringValue("BR", dt_broker.Rows(0)("SupplierName").ToString().Trim())
    '                            BTFormat3.PrintOut()
    '                        Else
    '                            ' Do nothing
    '                        End If

    '                    Catch ex As Exception

    '                    End Try
    '                    'end
    '                Next 'for 2
    '            Next 'for 3
    '            BTFormat.Close(BarTender.BtSaveOptions.btDoNotSaveChanges)
    '            System.Runtime.InteropServices.Marshal.ReleaseComObject(BTFormat)
    '            BTFormat = Nothing
    '            BTFormat1.Close(BarTender.BtSaveOptions.btDoNotSaveChanges)
    '            System.Runtime.InteropServices.Marshal.ReleaseComObject(BTFormat1)
    '            BTFormat1 = Nothing
    '            BTFormat2.Close(BarTender.BtSaveOptions.btDoNotSaveChanges)
    '            System.Runtime.InteropServices.Marshal.ReleaseComObject(BTFormat2)
    '            BTFormat2 = Nothing
    '            BTFormat3.Close(BarTender.BtSaveOptions.btDoNotSaveChanges)
    '            System.Runtime.InteropServices.Marshal.ReleaseComObject(BTFormat3)
    '            BTFormat3 = Nothing
    '            'Kill all bartender
    '            'Dim runingProcess As Process() = Process.GetProcesses()
    '            'For j As Integer = 0 To runingProcess.Length - 1
    '            '    If runingProcess(j).ProcessName = "bartend" Then
    '            '        runingProcess(j).Kill()
    '            '    End If
    '            'Next
    '            ' Receipt()
    '        Else
    '            AddWrr("Nothing to Print")
    '            Exit Sub
    '        End If
    '    Catch ex As Exception
    '        MessageBox.Show(ex.Message.ToString)
    '        '' AddWrr("Nothing to Print")
    '    End Try




    'End Sub

    Dim HF As String = ""
    Private Sub getInforHF_FromWI(ByVal PN As String, ByVal MfgPN As String)
        ' Check HF
        HF = ""

        Try
            Dim connStr As String = Datalayer.GetConnection1().ConnectionString
            Using conn As New SqlConnection(connStr),
              cmd As New SqlCommand("spGetMSL_ComponentID1", conn)
                cmd.CommandType = CommandType.StoredProcedure
                cmd.Parameters.Add("@UnigenPN", SqlDbType.VarChar).Value = If(PN, String.Empty).Trim()
                cmd.Parameters.Add("@MfgPN", SqlDbType.VarChar).Value = If(MfgPN, String.Empty).Trim()
                cmd.Parameters.Add("@DEV", SqlDbType.Int).Value = If(chkDEV.Checked, 1, 0)
                conn.Open()
                Using rdr As SqlDataReader = cmd.ExecuteReader(CommandBehavior.SingleRow)
                    If rdr.Read() Then
                        Dim hfOrdinal As Integer = rdr.GetOrdinal("hf")
                        Dim hfVal As String = If(rdr.IsDBNull(hfOrdinal), "", Convert.ToString(rdr.GetValue(hfOrdinal)).Trim())

                        If hfVal = "1" Then
                            HF = "HF"
                        Else
                            HF = ""
                        End If
                    Else
                        HF = ""
                    End If
                End Using
            End Using

        Catch ex As Exception
            HF = ""
        End Try
    End Sub



    Private Sub frmPull2Print_Load(ByVal sender As System.Object, ByVal e As System.EventArgs) Handles MyBase.Load
        Try
            dsinfo = mydata.dsGetFromOracle("", "")
            DGV.DataSource = dsinfo.Tables(0)
            txtRecipt.Text = ""
            txtRecipt.Focus()
            radpcb.Checked = True
            radRCV.Checked = True
            'radNotDev.Checked=true
            chkDEV.Checked = False

        Catch ex As Exception
            MessageBox.Show(ex.Message)
            AddWrr(ex.Message)
        End Try
    End Sub

    Private Sub AddWrr(ByVal err As String)
        txtError.Text = txtError.Text
    End Sub

    Private Sub txtRecipt_KeyPress(ByVal sender As Object, ByVal e As System.Windows.Forms.KeyPressEventArgs) Handles txtRecipt.KeyPress
        If (Asc(e.KeyChar)) = Keys.Enter Then
            Receipt()
        End If
    End Sub


    Protected Overrides Function ProcessCmdKey(ByRef msg As System.Windows.Forms.Message, ByVal keyData As System.Windows.Forms.Keys) As Boolean
        Select Case msg.WParam.ToInt32()
            Case CInt(Keys.F2)
                'Save()

                Return True
            Case CInt(Keys.F4)
                PrintLabel()
                Return True

            Case CInt(Keys.F6)

                '  btnNextBoard.Focus()
                ' MessageBox.Show("Pressed " & Keys.F6)
                'SendKeys.Send("{Enter}")

                Return True
            Case CInt(Keys.F8)
                Return True
            Case CInt(Keys.Escape)
                Me.Close()
                Return True
        End Select
        Return MyBase.ProcessCmdKey(msg, keyData)
    End Function 'ProcessCmdKey 

    'Private Sub DGV_CellValueChanged(ByVal sender As Object, ByVal e As System.Windows.Forms.DataGridViewCellEventArgs) Handles DGV.CellValueChanged
    '    Try
    '        Dim Num As Integer
    '        Num = Integer.Parse(DGV.Rows(e.RowIndex).Cells(e.ColumnIndex).Value)
    '    Catch ex As Exception
    '        txtError.Text = ex.Message
    '    End Try
    'End Sub

    Private Sub dataGridView1_CellValidating(ByVal sender As Object, ByVal e As DataGridViewCellValidatingEventArgs) Handles DGV.CellValidating
        Try
            Me.DGV.Rows(e.RowIndex).ErrorText = ""
            Dim newInteger As Integer

            ' Don't try to validate the 'new row' until finished 
            ' editing since there
            ' is not any point in validating its initial value.

            If DGV.Rows(e.RowIndex).IsNewRow Then Return

            If e.ColumnIndex = 10 Or e.ColumnIndex = 11 Or e.ColumnIndex = 8 Then
                If Not Integer.TryParse(e.FormattedValue.ToString(), newInteger) OrElse newInteger < 0 Then


                    Me.DGV.Rows(e.RowIndex).ErrorText = "the value must be a non-negative integer"
                    txtError.Text = "the value must be a non-negative integer"
                    txtError.ForeColor = Color.Red
                    e.Cancel = True
                Else
                    txtError.Text = ""
                    txtError.ForeColor = Color.Empty
                End If
            End If
        Catch ex As Exception
            txtError.Text = ex.Message
        End Try

    End Sub

End Class