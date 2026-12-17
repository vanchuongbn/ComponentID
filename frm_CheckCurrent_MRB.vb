Imports System.Data.SqlClient

Public Class frm_CheckCurrent_MRB

    Private Sub frm_CheckCurrent_MRB_Load(sender As Object, e As EventArgs) Handles MyBase.Load

    End Sub

    Private Sub btn_Search_Click(sender As Object, e As EventArgs) Handles btn_Search.Click
        Dim str_Query As String = "
            SELECT b.ComponentID, a.UGPN, a.MfgPN, a.Mfger, a.PO, a.LotCode, a.DateCode, a.UserName,
                a.DateRevc, a.StorageLoc, a.ParentComponentID, a.DateExpire, a.OriginQty AS Remain_Qty,
                a.MSL, a.Description, a.VENDOR, a.CreatedDate
            FROM dbo.ComponentIDController_WH AS a
            LEFT JOIN dbo.ComponentID_tbl_WH AS b ON a.ControlID = b.ControllID
            WHERE a.MRB = 1 AND a.OriginQty > 0"
        ' Keep MRB controller rows visible even if their ComponentID mapping is missing.
        If txt_ugpn.Text.Trim() <> "" Then str_Query &= " AND a.UGPN = @UGPN"
        If txt_ComponentID.Text.Trim() <> "" Then str_Query &= " AND b.ComponentID = @ComponentID"

        Try
            Using conn As SqlConnection = Datalayer.GetConnection()
                conn.Open()
                Using cmd As New SqlCommand(str_Query, conn)
                    cmd.Parameters.Add("@UGPN", SqlDbType.NVarChar).Value = txt_ugpn.Text.Trim()
                    cmd.Parameters.Add("@ComponentID", SqlDbType.NVarChar).Value = txt_ComponentID.Text.Trim()
                    Using adap As New SqlDataAdapter(cmd)
                        Dim dt As New DataTable()
                        adap.Fill(dt)
                        DataGridView1.DataSource = dt
                        DataGridView1.Columns("ComponentID").Width = 160
                        lbl_Total.Text = dt.Rows.Count.ToString()
                    End Using
                End Using
            End Using
        Catch ex As Exception
            DataGridView1.DataSource = Nothing
            lbl_Total.Text = "0"
            MessageBox.Show(ex.ToString())
        End Try

    End Sub
End Class