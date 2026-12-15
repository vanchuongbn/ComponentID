/*
    CONTROLLED DATA REPAIR
    Preconditions:
      1) Apply 20261215_ComponentID_DateExpire_Hardening.sql first.
      2) Run the read-only Preview script and confirm exactly 31 / 51 / 18 rows.
      3) This script only changes the 100 explicitly identified active-stock rows
         whose current date pair still matches the bad values observed on 2026-12-15.
      4) All changes are written to ComponentID_DateExpire_Log in the same transaction.
*/
USE [UnigenTrax];
GO
SET NOCOUNT ON;
SET XACT_ABORT ON;
GO

DECLARE @Actor NVARCHAR(100)=LEFT(SUSER_SNAME(),100);
DECLARE @RowsExpected INT=100;
DECLARE @RowsUpdated INT=0;

BEGIN TRY
    BEGIN TRANSACTION;

    IF OBJECT_ID('tempdb..#RepairTargets') IS NOT NULL DROP TABLE #RepairTargets;

    SELECT
        c.ControlID,
        w.ComponentID,
        c.UGPN,
        c.MfgPN,
        c.DateCode,
        c.OriginQty,
        c.Ex_DateCode AS Old_ExDate,
        c.DateExpire AS Old_Expire,
        c.MSL AS Old_MSL,
        CASE
            WHEN c.UGPN=N'PURET-12-0017-00' AND c.DateCode=N'2435'
                THEN d.ExDate
            WHEN c.UGPN=N'LUC-P21-KA3100-00' AND c.DateCode=N'2549'
                THEN d.ExDate
            WHEN c.UGPN=N'LUC-P21-KA3100-00' AND c.DateCode=N'2548'
                THEN h.New_ExDate
        END AS New_ExDate,
        CASE
            WHEN c.UGPN=N'PURET-12-0017-00' AND c.DateCode=N'2435'
                THEN DATEADD(DAY,p.ShelfLife,d.ExDate)
            WHEN c.UGPN=N'LUC-P21-KA3100-00' AND c.DateCode=N'2549'
                THEN DATEADD(DAY,p.ShelfLife,d.ExDate)
            WHEN c.UGPN=N'LUC-P21-KA3100-00' AND c.DateCode=N'2548'
                THEN h.New_Expire
        END AS New_Expire,
        CASE
            WHEN c.DateCode=N'2548'
                THEN N'Restore date values from previously logged customer-approved adjustment; remove later unlogged overwrite.'
            ELSE N'Restore DateCode ISO-week date and WI ShelfLife after invalid manual date override.'
        END AS RepairReason
    INTO #RepairTargets
    FROM dbo.ComponentIDController_WH c WITH (UPDLOCK,HOLDLOCK)
    LEFT JOIN dbo.ComponentID_tbl_WH w ON w.ControllID=c.ControlID
    CROSS APPLY (SELECT dbo.fn_ComponentID_ParseDateCode(c.DateCode) AS ExDate) d
    OUTER APPLY
    (
        SELECT TOP (1) TRY_CONVERT(INT,shelflife) AS ShelfLife
        FROM [172.16.1.26\UGHNSQL1].[WI].[dbo].[TblPNDetail]
        WHERE LTRIM(RTRIM(UnigenPN))=LTRIM(RTRIM(c.UGPN))
          AND LTRIM(RTRIM(MfgPN))=LTRIM(RTRIM(c.MfgPN))
        ORDER BY DateLog DESC
    ) p
    OUTER APPLY
    (
        SELECT TOP (1) New_ExDate,New_Expire
        FROM dbo.ComponentID_DateExpire_Log
        WHERE ControlID=TRY_CONVERT(INT,c.ControlID)
          AND Reason=N'as per customer request'
        ORDER BY UpdateTime DESC,LogID DESC
    ) h
    WHERE ISNULL(c.OriginQty,0)>0
      AND
      (
        (c.UGPN=N'PURET-12-0017-00' AND c.MfgPN=N'RC0402FR-071KL'
         AND c.DateCode=N'2435' AND c.Ex_DateCode='20261106' AND c.DateExpire='20261106')
        OR
        (c.UGPN=N'LUC-P21-KA3100-00' AND c.MfgPN=N'69-11-48667-PAD30G'
         AND c.DateCode=N'2549' AND c.Ex_DateCode='20301208' AND c.DateExpire='20301208')
        OR
        (c.UGPN=N'LUC-P21-KA3100-00' AND c.MfgPN=N'69-11-48667-PAD30G'
         AND c.DateCode=N'2548' AND c.Ex_DateCode='20301124' AND c.DateExpire='20301124')
      );

    IF (SELECT COUNT(*) FROM #RepairTargets)<>@RowsExpected
        THROW 51040, N'Số dòng mục tiêu không còn đúng 100. Đã rollback; chạy lại Preview và gửi kết quả để rà soát.',1;

    IF (SELECT COUNT(*) FROM #RepairTargets WHERE UGPN=N'PURET-12-0017-00' AND DateCode=N'2435')<>31
        THROW 51041, N'Nhóm PURET DateCode 2435 không còn đúng 31 dòng. Đã rollback.',1;

    IF (SELECT COUNT(*) FROM #RepairTargets WHERE UGPN=N'LUC-P21-KA3100-00' AND DateCode=N'2549')<>51
        THROW 51042, N'Nhóm LUC DateCode 2549 không còn đúng 51 dòng. Đã rollback.',1;

    IF (SELECT COUNT(*) FROM #RepairTargets WHERE UGPN=N'LUC-P21-KA3100-00' AND DateCode=N'2548')<>18
        THROW 51043, N'Nhóm LUC DateCode 2548 không còn đúng 18 dòng. Đã rollback.',1;

    IF EXISTS
    (
        SELECT 1 FROM #RepairTargets
        WHERE New_ExDate IS NULL OR New_Expire IS NULL OR New_Expire<New_ExDate
           OR TRY_CONVERT(INT,ControlID) IS NULL
    )
        THROW 51044, N'Có ngày đề xuất không hợp lệ hoặc ControlID không tương thích Audit. Đã rollback.',1;

    IF EXISTS
    (
        SELECT 1 FROM #RepairTargets
        WHERE DateCode IN (N'2435',N'2549') AND
              ((DateCode=N'2435' AND ISNULL(ShelfLife,-1)<>720) OR (DateCode=N'2549' AND ISNULL(ShelfLife,-1)<>360))
    )
        THROW 51045, N'ShelfLife hiện tại trên WI không khớp giá trị đã xác minh. Đã rollback.',1;

    IF EXISTS
    (
        SELECT 1 FROM #RepairTargets
        WHERE DateCode=N'2548'
          AND (New_ExDate<>dbo.fn_ComponentID_ParseDateCode(DateCode)
               OR New_Expire<>DATEADD(DAY,360,dbo.fn_ComponentID_ParseDateCode(DateCode)))
    )
        THROW 51046, N'Lịch sử customer-approved của DateCode 2548 không khớp DateCode/ShelfLife hiện tại. Đã rollback.',1;

    INSERT INTO dbo.ComponentID_DateExpire_Log
    (
        ControlID,ComponentID,UGPN,MfgPN,
        Old_ExDate,Old_Expire,New_ExDate,New_Expire,
        UpdateBy,Reason,Old_MSL,New_MSL
    )
    SELECT
        CONVERT(INT,ControlID),ComponentID,UGPN,MfgPN,
        Old_ExDate,Old_Expire,New_ExDate,New_Expire,
        @Actor,RepairReason,Old_MSL,Old_MSL
    FROM #RepairTargets
    WHERE ISNULL(Old_ExDate,CONVERT(DATE,'19000101',112))<>New_ExDate
       OR ISNULL(Old_Expire,CONVERT(DATE,'19000101',112))<>New_Expire;

    UPDATE c
       SET c.Ex_DateCode=t.New_ExDate,
           c.DateExpire=t.New_Expire,
           c.UpdateBy=@Actor,
           c.UpdateDate=SYSDATETIME()
    FROM dbo.ComponentIDController_WH c
    INNER JOIN #RepairTargets t ON t.ControlID=c.ControlID
    WHERE c.OriginQty>0
      AND c.Ex_DateCode=t.Old_ExDate
      AND c.DateExpire=t.Old_Expire;

    SET @RowsUpdated=@@ROWCOUNT;
    IF @RowsUpdated<>@RowsExpected
        THROW 51047, N'Số dòng UPDATE thực tế khác 100. Đã rollback toàn bộ.',1;

    COMMIT TRANSACTION;

    SELECT
        @RowsUpdated AS RowsUpdated,
        SUM(CONVERT(BIGINT,OriginQty)) AS RepairedQuantity
    FROM dbo.ComponentIDController_WH
    WHERE
        (UGPN=N'PURET-12-0017-00' AND DateCode=N'2435' AND Ex_DateCode='20240826' AND DateExpire='20260816')
        OR
        (UGPN=N'LUC-P21-KA3100-00' AND DateCode=N'2549' AND Ex_DateCode='20251201' AND DateExpire='20261126')
        OR
        (UGPN=N'LUC-P21-KA3100-00' AND DateCode=N'2548' AND Ex_DateCode='20251124' AND DateExpire='20261119');

    SELECT UGPN,DateCode,Ex_DateCode,DateExpire,COUNT(*) AS Records,
           SUM(CONVERT(BIGINT,OriginQty)) AS Quantity
    FROM dbo.ComponentIDController_WH
    WHERE
        (UGPN=N'PURET-12-0017-00' AND DateCode=N'2435')
        OR
        (UGPN=N'LUC-P21-KA3100-00' AND DateCode IN (N'2548',N'2549'))
    GROUP BY UGPN,DateCode,Ex_DateCode,DateExpire
    ORDER BY UGPN,DateCode,Ex_DateCode;
END TRY
BEGIN CATCH
    IF XACT_STATE()<>0 ROLLBACK TRANSACTION;
    THROW;
END CATCH;
GO
