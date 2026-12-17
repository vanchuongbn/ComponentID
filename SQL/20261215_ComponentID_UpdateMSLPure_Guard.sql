USE [UnigenTrax];
GO

ALTER TRIGGER dbo.UpdateMSLPure
ON dbo.tblTrigerConvertMSLPure
AFTER INSERT
AS
BEGIN
    SET NOCOUNT ON;
    SET XACT_ABORT ON;

    IF OBJECT_ID('tempdb..#MSLPureUpdate') IS NOT NULL DROP TABLE #MSLPureUpdate;

    SELECT
        i.ControlID,
        i.ComponentID,
        i.UGPN,
        i.MfgPN,
        c.Ex_DateCode,
        c.DateExpire AS Old_Expire,
        c.Ex_DateCode AS Old_ExDate,
        c.MSL AS Old_MSL,
        DATEADD
        (
            DAY,
            CASE WHEN p.ShelfLife IS NULL OR p.ShelfLife=0
                       OR NULLIF(LTRIM(RTRIM(p.msllevel)),N'') IS NULL
                 THEN 3600 ELSE p.ShelfLife END,
            c.Ex_DateCode
        ) AS New_Expire
    INTO #MSLPureUpdate
    FROM inserted i
    INNER JOIN dbo.ComponentIDController_WH c WITH (UPDLOCK,HOLDLOCK)
        ON c.ControlID=i.ControlID
       AND c.UGPN=i.UGPN
       AND c.MfgPN=i.MfgPN
    OUTER APPLY
    (
        SELECT TOP (1)
            msllevel,
            shelflife AS ShelfLife
        FROM [172.16.1.26\UGHNSQL1].[WI].[dbo].[TblPNDetail]
        WHERE UnigenPN=CONVERT(NCHAR(50),LTRIM(RTRIM(i.UGPN)))
          AND MfgPN=CONVERT(NCHAR(50),LTRIM(RTRIM(i.MfgPN)))
        ORDER BY DateLog DESC
    ) p
    WHERE c.Ex_DateCode IS NOT NULL
      AND NOT EXISTS (SELECT 1 FROM dbo.ComponentID_DateExpire_Log l WHERE l.ControlID=TRY_CONVERT(int,c.ControlID)
        AND (l.Reason IS NULL OR l.Reason NOT IN (N'ISO UHAN inventory repair: latest WI shelf life',N'One-time correction: normalize YYWW to ISO week Monday and recalculate DateExpire from latest WI ShelfLife.',N'UpdateMSLPure trigger recalculation',N'ISO UHAN residual repair: WI or existing 3600-day fallback')));
    IF EXISTS(SELECT ControlID FROM #MSLPureUpdate GROUP BY ControlID HAVING COUNT(*)>1)
        THROW 51231,N'Duplicate ControlID in MSL recalculation.',1;

    IF EXISTS (SELECT 1 FROM #MSLPureUpdate WHERE TRY_CONVERT(INT,ControlID) IS NULL)
        THROW 51033, N'ControlID vượt giới hạn kiểu dữ liệu của bảng Audit.', 1;

    INSERT dbo.ComponentID_DateExpire_Log
    (ControlID,ComponentID,UGPN,MfgPN,Old_ExDate,Old_Expire,New_ExDate,New_Expire,UpdateBy,Reason,Old_MSL,New_MSL)
    SELECT CONVERT(INT,ControlID),ComponentID,UGPN,MfgPN,Old_ExDate,Old_Expire,Old_ExDate,New_Expire,
           LEFT(SUSER_SNAME(),100),N'UpdateMSLPure trigger recalculation',Old_MSL,Old_MSL
    FROM #MSLPureUpdate
    WHERE ISNULL(Old_Expire,CONVERT(DATE,'19000101',112))<>New_Expire;

    UPDATE c
       SET c.DateExpire=u.New_Expire,
           c.UpdateBy=LEFT(SUSER_SNAME(),100),
           c.UpdateDate=SYSDATETIME()
    FROM dbo.ComponentIDController_WH c
    INNER JOIN #MSLPureUpdate u ON u.ControlID=c.ControlID
    WHERE ISNULL(c.DateExpire,CONVERT(DATE,'19000101',112))<>u.New_Expire;
END;

GO
