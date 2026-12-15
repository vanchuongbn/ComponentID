Imports System.Data.SqlClient
Public Class frmDeleteWO_ComponentTriniti

    Dim connection As SqlConnection
    Dim cmd As SqlCommand
    Public Sub ShowComponentID()
        Try
            connection = Datalayer.GetConnection()
            cmd = New SqlCommand("p_GetInforComponetID_WO_TRINITY", connection)
            cmd.CommandType = System.Data.CommandType.StoredProcedure
            connection.Open()
            cmd.Parameters.Add(New SqlParameter("@ComponentID", txtComponentID.Text.Trim()))
            cmd.Parameters.Add(New SqlParameter("@WO", txtWO.Text.Trim()))
            Using adap As SqlDataAdapter = New SqlDataAdapter(cmd)
                Dim dt As DataTable = New DataTable()
                adap.Fill(dt)
                DataGridView2.DataSource = dt


                'If dt.Rows.Count > 0 Then
                '    controlID_WH.Text = dt.Rows(0)("ControllID").ToString().Trim()
                '    Try 'get controlID from tblControlID_Origin
                '        connection = Datalayer.GetConnection()
                '        cmd = New SqlCommand("p_GetControlID", connection)
                '        cmd.CommandType = System.Data.CommandType.StoredProcedure
                '        connection.Open()
                '        cmd.Parameters.Add(New SqlParameter("@ComponentID", txtComponentID.Text.Trim()))
                '        Dim dt_ As DataTable = New DataTable()
                '        dt_.Load(cmd.ExecuteReader())
                '        connection.Dispose()
                '        connection.Close()

                '        If dt_.Rows.Count > 0 Then
                '            controlID.Text = dt_.Rows(0)("ControllID").ToString().Trim()
                '        Else
                '            controlID.Text = ""
                '        End If

                '    Catch ex As Exception

                '    End Try
                'Else
                '    controlID_WH.Text = ""
                'End If


            End Using
            connection.Dispose()
            connection.Close()
        Catch __unusedException1__ As Exception
        End Try
    End Sub
    Private Sub tbnSearch_Click(ByVal sender As System.Object, ByVal e As System.EventArgs) Handles tbnSearch.Click
        If txtComponentID.Text = "" Or txtComponentID.Text = String.Empty Or txtWO.Text = "" Or txtWO.Text = String.Empty Then
            MessageBox.Show("Nhap ComponentID,wo vao va tim kiem")
        Else
            Me.ShowComponentID()
        End If
    End Sub
    Dim [WOComPID] As Integer
    Dim [WO] As String = ""
    Dim [ComponentID] As String = ""
    Dim [Qty] As Integer
    Dim [Date] As Date
    Dim [Optr] As String = ""
    Dim [EnableBOMCheck] As String = ""
    Dim [Users] As String = ""
    Private Sub DataGridView2_CellClick(ByVal sender As System.Object, ByVal e As System.Windows.Forms.DataGridViewCellEventArgs) Handles DataGridView2.CellClick
        If DataGridView2.RowCount > 0 Then
            If DataGridView2.CurrentCell Is Nothing Then Return
            If DataGridView2.CurrentCell.RowIndex < DataGridView2.RowCount Then
                Dim hang As Integer = DataGridView2.CurrentCell.RowIndex
                Dim ma As String = DataGridView2.Rows(hang).Cells(0).Value.ToString()
                Dim [select] As String = "select * from WO_ComponentID WHERE WOComPID=N'" & ma & "'"
                Dim ds As DataSet = Datalayer.getDataset([select])
                txtWO.Text = ds.Tables(0).Rows(0)("WO").ToString()
                txtComponentID.Text = ds.Tables(0).Rows(0)("ComponentID").ToString()
                controlID.Text = ds.Tables(0).Rows(0)("WOComPID").ToString()
                '------------------
                [WOComPID] = ds.Tables(0).Rows(0)("WOComPID").ToString()
                [WO] = ds.Tables(0).Rows(0)("WO").ToString()
                [ComponentID] = ds.Tables(0).Rows(0)("ComponentID").ToString()
                [Qty] = ds.Tables(0).Rows(0)("Qty").ToString()
                [Date] = ds.Tables(0).Rows(0)("Date").ToString()
                [Optr] = ds.Tables(0).Rows(0)("Optr").ToString()
                [EnableBOMCheck] = ds.Tables(0).Rows(0)("EnableBOMCheck").ToString()
                [Users] = lblUser.Text
            End If
        End If
    End Sub
    Public Sub hienthi()
        Try
            connection = Datalayer.GetConnection()
            cmd = New SqlCommand("p_Show_Hist_delete_Comp_Wo", connection)
            cmd.CommandType = System.Data.CommandType.StoredProcedure
            connection.Open()
            Using adap As SqlDataAdapter = New SqlDataAdapter(cmd)
                Dim dt As DataTable = New DataTable()
                adap.Fill(dt)
                dgvHistory.DataSource = dt
                lbltotal.Text = "Tổng số: " & dt.Rows.Count.ToString()
            End Using
            connection.Dispose()
            connection.Close()
        Catch __unusedException1__ As Exception
        End Try
    End Sub
    Private Sub btnDelete_Click(ByVal sender As System.Object, ByVal e As System.EventArgs) Handles btnDelete.Click
        If txtComponentID.Text = String.Empty Or controlID.Text = String.Empty Or txtWO.Text = String.Empty Then
            MessageBox.Show("Hãy nhập ComponentID, WO !", "Error Msg!")
            txtComponentID.[Select]()
            Return
        Else
            Try
                Dim result As DialogResult = MessageBox.Show("Confirm Delete?", _
                                             "DeleteComponetID", _
                                             MessageBoxButtons.YesNo)
                If (result = DialogResult.Yes) Then


                    Try
                        'Insert into history component wo
                        connection = Datalayer.GetConnection()
                        cmd = New SqlCommand("p_InsertHistory_Comp_WO", connection)
                        cmd.CommandType = System.Data.CommandType.StoredProcedure
                        connection.Open()
                        cmd.Parameters.Add(New SqlParameter("@WOComPID", [WOComPID]))
                        cmd.Parameters.Add(New SqlParameter("@WO", [WO]))
                        cmd.Parameters.Add(New SqlParameter("@ComponentID", [ComponentID]))
                        cmd.Parameters.Add(New SqlParameter("@Qty", [Qty]))
                        cmd.Parameters.Add(New SqlParameter("@Date", Convert.ToDateTime([Date])))
                        cmd.Parameters.Add(New SqlParameter("@Optr", [Optr]))
                        cmd.Parameters.Add(New SqlParameter("@EnableBOMCheck", [EnableBOMCheck]))
                        cmd.Parameters.Add(New SqlParameter("@Users", [Users]))
                        cmd.ExecuteNonQuery()
                        connection.Dispose()
                        connection.Close()
                        hienthi()

                        'Delete from  tblcomponent wo
                        connection = Datalayer.GetConnection()
                        cmd = New SqlCommand("p_DeleteComponentIDWO_TRINITY", connection)
                        cmd.CommandType = System.Data.CommandType.StoredProcedure
                        connection.Open()
                        cmd.Parameters.Add(New SqlParameter("@ComponentID", txtComponentID.Text.ToString().Trim()))
                        cmd.Parameters.Add(New SqlParameter("@WO", txtWO.Text.ToString().Trim()))
                        cmd.Parameters.Add(New SqlParameter("@WOComPID", controlID.Text.ToString().Trim()))
                        cmd.ExecuteNonQuery()
                        connection.Dispose()
                        connection.Close()
                        Me.ShowComponentID()
                    Catch ex As Exception
                        MessageBox.Show(ex.Message)
                    End Try
                   
                Else
                    'Nothing
                End If
            Catch ex As Exception
                MessageBox.Show(ex.Message)
            End Try
        End If
    End Sub

    Private Sub frmDeleteWO_ComponentTriniti_Load(ByVal sender As System.Object, ByVal e As System.EventArgs) Handles MyBase.Load
        lblUser.Text = Datalayer.LoginName
    End Sub
End Class