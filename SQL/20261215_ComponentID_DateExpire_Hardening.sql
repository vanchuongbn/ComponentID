/*
    ComponentID DateExpire hardening
    Target: UnigenTrax / SQL Server 172.16.1.66
    Generated from the live definitions reviewed on 2026-12-15.
    Review and execute in a controlled change window.
    This script changes SQL modules only; it does not modify inventory rows.
*/
USE [UnigenTrax];
GO
SET ANSI_NULLS ON;
GO
SET QUOTED_IDENTIFIER ON;
GO

IF OBJECT_ID(N'dbo.ComponentID_DateCode_Week53_UHAN',N'U') IS NULL
BEGIN
    CREATE TABLE dbo.ComponentID_DateCode_Week53_UHAN
    (
        DateCode CHAR(4) NOT NULL,
        MfgPN NVARCHAR(150) NOT NULL,
        Ex_DateCode DATE NOT NULL,
        RuleSource NVARCHAR(250) NOT NULL,
        IsActive BIT NOT NULL CONSTRAINT DF_ComponentID_Week53_IsActive DEFAULT (1),
        CreatedBy NVARCHAR(100) NOT NULL CONSTRAINT DF_ComponentID_Week53_CreatedBy DEFAULT (SUSER_SNAME()),
        CreatedAt DATETIME2(0) NOT NULL CONSTRAINT DF_ComponentID_Week53_CreatedAt DEFAULT (SYSDATETIME()),
        CONSTRAINT PK_ComponentID_DateCode_Week53_UHAN PRIMARY KEY CLUSTERED(DateCode,MfgPN),
        CONSTRAINT CK_ComponentID_DateCode_Week53_UHAN CHECK(DateCode LIKE '[0-9][0-9]53' AND LEN(LTRIM(RTRIM(MfgPN)))>0)
    );
END;
GO

/* Exact mappings observed in active UHAN stock on 2026-12-15.
   They preserve existing part-specific values; no inventory row is changed. */
INSERT dbo.ComponentID_DateCode_Week53_UHAN(DateCode,MfgPN,Ex_DateCode,RuleSource)
SELECT v.DateCode,v.MfgPN,v.Ex_DateCode,
       N'Observed active UHAN stock baseline 2026-12-15; preserve part-specific mapping'
FROM
(
    VALUES
      ('2153',N'17-0123-01',CONVERT(DATE,'20220103',112)),
      ('2253',N'EN6337QI',CONVERT(DATE,'20230102',112)),
      ('2453',N'141-002694',CONVERT(DATE,'20241230',112)),
      ('2453',N'5W1.2511B-13100.102',CONVERT(DATE,'20250106',112)),
      ('2553',N'12105C106K4Z2A',CONVERT(DATE,'20260105',112)),
      ('2553',N'1WF03-325006-00001',CONVERT(DATE,'20260105',112)),
      ('2553',N'ERJ-2RKF3601X',CONVERT(DATE,'20260105',112)),
      ('2553',N'ERJ-2RKF6191X',CONVERT(DATE,'20260105',112)),
      ('2553',N'GRPB021VWVN-RC',CONVERT(DATE,'20260105',112)),
      ('2553',N'SML-D12U1WT86',CONVERT(DATE,'20260105',112))
) v(DateCode,MfgPN,Ex_DateCode)
WHERE NOT EXISTS(SELECT 1 FROM dbo.ComponentID_DateCode_Week53_UHAN x WHERE x.DateCode=v.DateCode AND x.MfgPN=v.MfgPN);
GO

CREATE OR ALTER FUNCTION dbo.fn_ComponentID_ParseDateCode
(
    @DateCode NVARCHAR(80),
    @MfgPN NVARCHAR(150) = NULL
)
RETURNS DATE
AS
BEGIN
    DECLARE @s NVARCHAR(80)=NULLIF(LTRIM(RTRIM(@DateCode)),N'');
    IF @s IS NULL RETURN NULL;

    /* ISO 8601 is the default for YYWW weeks 01-52 and ISO-valid week 53. */
    IF LEN(@s)=4 AND @s NOT LIKE N'%[^0-9]%'
    BEGIN
        DECLARE @YY INT=TRY_CONVERT(INT,SUBSTRING(@s,1,2));
        DECLARE @WW INT=TRY_CONVERT(INT,SUBSTRING(@s,3,2));
        IF @YY IS NULL OR @WW IS NULL OR @WW NOT BETWEEN 1 AND 53 RETURN NULL;

        DECLARE @WeekYear INT=2000+@YY;
        DECLARE @Jan4 DATE=DATEFROMPARTS(@WeekYear,1,4);
        /* 1900-01-01 was Monday: independent of DATEFIRST and language. */
        DECLARE @IsoWeekday INT=(DATEDIFF(DAY,CONVERT(DATE,'19000101',112),@Jan4)%7)+1;
        DECLARE @Week1Monday DATE=DATEADD(DAY,1-@IsoWeekday,@Jan4);
        DECLARE @IsoResult DATE=DATEADD(DAY,(@WW-1)*7,@Week1Monday);

        IF @WW<=52 RETURN @IsoResult;

        IF YEAR(DATEADD(DAY,3,@IsoResult))=@WeekYear AND DATEPART(ISO_WEEK,@IsoResult)=53
            RETURN @IsoResult;

        /* Invalid ISO week 53: prefer exact UHAN mapping for this MfgPN. */
        DECLARE @NormalizedMfgPN NVARCHAR(150)=UPPER(NULLIF(LTRIM(RTRIM(@MfgPN)),N''));
        DECLARE @UhanOverride DATE=NULL;
        IF @NormalizedMfgPN IS NOT NULL
        BEGIN
            SELECT @UhanOverride=Ex_DateCode
            FROM dbo.ComponentID_DateCode_Week53_UHAN
            WHERE DateCode=@s AND MfgPN=@NormalizedMfgPN AND IsActive=1;
        END
        ELSE
        BEGIN
            /* If the same week-53 DateCode has multiple UHAN dates, MfgPN is mandatory. */
            IF
            (
                SELECT COUNT(DISTINCT Ex_DateCode)
                FROM dbo.ComponentID_DateCode_Week53_UHAN
                WHERE DateCode=@s AND IsActive=1
            )>1
                RETURN NULL;

            SELECT @UhanOverride=MIN(Ex_DateCode)
            FROM dbo.ComponentID_DateCode_Week53_UHAN
            WHERE DateCode=@s AND IsActive=1;
        END;
        IF @UhanOverride IS NOT NULL RETURN @UhanOverride;

        /* Deterministic UHAN fallback: old DATEADD(WEEK, WW, Jan-01), normalized to Monday. */
        DECLARE @Jan1 DATE=DATEFROMPARTS(@WeekYear,1,1);
        DECLARE @UhanAnchor DATE=DATEADD(DAY,@WW*7,@Jan1);
        DECLARE @UhanWeekday INT=(DATEDIFF(DAY,CONVERT(DATE,'19000101',112),@UhanAnchor)%7)+1;
        RETURN DATEADD(DAY,1-@UhanWeekday,@UhanAnchor);
    END;

    RETURN COALESCE
    (
        TRY_CONVERT(DATE,@s,23),
        TRY_CONVERT(DATE,@s,112),
        TRY_CONVERT(DATE,@s,101),
        TRY_CONVERT(DATE,@s,103)
    );
END;
GO

ALTER PROCEDURE dbo.p_Recalc_DateExpire_WH
    @ComponentID NVARCHAR(50) = NULL,
    @UGPN NVARCHAR(40) = NULL,
    @UpdateBy NVARCHAR(50),
    @Reason NVARCHAR(200) = NULL
AS
BEGIN
    SET NOCOUNT ON;
    SET XACT_ABORT ON;
    SET @ComponentID=NULLIF(LTRIM(RTRIM(@ComponentID)),N'');
    SET @UGPN=NULLIF(LTRIM(RTRIM(@UGPN)),N'');
    IF @ComponentID IS NULL AND @UGPN IS NULL THROW 51002,N'Phải nhập ComponentID hoặc UGPN.',1;
    IF NULLIF(LTRIM(RTRIM(@UpdateBy)),N'') IS NULL THROW 51003,N'UpdateBy không được để trống.',1;

    DECLARE @Actor NVARCHAR(100)=LEFT(LTRIM(RTRIM(@UpdateBy)),100);
    DECLARE @AuditReason NVARCHAR(400)=LEFT(COALESCE(NULLIF(LTRIM(RTRIM(@Reason)),N''),N'Recalculate DateExpire'),400);
    DECLARE @RowsSkippedCustomerHistory INT=0,@RowsUpdated INT=0,@RowsAudited INT=0;

    BEGIN TRY
        IF OBJECT_ID('tempdb..#Target') IS NOT NULL DROP TABLE #Target;
        IF OBJECT_ID('tempdb..#Pairs') IS NOT NULL DROP TABLE #Pairs;
        IF OBJECT_ID('tempdb..#WILatest') IS NOT NULL DROP TABLE #WILatest;
        IF OBJECT_ID('tempdb..#CalcExpire') IS NOT NULL DROP TABLE #CalcExpire;

        SELECT c.ControlID,w.ComponentID,c.UGPN,c.MfgPN,c.DateCode,
               c.Ex_DateCode Old_ExDate,c.DateExpire Old_Expire,c.MSL Old_MSL,
               CONVERT(BIT,CASE WHEN EXISTS
               (
                   SELECT 1 FROM dbo.ComponentID_DateExpire_Log l
                   WHERE l.ControlID=TRY_CONVERT(INT,c.ControlID)
                     AND l.Reason LIKE N'%customer%'
               ) THEN 1 ELSE 0 END) HasCustomerHistory
        INTO #Target
        FROM dbo.ComponentID_tbl_WH w
        INNER JOIN dbo.ComponentIDController_WH c ON w.ControllID=c.ControlID
        WHERE (@ComponentID IS NULL OR w.ComponentID=@ComponentID)
          AND (@UGPN IS NULL OR c.UGPN=@UGPN)
          AND ISNULL(c.OriginQty,0)>0;

        IF NOT EXISTS(SELECT 1 FROM #Target)
            THROW 51004,N'Không tìm thấy ComponentID/UGPN còn tồn kho để tính lại.',1;

        SELECT @RowsSkippedCustomerHistory=COUNT(*) FROM #Target WHERE HasCustomerHistory=1;

        IF EXISTS(SELECT 1 FROM #Target WHERE HasCustomerHistory=0 AND dbo.fn_ComponentID_ParseDateCode(DateCode,MfgPN) IS NULL)
            THROW 51005,N'Có DateCode không hợp lệ trong các dòng chưa có lịch sử khách hàng. Không cập nhật dòng nào.',1;

        IF EXISTS(SELECT 1 FROM #Target WHERE HasCustomerHistory=0 AND
                  (NULLIF(LTRIM(RTRIM(UGPN)),N'') IS NULL OR NULLIF(LTRIM(RTRIM(MfgPN)),N'') IS NULL))
            THROW 51008,N'Có dòng thiếu UGPN/MfgPN; không thể tra cứu chính xác WI Shelf Life.',1;

        SELECT DISTINCT CONVERT(NCHAR(50),LTRIM(RTRIM(UGPN))) UGPN,
                        CONVERT(NCHAR(50),LTRIM(RTRIM(MfgPN))) MfgPN
        INTO #Pairs FROM #Target WHERE HasCustomerHistory=0;
        CREATE UNIQUE CLUSTERED INDEX IX_Pairs_UGPN_MfgPN ON #Pairs(UGPN,MfgPN);

        SELECT p.UGPN,p.MfgPN,wi.msllevel,wi.shelflife
        INTO #WILatest
        FROM #Pairs p
        OUTER APPLY
        (
            SELECT TOP(1) w.msllevel,w.shelflife
            FROM [172.16.1.26\UGHNSQL1].[WI].[dbo].[TblPNDetail] w
            WHERE w.UnigenPN=p.UGPN AND w.MfgPN=p.MfgPN
            ORDER BY w.DateLog DESC
        ) wi;
        CREATE UNIQUE CLUSTERED INDEX IX_WILatest_UGPN_MfgPN ON #WILatest(UGPN,MfgPN);

        SELECT t.ControlID,t.ComponentID,t.UGPN,t.MfgPN,t.DateCode,t.Old_ExDate,t.Old_Expire,t.Old_MSL,
               x.EX_datecode,p.msllevel WI_MSL,p.shelflife ShelfLife,
               DATEADD(DAY,CASE WHEN p.shelflife IS NULL OR p.shelflife=0 OR NULLIF(LTRIM(RTRIM(p.msllevel)),N'') IS NULL
                                THEN 3600 ELSE p.shelflife END,x.EX_datecode) New_Expire
        INTO #CalcExpire
        FROM #Target t
        CROSS APPLY(SELECT dbo.fn_ComponentID_ParseDateCode(t.DateCode,t.MfgPN) EX_datecode) x
        LEFT JOIN #WILatest p
          ON p.UGPN=CONVERT(NCHAR(50),LTRIM(RTRIM(t.UGPN)))
         AND p.MfgPN=CONVERT(NCHAR(50),LTRIM(RTRIM(t.MfgPN)))
        WHERE t.HasCustomerHistory=0;

        IF EXISTS(SELECT 1 FROM #CalcExpire WHERE New_Expire IS NULL)
            THROW 51006,N'Không tính được DateExpire. Không cập nhật dữ liệu.',1;
        IF EXISTS(SELECT 1 FROM #CalcExpire WHERE TRY_CONVERT(INT,ControlID) IS NULL)
            THROW 51007,N'ControlID vượt giới hạn kiểu dữ liệu của bảng Audit hiện tại.',1;

        BEGIN TRANSACTION;
        IF EXISTS
        (
            SELECT 1
            FROM #CalcExpire x
            INNER JOIN dbo.ComponentIDController_WH c WITH(UPDLOCK,HOLDLOCK) ON c.ControlID=x.ControlID
            WHERE ISNULL(c.OriginQty,0)<=0
               OR ISNULL(c.Ex_DateCode,CONVERT(DATE,'19000101',112))<>ISNULL(x.Old_ExDate,CONVERT(DATE,'19000101',112))
               OR ISNULL(c.DateExpire,CONVERT(DATE,'19000101',112))<>ISNULL(x.Old_Expire,CONVERT(DATE,'19000101',112))
               OR EXISTS
               (
                   SELECT 1 FROM dbo.ComponentID_DateExpire_Log l
                   WHERE l.ControlID=TRY_CONVERT(INT,c.ControlID) AND l.Reason LIKE N'%customer%'
               )
        )
            THROW 51009,N'Dữ liệu đã thay đổi hoặc phát sinh lịch sử khách hàng trong lúc tính toán. Đã hủy toàn bộ; hãy chạy lại.',1;

        INSERT dbo.ComponentID_DateExpire_Log
        (ControlID,ComponentID,UGPN,MfgPN,Old_ExDate,Old_Expire,New_ExDate,New_Expire,UpdateBy,Reason,Old_MSL,New_MSL)
        SELECT CONVERT(INT,ControlID),ComponentID,UGPN,MfgPN,Old_ExDate,Old_Expire,EX_datecode,New_Expire,
               @Actor,@AuditReason,Old_MSL,Old_MSL
        FROM #CalcExpire
        WHERE ISNULL(Old_ExDate,CONVERT(DATE,'19000101',112))<>EX_datecode
           OR ISNULL(Old_Expire,CONVERT(DATE,'19000101',112))<>New_Expire;
        SET @RowsAudited=@@ROWCOUNT;

        UPDATE c
           SET c.Ex_DateCode=x.EX_datecode,c.DateExpire=x.New_Expire,c.UpdateBy=@Actor,c.UpdateDate=SYSDATETIME()
        FROM dbo.ComponentIDController_WH c
        INNER JOIN #CalcExpire x ON x.ControlID=c.ControlID
        WHERE ISNULL(c.Ex_DateCode,CONVERT(DATE,'19000101',112))<>x.EX_datecode
           OR ISNULL(c.DateExpire,CONVERT(DATE,'19000101',112))<>x.New_Expire;
        SET @RowsUpdated=@@ROWCOUNT;

        IF @RowsUpdated<>@RowsAudited
            THROW 51010,N'Số dòng Audit và số dòng UPDATE không khớp. Đã rollback toàn bộ.',1;

        COMMIT TRANSACTION;
        SELECT @RowsUpdated RowsUpdated,@RowsSkippedCustomerHistory RowsSkippedCustomerHistory,
               (SELECT COUNT(*) FROM #Target) RowsFound;
    END TRY
    BEGIN CATCH
        IF XACT_STATE()<>0 ROLLBACK TRANSACTION;
        THROW;
    END CATCH;
END;
GO

ALTER PROCEDURE dbo.p_UpdateDeteEP_DateEx
    @UGPN NVARCHAR(100),
    @DC NVARCHAR(20),
    @dateEP DATE,
    @dateEX DATE,
    @UpdateBy NVARCHAR(100) = NULL,
    @Reason NVARCHAR(400) = NULL,
    @MfgPN NVARCHAR(100) = NULL
AS
BEGIN
    SET NOCOUNT ON;
    SET XACT_ABORT ON;

    SET @UGPN = NULLIF(LTRIM(RTRIM(@UGPN)), N'');
    SET @DC = NULLIF(LTRIM(RTRIM(@DC)), N'');
    SET @MfgPN = NULLIF(LTRIM(RTRIM(@MfgPN)), N'');
    IF @UGPN IS NULL OR @DC IS NULL OR @dateEP IS NULL OR @dateEX IS NULL
        THROW 51010, N'UGPN, DateCode, Ex_DateCode và DateExpire đều bắt buộc.', 1;
    IF @dateEP < @dateEX
        THROW 51011, N'DateExpire không được nhỏ hơn Ex_DateCode.', 1;

    IF @MfgPN IS NULL AND EXISTS
    (
        SELECT 1
        FROM dbo.ComponentIDController_WH
        WHERE UGPN=@UGPN AND DateCode=@DC AND ISNULL(OriginQty,0)>0
        GROUP BY UGPN,DateCode
        HAVING COUNT(DISTINCT ISNULL(MfgPN,N''))>1
    )
        THROW 51014, N'UGPN/DateCode có nhiều MfgPN. Phải chỉ định chính xác MfgPN để tránh cập nhật nhầm linh kiện.', 1;

    DECLARE @Actor NVARCHAR(100) = LEFT(COALESCE(NULLIF(LTRIM(RTRIM(@UpdateBy)), N''), SUSER_SNAME()), 100);
    DECLARE @AuditReason NVARCHAR(400) = LEFT(COALESCE(NULLIF(LTRIM(RTRIM(@Reason)), N''), N'Legacy client override - reason not supplied'), 400);

    BEGIN TRY
        BEGIN TRANSACTION;
        IF OBJECT_ID('tempdb..#ManualDateTarget') IS NOT NULL DROP TABLE #ManualDateTarget;

        SELECT
            c.ControlID, w.ComponentID, c.UGPN, c.MfgPN,
            c.Ex_DateCode AS Old_ExDate, c.DateExpire AS Old_Expire,
            c.MSL AS Old_MSL
        INTO #ManualDateTarget
        FROM dbo.ComponentIDController_WH AS c WITH (UPDLOCK, HOLDLOCK)
        LEFT JOIN dbo.ComponentID_tbl_WH AS w ON w.ControllID = c.ControlID
        WHERE c.UGPN = @UGPN AND c.DateCode = @DC
          AND (@MfgPN IS NULL OR c.MfgPN=@MfgPN)
          AND ISNULL(c.OriginQty, 0) > 0;

        IF NOT EXISTS (SELECT 1 FROM #ManualDateTarget)
            THROW 51012, N'Không có linh kiện tồn kho phù hợp UGPN và DateCode.', 1;
        IF EXISTS (SELECT 1 FROM #ManualDateTarget WHERE TRY_CONVERT(INT, ControlID) IS NULL)
            THROW 51013, N'ControlID vượt giới hạn kiểu dữ liệu của bảng Audit hiện tại.', 1;

        INSERT INTO dbo.ComponentID_DateExpire_Log
        (
            ControlID, ComponentID, UGPN, MfgPN,
            Old_ExDate, Old_Expire, New_ExDate, New_Expire,
            UpdateBy, Reason, Old_MSL, New_MSL
        )
        SELECT
            CONVERT(INT, ControlID), ComponentID, UGPN, MfgPN,
            Old_ExDate, Old_Expire, @dateEX, @dateEP,
            @Actor, @AuditReason, Old_MSL, Old_MSL
        FROM #ManualDateTarget
        WHERE ISNULL(Old_ExDate, CONVERT(DATE, '19000101', 112)) <> @dateEX
           OR ISNULL(Old_Expire, CONVERT(DATE, '19000101', 112)) <> @dateEP;

        UPDATE c
            SET c.Ex_DateCode = @dateEX,
                c.DateExpire = @dateEP,
                c.UpdateBy = @Actor,
                c.UpdateDate = SYSDATETIME()
        FROM dbo.ComponentIDController_WH AS c
        INNER JOIN #ManualDateTarget AS t ON t.ControlID = c.ControlID
        WHERE ISNULL(c.Ex_DateCode, CONVERT(DATE, '19000101', 112)) <> @dateEX
           OR ISNULL(c.DateExpire, CONVERT(DATE, '19000101', 112)) <> @dateEP;

        DECLARE @RowsUpdated INT = @@ROWCOUNT;
        COMMIT TRANSACTION;
        SELECT @RowsUpdated AS RowsUpdated;
    END TRY
    BEGIN CATCH
        IF XACT_STATE() <> 0 ROLLBACK TRANSACTION;
        THROW;
    END CATCH;
END;
GO

ALTER PROCEDURE dbo.p_UpdateExpectDC
    @date_expect INT,
    @ControllID INT,
    @UpdateBy NVARCHAR(100) = NULL,
    @Reason NVARCHAR(400) = NULL
AS
BEGIN
    SET NOCOUNT ON;
    SET XACT_ABORT ON;
    IF @date_expect IS NULL OR @date_expect <= 0
        THROW 51023, N'Số ngày phải lớn hơn 0.', 1;
    DECLARE @Actor NVARCHAR(100)=LEFT(COALESCE(NULLIF(LTRIM(RTRIM(@UpdateBy)),N''),SUSER_SNAME()),100);
    DECLARE @AuditReason NVARCHAR(400)=LEFT(COALESCE(NULLIF(LTRIM(RTRIM(@Reason)),N''),N'Legacy add-days adjustment - reason not supplied'),400);
    BEGIN TRY
        BEGIN TRANSACTION;
        IF NOT EXISTS (SELECT 1 FROM dbo.ComponentIDController_WH WITH (UPDLOCK,HOLDLOCK) WHERE ControlID=@ControllID)
            THROW 51024, N'Không tìm thấy ControlID.', 1;
        IF EXISTS
        (
            SELECT 1 FROM dbo.ComponentIDController_WH
            WHERE ControlID=@ControllID
              AND (DateExpire IS NULL OR (Ex_DateCode IS NOT NULL AND DATEADD(DAY,@date_expect,DateExpire)<Ex_DateCode))
        )
            THROW 51025, N'DateExpire mới không hợp lệ hoặc nhỏ hơn Ex_DateCode.', 1;
        DECLARE @NewExpire DATE = (SELECT DATEADD(DAY,@date_expect,DateExpire) FROM dbo.ComponentIDController_WH WHERE ControlID=@ControllID);
        INSERT dbo.ComponentID_DateExpire_Log
        (ControlID,ComponentID,UGPN,MfgPN,Old_ExDate,Old_Expire,New_ExDate,New_Expire,UpdateBy,Reason,Old_MSL,New_MSL)
        SELECT CONVERT(INT,c.ControlID),w.ComponentID,c.UGPN,c.MfgPN,c.Ex_DateCode,c.DateExpire,c.Ex_DateCode,@NewExpire,@Actor,@AuditReason,c.MSL,c.MSL
        FROM dbo.ComponentIDController_WH c
        LEFT JOIN dbo.ComponentID_tbl_WH w ON w.ControllID=c.ControlID
        WHERE c.ControlID=@ControllID AND ISNULL(c.DateExpire,CONVERT(DATE,'19000101',112))<>@NewExpire;
        UPDATE dbo.ComponentIDController_WH
           SET DateExpire=@NewExpire,UpdateBy=@Actor,UpdateDate=SYSDATETIME()
         WHERE ControlID=@ControllID
           AND ISNULL(DateExpire,CONVERT(DATE,'19000101',112))<>@NewExpire;
        DECLARE @RowsUpdated INT=@@ROWCOUNT;
        COMMIT TRANSACTION;
        SELECT @RowsUpdated AS RowsUpdated;
    END TRY
    BEGIN CATCH
        IF XACT_STATE()<>0 ROLLBACK TRANSACTION;
        THROW;
    END CATCH;
END;
GO

ALTER PROCEDURE dbo.p_UpdateExpectDC_Minus
    @date_expect INT,
    @ControllID INT,
    @UpdateBy NVARCHAR(100) = NULL,
    @Reason NVARCHAR(400) = NULL
AS
BEGIN
    SET NOCOUNT ON;
    SET XACT_ABORT ON;
    IF @date_expect IS NULL OR @date_expect <= 0
        THROW 51023, N'Số ngày phải lớn hơn 0.', 1;
    DECLARE @Actor NVARCHAR(100)=LEFT(COALESCE(NULLIF(LTRIM(RTRIM(@UpdateBy)),N''),SUSER_SNAME()),100);
    DECLARE @AuditReason NVARCHAR(400)=LEFT(COALESCE(NULLIF(LTRIM(RTRIM(@Reason)),N''),N'Legacy subtract-days adjustment - reason not supplied'),400);
    BEGIN TRY
        BEGIN TRANSACTION;
        IF NOT EXISTS (SELECT 1 FROM dbo.ComponentIDController_WH WITH (UPDLOCK,HOLDLOCK) WHERE ControlID=@ControllID)
            THROW 51024, N'Không tìm thấy ControlID.', 1;
        IF EXISTS
        (
            SELECT 1 FROM dbo.ComponentIDController_WH
            WHERE ControlID=@ControllID
              AND (DateExpire IS NULL OR (Ex_DateCode IS NOT NULL AND DATEADD(DAY,-@date_expect,DateExpire)<Ex_DateCode))
        )
            THROW 51025, N'DateExpire mới không hợp lệ hoặc nhỏ hơn Ex_DateCode.', 1;
        DECLARE @NewExpire DATE = (SELECT DATEADD(DAY,-@date_expect,DateExpire) FROM dbo.ComponentIDController_WH WHERE ControlID=@ControllID);
        INSERT dbo.ComponentID_DateExpire_Log
        (ControlID,ComponentID,UGPN,MfgPN,Old_ExDate,Old_Expire,New_ExDate,New_Expire,UpdateBy,Reason,Old_MSL,New_MSL)
        SELECT CONVERT(INT,c.ControlID),w.ComponentID,c.UGPN,c.MfgPN,c.Ex_DateCode,c.DateExpire,c.Ex_DateCode,@NewExpire,@Actor,@AuditReason,c.MSL,c.MSL
        FROM dbo.ComponentIDController_WH c
        LEFT JOIN dbo.ComponentID_tbl_WH w ON w.ControllID=c.ControlID
        WHERE c.ControlID=@ControllID AND ISNULL(c.DateExpire,CONVERT(DATE,'19000101',112))<>@NewExpire;
        UPDATE dbo.ComponentIDController_WH
           SET DateExpire=@NewExpire,UpdateBy=@Actor,UpdateDate=SYSDATETIME()
         WHERE ControlID=@ControllID
           AND ISNULL(DateExpire,CONVERT(DATE,'19000101',112))<>@NewExpire;
        DECLARE @RowsUpdated INT=@@ROWCOUNT;
        COMMIT TRANSACTION;
        SELECT @RowsUpdated AS RowsUpdated;
    END TRY
    BEGIN CATCH
        IF XACT_STATE()<>0 ROLLBACK TRANSACTION;
        THROW;
    END CATCH;
END;
GO

ALTER PROCEDURE dbo.p_UpdateEffectiveDate
    @d_effiective DATE,
    @ControllID INT,
    @UpdateBy NVARCHAR(100) = NULL,
    @Reason NVARCHAR(400) = NULL
AS
BEGIN
    SET NOCOUNT ON;
    SET XACT_ABORT ON;
    IF @d_effiective IS NULL THROW 51020, N'Effective Date không được để trống.', 1;
    DECLARE @Actor NVARCHAR(100)=LEFT(COALESCE(NULLIF(LTRIM(RTRIM(@UpdateBy)),N''),SUSER_SNAME()),100);
    DECLARE @AuditReason NVARCHAR(400)=LEFT(COALESCE(NULLIF(LTRIM(RTRIM(@Reason)),N''),N'Legacy effective-date adjustment - reason not supplied'),400);
    BEGIN TRY
        BEGIN TRANSACTION;
        IF NOT EXISTS (SELECT 1 FROM dbo.ComponentIDController_WH WITH (UPDLOCK,HOLDLOCK) WHERE ControlID=@ControllID)
            THROW 51021, N'Không tìm thấy ControlID.', 1;
        IF EXISTS (SELECT 1 FROM dbo.ComponentIDController_WH WHERE ControlID=@ControllID AND Ex_DateCode IS NOT NULL AND @d_effiective < Ex_DateCode)
            THROW 51022, N'Effective Date không được nhỏ hơn Ex_DateCode.', 1;
        INSERT dbo.ComponentID_DateExpire_Log
        (ControlID,ComponentID,UGPN,MfgPN,Old_ExDate,Old_Expire,New_ExDate,New_Expire,UpdateBy,Reason,Old_MSL,New_MSL)
        SELECT CONVERT(INT,c.ControlID),w.ComponentID,c.UGPN,c.MfgPN,c.Ex_DateCode,c.DateExpire,c.Ex_DateCode,@d_effiective,@Actor,@AuditReason,c.MSL,c.MSL
        FROM dbo.ComponentIDController_WH c
        LEFT JOIN dbo.ComponentID_tbl_WH w ON w.ControllID=c.ControlID
        WHERE c.ControlID=@ControllID AND ISNULL(c.DateExpire,CONVERT(DATE,'19000101',112))<>@d_effiective;
        UPDATE dbo.ComponentIDController_WH
           SET DateExpire=@d_effiective,UpdateBy=@Actor,UpdateDate=SYSDATETIME()
         WHERE ControlID=@ControllID
           AND ISNULL(DateExpire,CONVERT(DATE,'19000101',112))<>@d_effiective;
        DECLARE @RowsUpdated INT=@@ROWCOUNT;
        COMMIT TRANSACTION;
        SELECT @RowsUpdated AS RowsUpdated;
    END TRY
    BEGIN CATCH
        IF XACT_STATE()<>0 ROLLBACK TRANSACTION;
        THROW;
    END CATCH;
END;
GO

ALTER PROCEDURE dbo.p_UpdateDateExpire_Jerry
    @DateCode NVARCHAR(50),
    @UGPN NVARCHAR(150),
    @MfgPN NVARCHAR(150),
    @ControlID BIGINT,
    @UpdateBy NVARCHAR(100) = NULL,
    @Reason NVARCHAR(400) = NULL
AS
BEGIN
    SET NOCOUNT ON;
    SET XACT_ABORT ON;
    DECLARE @ExDate DATE = dbo.fn_ComponentID_ParseDateCode(@DateCode,@MfgPN);
    IF @ExDate IS NULL THROW 51030, N'DateCode không hợp lệ; từ chối cập nhật.', 1;
    IF TRY_CONVERT(INT,@ControlID) IS NULL
        THROW 51034, N'ControlID vượt giới hạn kiểu dữ liệu của bảng Audit.', 1;
    DECLARE @ShelfLife INT, @MSLLevel NVARCHAR(50);
    SELECT TOP (1)
        @ShelfLife=shelflife,
        @MSLLevel=msllevel
    FROM [172.16.1.26\UGHNSQL1].[WI].[dbo].[TblPNDetail]
    WHERE UnigenPN=CONVERT(NCHAR(50),LTRIM(RTRIM(@UGPN)))
      AND MfgPN=CONVERT(NCHAR(50),LTRIM(RTRIM(@MfgPN)))
    ORDER BY DateLog DESC;
    DECLARE @NewExpire DATE=DATEADD(DAY,CASE WHEN @ShelfLife IS NULL OR @ShelfLife=0 OR NULLIF(LTRIM(RTRIM(@MSLLevel)),N'') IS NULL THEN 3600 ELSE @ShelfLife END,@ExDate);
    DECLARE @Actor NVARCHAR(100)=LEFT(COALESCE(NULLIF(LTRIM(RTRIM(@UpdateBy)),N''),SUSER_SNAME()),100);
    DECLARE @AuditReason NVARCHAR(400)=LEFT(COALESCE(NULLIF(LTRIM(RTRIM(@Reason)),N''),N'Recalculate by p_UpdateDateExpire_Jerry'),400);
    BEGIN TRY
        BEGIN TRANSACTION;
        IF NOT EXISTS (SELECT 1 FROM dbo.ComponentIDController_WH WITH (UPDLOCK,HOLDLOCK)
                       WHERE ControlID=@ControlID AND UGPN=@UGPN AND MfgPN=@MfgPN AND DateCode=@DateCode AND ISNULL(OriginQty,0)>0)
            THROW 51031, N'Không tìm thấy bản ghi tồn kho khớp ControlID/UGPN/MfgPN/DateCode.', 1;
        INSERT dbo.ComponentID_DateExpire_Log
        (ControlID,ComponentID,UGPN,MfgPN,Old_ExDate,Old_Expire,New_ExDate,New_Expire,UpdateBy,Reason,Old_MSL,New_MSL)
        SELECT CONVERT(INT,c.ControlID),w.ComponentID,c.UGPN,c.MfgPN,c.Ex_DateCode,c.DateExpire,@ExDate,@NewExpire,@Actor,@AuditReason,c.MSL,c.MSL
        FROM dbo.ComponentIDController_WH c
        LEFT JOIN dbo.ComponentID_tbl_WH w ON w.ControllID=c.ControlID
        WHERE c.ControlID=@ControlID
          AND (ISNULL(c.Ex_DateCode,CONVERT(DATE,'19000101',112))<>@ExDate OR ISNULL(c.DateExpire,CONVERT(DATE,'19000101',112))<>@NewExpire);
        UPDATE dbo.ComponentIDController_WH
           SET Ex_DateCode=@ExDate,DateExpire=@NewExpire,UpdateBy=@Actor,UpdateDate=SYSDATETIME()
         WHERE ControlID=@ControlID AND (ISNULL(Ex_DateCode,CONVERT(DATE,'19000101',112))<>@ExDate OR ISNULL(DateExpire,CONVERT(DATE,'19000101',112))<>@NewExpire);
        DECLARE @RowsUpdated INT=@@ROWCOUNT;
        COMMIT TRANSACTION;
        SELECT @RowsUpdated AS RowsUpdated;
    END TRY
    BEGIN CATCH
        IF XACT_STATE()<>0 ROLLBACK TRANSACTION;
        THROW;
    END CATCH;
END;
GO

ALTER PROCEDURE dbo.Get_date_expire_EXchange
    @DateCode NVARCHAR(40),
    @PN NVARCHAR(100),
    @MfgPN NVARCHAR(100) = NULL
AS
BEGIN
    SET NOCOUNT ON;
    DECLARE @ExDate DATE=dbo.fn_ComponentID_ParseDateCode(@DateCode,@MfgPN);
    IF @ExDate IS NULL
        THROW 51032, N'DateCode không hợp lệ; không thể tính ngày hiệu lực.', 1;
    DECLARE @ShelfLife INT, @MSLLevel NVARCHAR(50);
    SELECT TOP (1)
        @ShelfLife=shelflife,
        @MSLLevel=msllevel
    FROM [172.16.1.26\UGHNSQL1].[WI].[dbo].[TblPNDetail]
    WHERE UnigenPN=CONVERT(NCHAR(50),LTRIM(RTRIM(@PN)))
      AND (@MfgPN IS NULL OR MfgPN=CONVERT(NCHAR(50),LTRIM(RTRIM(@MfgPN))))
    ORDER BY DateLog DESC;
    DECLARE @ExpireDate DATE=DATEADD(DAY,CASE WHEN @ShelfLife IS NULL OR @ShelfLife=0 OR NULLIF(LTRIM(RTRIM(@MSLLevel)),N'') IS NULL THEN 3600 ELSE @ShelfLife END,@ExDate);
    SELECT @ExDate AS EX_datecode,@ExpireDate AS Expriredate,@ShelfLife AS ShelfLife,@MfgPN AS MfgPN;
END;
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
        i.Ex_DateCode,
        c.DateExpire AS Old_Expire,
        c.Ex_DateCode AS Old_ExDate,
        c.MSL AS Old_MSL,
        DATEADD
        (
            DAY,
            CASE WHEN p.ShelfLife IS NULL OR p.ShelfLife=0
                       OR NULLIF(LTRIM(RTRIM(p.msllevel)),N'') IS NULL
                 THEN 3600 ELSE p.ShelfLife END,
            i.Ex_DateCode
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
    WHERE i.Ex_DateCode IS NOT NULL;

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


--ALTER  proc [dbo].[p_InsertNewComponent1]
--@NoOfPackages int, 
--@QtyPerPackage int,
--@PO nvarchar(20),
--@UGPN nvarchar(40),
--@MfgPN nVARCHAR(50), 
--@Mfger nVARCHAR(50), 
--@LotCode nVARCHAR(40),
--@DateCode nVARCHAR(40),
--@FirmWareVersion nVARCHAR(20),
--@UserName nVARCHAR(20),
--@Loc Nvarchar(40),
--@ParentComponentID Nvarchar(50) ,
--@COO Nvarchar(50) ,
--@TIER Nvarchar(50),
--@Receipt_num Nvarchar(50),
--@MSL   Nvarchar(50) ,
--@DESC   Nvarchar(400)  ,
--@Vendor   Nvarchar(500),
--@DEV int
--as
--set nocount on 

----if   charindex('MSL',@Receipt_num ,0) >0
----set @MSL =@Receipt_num 



--Declare @YWeek Nvarchar(20)
--set @YWeek= dbo.[YearOfWeek]  (GetDate())
--Declare @MaxSN as int 
--Select @MaxSN=max(Endsn)  from  dbo.ComponentIDController   where YWeek=@YWeek
--If @MaxSN is NULL  set @MaxSN=0


---- Generate Start No. and End No.
--Declare  @SnEnd int
--Declare  @SnStart int 
--declare @ESDS int
--set @ESDS = 0
--declare @None_InSpection int
--set @None_InSpection = 0


--Set @SnEnd =@MaxSN+ @NoOfPackages
--Set @SnStart=@MaxSN+1


--if @SnEnd>65535
--Begin
--RAISERROR (N'ConponentID is over maxmiun range for this week', -- Message text.
--           10, -- Severity,
--           1, -- State,
--           N'number', -- First argument.
--           5); -- Second argument.
--return
--End
------******************************-------------
----jerry add data for new table whs
--declare @chk int =(select LEN(@DateCode))
--declare @EX_datecode date
----declare @numric_chk int =(select isnumeric(@DateCode))
--if(@chk=4) and isnumeric(@DateCode) =1
--begin
--declare @Years nvarchar(10)=(SELECT  SUBSTRING( @DateCode, 1, 2) )
--declare @Week_Numbers int =(SELECT  SUBSTRING( @DateCode, 3, 2))

--declare @Week_Number nvarchar(10), @Year nvarchar(10)
-- declare @Year_Start_Day date, @Week_Day date
--select @Week_Number =@Week_Numbers,@Year =@Years

--select @Year_Start_Day = cast(@Year as nvarchar(4)) + '0101'
--select @Week_Day =  dateadd(wk, cast(@Week_Number as int), @Year_Start_Day)
----select @Week_Day =  dateadd(wk, @Week_Number, @Year_Start_Day)

--select @EX_datecode =(select dateadd(dd, 1 - datepart(weekday, @Week_Day), @Week_Day) as EX_DateCode)
--end
--else 
--begin
--select @EX_datecode=@DateCode
--end
----------------
------Cong ngay thang expire date
----declare @ShelfLife int
----select @ShelfLife=(SELECT top 1 shelflife FROM [172.16.1.26\UGHNSQL1].[WI].[dbo].[TblPNDetail] where UnigenPN=@UGPN order by DateLog desc )

--set @ESDS = (select top 1 CONVERT(int, ESDS) FROM [172.16.1.26\UGHNSQL1].[WI].[dbo].[TblPNDetail] where UnigenPN=@UGPN and MfgPN =@MfgPN order by DateLog desc)
--set @None_InSpection = (select top 1 CONVERT(int, None_InSpection) FROM [172.16.1.26\UGHNSQL1].[WI].[dbo].[TblPNDetail] where UnigenPN=@UGPN and MfgPN =@MfgPN order by DateLog desc)

--declare @ShelfLife int
--declare @msllevel nvarchar(50)
--select @msllevel=(SELECT top 1 msllevel FROM [172.16.1.26\UGHNSQL1].[WI].[dbo].[TblPNDetail] where UnigenPN=@UGPN and MfgPN =@MfgPN order by DateLog desc )
--if @msllevel !='' or @msllevel is not null
--begin
-----select @ShelfLife=(SELECT top 1 shelflife FROM [172.16.1.26\UGHNSQL1].[WI].[dbo].[tblMslLevel] where msllevel=@msllevel  )
--select @ShelfLife=(SELECT top 1 shelflife FROM [172.16.1.26\UGHNSQL1].[WI].[dbo].[TblPNDetail] where UnigenPN=@UGPN and MfgPN =@MfgPN order by DateLog desc  )
--end
--else
--begin
--select @ShelfLife=0
--end



--declare @Plusdate date
--if @ShelfLife =0 or @ShelfLife is null
--begin
--select @Plusdate=(SELECT DATEADD(day, 3600,@EX_datecode))
--end
--else
--begin
--select @Plusdate=(SELECT DATEADD(day, @ShelfLife,@EX_datecode))
--end
------------------Kiem tra dc có over so với hien tai hay khong)
--if @DEV=0
--   begin
--	declare @value int
--	select @value= (SELECT DATEDIFF(day,getdate() , @Plusdate) )
--	if( @value <=0)
--	begin
--	RAISERROR (N'Kiểm tra lại datecode của PN này đã hết hạn', -- Message text.
--				   16, -- Severity.
--				   1 -- State.
--				   );
--	end

--end
----------------Kiem tra dc có over so với hien tai hay khong)
----declare @value int
----select @value= (SELECT DATEDIFF(day,getdate() , @Plusdate) )
----if( @value <=5)
----begin
----RAISERROR (N'Kiểm tra lại datecode của PN này đã hết hạn', -- Message text.
----               16, -- Severity.
----               1 -- State.
----               );
----end

-------end cong ngay thang
------******************************-------------



--declare @ControlID int

----Insert into ComponentIDController (NoOfPackages, StartSN, EndSN, QtyPerPackage, PO, UGPN, MfgPN, Mfger, LotCode, DateCode, FirmWareVersion, YWeek, UserName, StorageLoc, ParentComponentID, COO,TIER,Receipt_num  ) 
----Values  (@NoOfPackages, @SnStart, @SnEnd, @QtyPerPackage, @PO, @UGPN, @MfgPN, @Mfger, @LotCode, @DateCode, @FirmWareVersion, @YWeek, @UserName, @Loc, @ParentComponentID ,@COO,@TIER,@Receipt_num ) 


----select @ControlID=SCOPE_IDENTITY()


----generate Sn Based On @SnStar, @SnEnd
--Declare @ErrorMsg Nvarchar (30)
--Declare @TestSN Nvarchar(11)
--Declare @TSN Nvarchar(20)
--declare @cnt int 
--set @cnt = @SnStart
--		While @cnt  <= @SnEnd   ---loop
--		begin 

		
--		--declare @ControlID int

--		Insert into ComponentIDController (NoOfPackages, StartSN, EndSN, QtyPerPackage, PO, UGPN, MfgPN, Mfger, LotCode, DateCode, FirmWareVersion, YWeek, UserName, StorageLoc, ParentComponentID, COO,TIER,Receipt_num, MSL, [Description],[VENDOR], ESDS, None_InSpection) 
--		Values  (@NoOfPackages, @SnStart, @SnEnd, @QtyPerPackage, @PO, @UGPN, @MfgPN, @Mfger, @LotCode, @DateCode, @FirmWareVersion, @YWeek, @UserName, @Loc, @ParentComponentID ,@COO,@TIER,@Receipt_num,@MSL,@DESC ,@Vendor, @ESDS, @None_InSpection) 


--		select @ControlID=SCOPE_IDENTITY()

--		set @TSN  = [dbo].[ComponentID] (@QtyPerPackage , @cnt)
--		if not exists (select [ControllID] from [dbo].[ComponentID_tbl] where ControllID=@ControlID)
--		begin
--		 Insert into  dbo.ComponentID_tbl (ComponentID, ControllID)
--		 Values (@TSN, @ControlID)
--		end



--		set @cnt = @cnt + 1

--		end


----jerry add new--
--declare @ControlID_WH int

----Insert into ComponentIDController_WH (NoOfPackages, StartSN, EndSN, QtyPerPackage, PO, UGPN, MfgPN, Mfger, LotCode, DateCode, FirmWareVersion, YWeek, UserName, StorageLoc, ParentComponentID, COO,TIER,Receipt_num,Ex_DateCode,DateExpire,OriginQty) 
----Values  (@NoOfPackages, @SnStart, @SnEnd, @QtyPerPackage, @PO, @UGPN, @MfgPN, @Mfger, @LotCode, @DateCode, @FirmWareVersion, @YWeek, @UserName, @Loc, @ParentComponentID ,@COO,@TIER,@Receipt_num,@EX_datecode,@Plusdate,0 ) 


----select @ControlID_WH=SCOPE_IDENTITY()

------add OriginQty and process it when it change qty------------
--Declare @OriginQty int


--Declare @TSN_WH Nvarchar(20)
--declare @cnt_wh int 
--set @cnt_wh = @SnStart
--		While @cnt_wh  <= @SnEnd   ---loop
--			begin 

--			--declare @ControlID_WH int
		


--			Insert into ComponentIDController_WH (NoOfPackages, StartSN, EndSN, QtyPerPackage, PO, UGPN, MfgPN, Mfger, LotCode, DateCode, FirmWareVersion, YWeek, UserName, StorageLoc, ParentComponentID, COO,TIER,Receipt_num,Ex_DateCode,DateExpire,OriginQty, MSL, [Description],[VENDOR], ESDS, None_InSpection) 
--			Values  (@NoOfPackages, @SnStart, @SnEnd, @QtyPerPackage, @PO, @UGPN, @MfgPN, @Mfger, @LotCode, @DateCode, @FirmWareVersion, @YWeek, @UserName, @Loc, @ParentComponentID ,@COO,@TIER,@Receipt_num,@EX_datecode,@Plusdate,0,@MSL,@DESC ,@Vendor, @ESDS, @None_InSpection) 


--			select @ControlID_WH=SCOPE_IDENTITY()

--			set @TSN_WH  = [dbo].[ComponentID] (@QtyPerPackage , @cnt_wh)



--		if not exists (select [ControllID] from [dbo].[ComponentID_tbl_WH] where ControllID=@ControlID_WH)
--		begin
--			Insert into  dbo.ComponentID_tbl_WH (ComponentID, ControllID)
--			Values (@TSN_WH, @ControlID_WH)


			
--		end
			

--			--UPdate Origin Qty-----
--			update [dbo].[ComponentIDController_WH] set OriginQty =@QtyPerPackage where ControlID=@ControlID_WH --and ParentComponentID is null
--			-----end update qty---

--			----insert history from product-------
--			if (@ParentComponentID <> '' or @ParentComponentID <> null)
--			begin
--			insert into [dbo].[tblHistory_FromProduct] values (@ParentComponentID,@TSN_WH,@QtyPerPackage,getdate())

--			----History return product
--			Insert into tblReturn_Product (NoOfPackages, StartSN, EndSN, QtyPerPackage, PO, UGPN, MfgPN, Mfger, LotCode, DateCode, FirmWareVersion, YWeek, UserName, StorageLoc, ParentComponentID, COO,TIER,Receipt_num,Ex_DateCode,DateExpire,OriginQty, MSL, [Description],[VENDOR],ComponentID) 
--			Values  (@NoOfPackages, @SnStart, @SnEnd, @QtyPerPackage, @PO, @UGPN, @MfgPN, @Mfger, @LotCode, @DateCode, @FirmWareVersion, @YWeek, @UserName, @Loc, @ParentComponentID ,@COO,@TIER,@Receipt_num,@EX_datecode,@Plusdate,@QtyPerPackage,@MSL,@DESC ,@Vendor,@TSN_WH ) 



--			end 
--			-------------end-----------

--			set @cnt_wh = @cnt_wh + 1
--		end
----end jerry----
--declare @ControlID_Temp int
----delete temp
--delete Temp_ComponentIDController 

--	Insert into Temp_ComponentIDController (NoOfPackages, StartSN, EndSN, QtyPerPackage, PO, UGPN, MfgPN, Mfger, LotCode, DateCode, FirmWareVersion, YWeek, UserName, StorageLoc, ParentComponentID, COO,TIER,Receipt_num,MSL, [Description],[VENDOR], ESDS, None_InSpection) 
--		Values  (@NoOfPackages, @SnStart, @SnEnd, @QtyPerPackage, @PO, @UGPN, @MfgPN, @Mfger, @LotCode, @DateCode, @FirmWareVersion, @YWeek, @UserName, @Loc, @ParentComponentID ,@COO,@TIER,@Receipt_num,@MSL,@DESC ,@Vendor, @ESDS, @None_InSpection) 


--select @ControlID_Temp=SCOPE_IDENTITY()

----Declare @ErrorMsg Nvarchar (30)
----Declare @TestSN Nvarchar(11)
--Declare @TSN_temp Nvarchar(20)
--declare @cnt_temp int 
--set @cnt_temp = @SnStart

--delete Temp_ComponentID
--		While @cnt_temp  <= @SnEnd   ---loop
--		begin 

--		set @TSN_temp  = [dbo].[ComponentID] (@QtyPerPackage , @cnt_temp)
	

--        Insert into  dbo.Temp_ComponentID (ComponentID, ControllID)
--		Values (@TSN_temp, @ControlID_Temp)


--		set @cnt_temp = @cnt_temp + 1

--		end





-----Get Infor to printing lable--------
--SELECT        dbo.Temp_ComponentID.ComponentID, dbo.Temp_ComponentIDController.QtyPerPackage, dbo.Temp_ComponentIDController.UGPN,
--dbo.Temp_ComponentIDController.LotCode, dbo.Temp_ComponentIDController.StorageLoc, dbo.Temp_ComponentIDController.MfgPN,
--dbo.Temp_ComponentIDController.DateCode, dbo.Temp_ComponentIDController.TIER,dbo.Temp_ComponentIDController.Receipt_num,
--dbo.Temp_ComponentIDController.FirmWareVersion,isnull(dbo.Temp_ComponentIDController.MSL,'')  MSL, Temp_ComponentIDController.[Description],
--Temp_ComponentIDController.[VENDOR], dbo.Temp_ComponentIDController.ESDS, dbo.Temp_ComponentIDController.None_InSpection
--FROM            dbo.Temp_ComponentID INNER JOIN
--                         dbo.Temp_ComponentIDController ON dbo.Temp_ComponentID.ControllID = dbo.Temp_ComponentIDController.ControlID
--WHERE     (dbo.Temp_ComponentID.ControllID = @ControlID_Temp)

		

----SELECT        dbo.ComponentID_tbl.ComponentID, dbo.ComponentIDController.QtyPerPackage, dbo.ComponentIDController.UGPN, dbo.ComponentIDController.LotCode, 
----                         dbo.ComponentIDController.StorageLoc, dbo.ComponentIDController.MfgPN, dbo.ComponentIDController.DateCode, dbo.ComponentIDController.TIER
----FROM            dbo.ComponentID_tbl INNER JOIN
----                         dbo.ComponentIDController ON dbo.ComponentID_tbl.ControllID = dbo.ComponentIDController.ControlID
----WHERE     (dbo.ComponentID_tbl.ControllID = @ControlID)





--------------------------Jerry modify 19/1/2026--------------------------


ALTER PROC [dbo].[p_InsertNewComponent1]
    @NoOfPackages      int,
    @QtyPerPackage     int,
    @PO                nvarchar(20),
    @UGPN              nvarchar(40),
    @MfgPN             nvarchar(50),
    @Mfger             nvarchar(50),
    @LotCode           nvarchar(40),
    @DateCode          nvarchar(40),
    @FirmWareVersion   nvarchar(20),
    @UserName          nvarchar(20),
    @Loc               nvarchar(40),
    @ParentComponentID nvarchar(50),
    @COO               nvarchar(50),
    @TIER              nvarchar(50),
    @Receipt_num       nvarchar(50),
    @MSL               nvarchar(50),
    @DESC              nvarchar(400),
    @Vendor            nvarchar(500),
    @DEV               int,
	@Area            nvarchar(20)

AS
BEGIN
    SET NOCOUNT ON;
    SET XACT_ABORT ON;

    DECLARE
        @YWeek           nvarchar(20),
        @MaxSN           int,
        @SnStart         int,
        @SnEnd           int,
        @ESDS            int = 0,
        @None_InSpection int = 0,
        @EX_datecode     date,
        @ShelfLife       int,
        @msllevel        nvarchar(50),
        @Plusdate        date;

    BEGIN TRY
        BEGIN TRAN;

        /* 1) Khoá chống trùng SN theo YWeek */
        SET @YWeek = dbo.[YearOfWeek](GETDATE());

        SELECT @MaxSN = MAX(EndSN)
        FROM dbo.ComponentIDController WITH (UPDLOCK, HOLDLOCK)
        WHERE YWeek = @YWeek;

        IF @MaxSN IS NULL SET @MaxSN = 0;

        SET @SnStart = @MaxSN + 1;
        SET @SnEnd   = @MaxSN + @NoOfPackages;

        IF @SnEnd > 65535
            RAISERROR (N'ConponentID is over maxmiun range for this week', 16, 1);

        /* 2) DateCode is parsed by the shared ISO + UHAN week-53 hybrid parser. Invalid values are rejected. */
        SET @EX_datecode = dbo.fn_ComponentID_ParseDateCode(@DateCode,@MfgPN);

        IF @EX_datecode IS NULL
            THROW 51001, N'DateCode không hợp lệ. Dùng YYWW theo ISO + ngoại lệ tuần 53 UHAN hoặc ngày yyyy-MM-dd / yyyymmdd.', 1;

        /* 3) Lấy ESDS/None_InSpection/msllevel/shelflife 1 lần */
        SELECT TOP (1)
            @ESDS            = TRY_CONVERT(int, ESDS),
            @None_InSpection = TRY_CONVERT(int, None_InSpection),
            @msllevel        = msllevel,
            @ShelfLife       = shelflife
        FROM [172.16.1.26\UGHNSQL1].[WI].[dbo].[TblPNDetail]
        WHERE UnigenPN = CONVERT(NCHAR(50), LTRIM(RTRIM(@UGPN)))
          AND MfgPN    = CONVERT(NCHAR(50), LTRIM(RTRIM(@MfgPN)))
        ORDER BY DateLog DESC;

        IF @ESDS IS NULL SET @ESDS = 0;
        IF @None_InSpection IS NULL SET @None_InSpection = 0;

        IF (ISNULL(LTRIM(RTRIM(@msllevel)), N'') = N'')
            SET @ShelfLife = 0;

        IF @ShelfLife IS NULL OR @ShelfLife = 0
            SET @Plusdate = DATEADD(DAY, 3600, @EX_datecode);
        ELSE
            SET @Plusdate = DATEADD(DAY, @ShelfLife, @EX_datecode);

        /* 4) Chặn hết hạn khi DEV=0 */
        IF @DEV = 0 AND DATEDIFF(DAY, GETDATE(), @Plusdate) <= 0
            RAISERROR (N'Kiểm tra lại datecode của PN này đã hết hạn', 16, 1);

        /* ============================================================
           5) TẠO CONTROLLID THEO KIỂU SP CŨ:
              - Mỗi package => 1 row Controller + 1 row ComponentID_tbl
              - ControllID trong tbl(_WH) sẽ KHÔNG trùng
           ============================================================ */

        CREATE TABLE #Map
        (
            n            int NOT NULL PRIMARY KEY,
            ControlID    int NOT NULL,
            ControlID_WH int NOT NULL
        );

        ;WITH N AS
        (
            SELECT TOP (@NoOfPackages)
                   ROW_NUMBER() OVER (ORDER BY (SELECT NULL)) - 1 AS n
            FROM sys.all_objects a CROSS JOIN sys.all_objects b
        )
        SELECT n INTO #N FROM N;

        DECLARE @n int;

        DECLARE cur CURSOR LOCAL FAST_FORWARD FOR
            SELECT n FROM #N ORDER BY n;

        OPEN cur;
        FETCH NEXT FROM cur INTO @n;

        WHILE @@FETCH_STATUS = 0
        BEGIN
            DECLARE @sn int = @SnStart + @n;

            /* Controller (main) - 1 row/package */
            INSERT INTO dbo.ComponentIDController
            (
                NoOfPackages, StartSN, EndSN, QtyPerPackage, PO, UGPN, MfgPN, Mfger, LotCode,
                DateCode, FirmWareVersion, YWeek, UserName, StorageLoc, ParentComponentID, COO,
                TIER, Receipt_num, MSL, [Description], [VENDOR], ESDS, None_InSpection
            )
            VALUES
            (
                1, @sn, @sn, @QtyPerPackage, @PO, @UGPN, @MfgPN, @Mfger, @LotCode,
                @DateCode, @FirmWareVersion, @YWeek, @UserName, @Loc, @ParentComponentID, @COO,
                @TIER, @Receipt_num, @MSL, @DESC, @Vendor, @ESDS, @None_InSpection
            );

            DECLARE @cid int = SCOPE_IDENTITY();

            INSERT INTO dbo.ComponentID_tbl (ComponentID, ControllID)
            VALUES (dbo.[ComponentID](@QtyPerPackage, @sn), @cid);

            /* Controller_WH - 1 row/package */
            INSERT INTO dbo.ComponentIDController_WH
            (
                NoOfPackages, StartSN, EndSN, QtyPerPackage, PO, UGPN, MfgPN, Mfger, LotCode,
                DateCode, FirmWareVersion, YWeek, UserName, StorageLoc, ParentComponentID, COO,
                TIER, Receipt_num, Ex_DateCode, DateExpire, OriginQty,
                MSL, [Description], [VENDOR], ESDS, None_InSpection,Area
            )
            VALUES
            (
                1, @sn, @sn, @QtyPerPackage, @PO, @UGPN, @MfgPN, @Mfger, @LotCode,
                @DateCode, @FirmWareVersion, @YWeek, @UserName, @Loc, @ParentComponentID, @COO,
                @TIER, @Receipt_num, @EX_datecode, @Plusdate, 0,
                @MSL, @DESC, @Vendor, @ESDS, @None_InSpection,@Area
            );

            DECLARE @cid_wh int = SCOPE_IDENTITY();

		
            INSERT INTO dbo.ComponentID_tbl_WH (ComponentID, ControllID)
            VALUES (dbo.[ComponentID](@QtyPerPackage, @sn), @cid_wh);

            /* Map để trả output + history/return */
            INSERT INTO #Map(n, ControlID, ControlID_WH)
            VALUES (@n, @cid, @cid_wh);


				UPDATE dbo.ComponentIDController_WH
			SET OriginQty = @QtyPerPackage
			WHERE ControlID = @cid_wh;

            /* History/Return product nếu có ParentComponentID */
            IF NULLIF(LTRIM(RTRIM(@ParentComponentID)), N'') IS NOT NULL
            BEGIN
                DECLARE @comp nvarchar(20) = dbo.[ComponentID](@QtyPerPackage, @sn);

                INSERT INTO dbo.tblHistory_FromProduct
                VALUES (@ParentComponentID, @comp, @QtyPerPackage, GETDATE());

                INSERT INTO dbo.tblReturn_Product
                (
                    NoOfPackages, StartSN, EndSN, QtyPerPackage, PO, UGPN, MfgPN, Mfger, LotCode,
                    DateCode, FirmWareVersion, YWeek, UserName, StorageLoc, ParentComponentID, COO,
                    TIER, Receipt_num, Ex_DateCode, DateExpire, OriginQty,
                    MSL, [Description], [VENDOR], ComponentID
                )
                VALUES
                (
                    1, @sn, @sn, @QtyPerPackage, @PO, @UGPN, @MfgPN, @Mfger, @LotCode,
                    @DateCode, @FirmWareVersion, @YWeek, @UserName, @Loc, @ParentComponentID, @COO,
                    @TIER, @Receipt_num, @EX_datecode, @Plusdate, @QtyPerPackage,
                    @MSL, @DESC, @Vendor, @comp
                );
            END

            FETCH NEXT FROM cur INTO @n;
        END

        CLOSE cur;
        DEALLOCATE cur;

        COMMIT;

        /* 6) Output cho in tem: giống cách VB/BarTender đang dùng */
        SELECT
            t.ComponentID,
            c.QtyPerPackage,
            c.UGPN,
            c.LotCode,
            c.StorageLoc,
            c.MfgPN,
            c.DateCode,
            c.TIER,
            c.Receipt_num,
            c.FirmWareVersion,
            ISNULL(c.MSL,'') AS MSL,
            c.[Description],
            c.[VENDOR],
            c.ESDS,
            c.None_InSpection
        FROM dbo.ComponentID_tbl t
        INNER JOIN dbo.ComponentIDController c
            ON t.ControllID = c.ControlID
        WHERE c.YWeek = @YWeek
          AND c.UGPN  = @UGPN
          AND c.MfgPN = @MfgPN
          AND c.StartSN BETWEEN @SnStart AND @SnEnd
        ORDER BY t.ComponentID;

    END TRY
    BEGIN CATCH
        IF @@TRANCOUNT > 0 ROLLBACK;

        DECLARE @ErrMsg nvarchar(2048) = ERROR_MESSAGE();
        RAISERROR(@ErrMsg, 16, 1);
        RETURN;
    END CATCH
END

GO


--ALTER  proc [dbo].[p_InsertNewComponent2]
--@NoOfPackages int, 
--@QtyPerPackage int,
--@PO nvarchar(20),
--@UGPN nvarchar(40),
--@MfgPN nVARCHAR(40), 
--@Mfger nVARCHAR(50), 
--@LotCode nVARCHAR(40),
--@DateCode nVARCHAR(40),
--@FirmWareVersion nVARCHAR(20),
--@UserName nVARCHAR(20),
--@Loc Nvarchar(40),
--@ParentComponentID Nvarchar(50) = null,
--@COO Nvarchar(50) = null,
--@TIER Nvarchar(50)  = null,
--@Receipt_num Nvarchar(50)  = null,
--@MSL   Nvarchar(50)  = null,
--@DESC   Nvarchar(400)  = null,
--@Vendor   Nvarchar(300)  = null
--as
--set nocount on 

--Declare @YWeek Nvarchar(20)
--set @YWeek= dbo.[YearOfWeek]  (GetDate())
--Declare @MaxSN as int 
--Select @MaxSN=max(Endsn)  from  dbo.ComponentIDController   where YWeek=@YWeek
--If @MaxSN is NULL  set @MaxSN=0




---- Generate Start No. and End No.
--Declare  @SnEnd int
--Declare  @SnStart int 
--declare @ESDS int
--set @ESDS = 0

--Set @SnEnd =@MaxSN+ @NoOfPackages
--Set @SnStart=@MaxSN+1


--if @SnEnd>65535
--Begin
--RAISERROR (N'ConponentID is over maxmiun range for this week', -- Message text.
--           10, -- Severity,
--           1, -- State,
--           N'number', -- First argument.
--           5); -- Second argument.
--return
--End

------******************************-------------
----jerry add data for new table whs
--declare @chk int =(select LEN(@DateCode))
--declare @EX_datecode date
----declare @numric_chk int =(select isnumeric(@DateCode))
--if(@chk=4) and isnumeric(@DateCode) =1
--begin
--declare @Years nvarchar(10)=(SELECT  SUBSTRING( @DateCode, 1, 2) )
--declare @Week_Numbers int =(SELECT  SUBSTRING( @DateCode, 3, 2))

--declare @Week_Number nvarchar(10), @Year nvarchar(10)
--declare @Year_Start_Day date, @Week_Day date
--select @Week_Number =@Week_Numbers,@Year =@Years
--select @Year_Start_Day = cast(@Year as nvarchar(4)) + '0101'
--select @Week_Day =  dateadd(wk, cast(@Week_Number as int), @Year_Start_Day)
----select @Week_Day =  dateadd(wk, @Week_Number, @Year_Start_Day)
--select @EX_datecode =(select dateadd(dd, 1 - datepart(weekday, @Week_Day), @Week_Day) as EX_DateCode)
--end
--else 
--begin
--select @EX_datecode=@DateCode
--end
----------------
------Cong ngay thang exprire date
--declare @ShelfLife int

--set @ESDS = (select top 1 CONVERT(int, ESDS) FROM [172.16.1.26\UGHNSQL1].[WI].[dbo].[TblPNDetail] where UnigenPN=@UGPN and MfgPN =@MfgPN order by DateLog desc)
--declare @msllevel nvarchar(50)
--select @msllevel=(SELECT top 1 msllevel FROM [172.16.1.26\UGHNSQL1].[WI].[dbo].[TblPNDetail] where UnigenPN=@UGPN  and MfgPN =@MfgPN order by DateLog desc )
--if @msllevel !='' or @msllevel is not null
--begin
----select @ShelfLife=(SELECT top 1 shelflife FROM [172.16.1.26\UGHNSQL1].[WI].[dbo].[tblMslLevel] where msllevel=@msllevel  )
--select @ShelfLife=(SELECT top 1 shelflife FROM [172.16.1.26\UGHNSQL1].[WI].[dbo].[TblPNDetail] where UnigenPN=@UGPN  and MfgPN =@MfgPN order by DateLog desc  )
--end
--else
--begin
--select @ShelfLife=0
--end

--declare @Plusdate date

--if @ShelfLife =0 or @ShelfLife is null
--begin
--select @Plusdate=(SELECT DATEADD(day, 3600,@EX_datecode))
--end
--else
--begin
--select @Plusdate=(SELECT DATEADD(day, @ShelfLife,@EX_datecode))
--end

-------end cong ngay thang
------******************************-------------



--declare @ControlID int

--Insert into ComponentIDController (NoOfPackages, StartSN, EndSN, QtyPerPackage, PO, UGPN, MfgPN, Mfger, LotCode, DateCode, FirmWareVersion, YWeek, UserName, StorageLoc, ParentComponentID, COO,TIER,Receipt_num, MSL, [Description],[VENDOR], ESDS) 
--Values  (@NoOfPackages, @SnStart, @SnEnd, @QtyPerPackage, @PO, @UGPN, @MfgPN, @Mfger, @LotCode, @DateCode, @FirmWareVersion, @YWeek, @UserName, @Loc, @ParentComponentID ,@COO,@TIER,@Receipt_num,@MSL,@DESC ,@Vendor, @ESDS) 


--select @ControlID=SCOPE_IDENTITY()
----generate Sn Based On @SnStar, @SnEnd
--Declare @ErrorMsg Nvarchar (30)
--Declare @TestSN Nvarchar(11)
--Declare @TSN Nvarchar(20)
--declare @cnt int 
--set @cnt = @SnStart
--		While @cnt  <= @SnEnd   ---loop
--		begin 	
--		--declare @ControlID int

--		--Insert into ComponentIDController (NoOfPackages, StartSN, EndSN, QtyPerPackage, PO, UGPN, MfgPN, Mfger, LotCode, DateCode, FirmWareVersion, YWeek, UserName, StorageLoc, ParentComponentID, COO,TIER,Receipt_num  ) 
--		--Values  (@NoOfPackages, @SnStart, @SnEnd, @QtyPerPackage, @PO, @UGPN, @MfgPN, @Mfger, @LotCode, @DateCode, @FirmWareVersion, @YWeek, @UserName, @Loc, @ParentComponentID ,@COO,@TIER,@Receipt_num ) 

--		--select @ControlID=SCOPE_IDENTITY()

--		set @TSN  = [dbo].[ComponentID] (@QtyPerPackage , @cnt)
	
--	    if not exists (select [ControllID] from [dbo].[ComponentID_tbl] where ControllID=@ControlID)
--		begin
--		      Insert into  dbo.ComponentID_tbl (ComponentID, ControllID)
--			  Values (@TSN, @ControlID)
--		end
--		set @cnt = @cnt + 1
--		end


----jerry add new--
--declare @ControlID_WH int

--Insert into ComponentIDController_WH (NoOfPackages, StartSN, EndSN, QtyPerPackage, PO, UGPN, MfgPN, Mfger, LotCode, DateCode, FirmWareVersion, YWeek, UserName, StorageLoc, ParentComponentID, COO,TIER,Receipt_num,Ex_DateCode,DateExpire,OriginQty, MSL, [Description],[VENDOR], ESDS) 
--Values  (@NoOfPackages, @SnStart, @SnEnd, @QtyPerPackage, @PO, @UGPN, @MfgPN, @Mfger, @LotCode, @DateCode, @FirmWareVersion, @YWeek, @UserName, @Loc, @ParentComponentID ,@COO,@TIER,@Receipt_num,@EX_datecode,@Plusdate,0,@MSL,@DESC ,@Vendor, @ESDS) 


--select @ControlID_WH=SCOPE_IDENTITY()

------add OriginQty and process it when it change qty------------
--Declare @OriginQty int
--Declare @TSN_WH Nvarchar(20)
--declare @cnt_wh int 
--set @cnt_wh = @SnStart
--		While @cnt_wh  <= @SnEnd   ---loop
--			begin 

--			set @TSN_WH  = [dbo].[ComponentID] (@QtyPerPackage , @cnt_wh)
--			if not exists (select [ControllID] from [dbo].[ComponentID_tbl_WH] where ControllID=@ControlID_WH)
--			begin
--				Insert into  dbo.ComponentID_tbl_WH (ComponentID, ControllID)
--				Values (@TSN_WH, @ControlID_WH)
--			end
		

--			--UPdate Origin Qty-----
--			update [dbo].[ComponentIDController_WH] set OriginQty =@QtyPerPackage where ControlID=@ControlID_WH and ParentComponentID is null
--			-----end update qty---
--			set @cnt_wh = @cnt_wh + 1
--		end
----end jerry----

--SELECT	dbo.ComponentID_tbl_WH.ComponentID, dbo.ComponentIDController_WH.QtyPerPackage, dbo.ComponentIDController_WH.UGPN,
--		dbo.ComponentIDController_WH.LotCode, dbo.ComponentIDController_WH.StorageLoc, dbo.ComponentIDController_WH.MfgPN,
--		dbo.ComponentIDController_WH.DateCode, dbo.ComponentIDController_WH.TIER,dbo.ComponentIDController_WH.Receipt_num,
--		dbo.ComponentIDController_WH.FirmWareVersion,isnull(dbo.ComponentIDController_WH.MSL,'') MSL,ComponentIDController_WH.[VENDOR],
--		dbo.ComponentIDController_WH.ESDS, dbo.ComponentIDController_WH.None_InSpection
--FROM            dbo.ComponentID_tbl_WH INNER JOIN
--                         dbo.ComponentIDController_WH ON dbo.ComponentID_tbl_WH.ControllID = dbo.ComponentIDController_WH.ControlID
--WHERE     (dbo.ComponentID_tbl_WH.ControllID = @ControlID_WH)


---------------------Jerry Modify 19/1/2026------------------------------


--ALTER  proc [dbo].[p_InsertNewComponent1_]
--@NoOfPackages int, 
--@QtyPerPackage int,
--@PO nvarchar(20),
--@UGPN nvarchar(40),
--@MfgPN nVARCHAR(40), 
--@Mfger nVARCHAR(50), 
--@LotCode nVARCHAR(40),
--@DateCode nVARCHAR(40),
--@FirmWareVersion nVARCHAR(20),
--@UserName nVARCHAR(20),
--@Loc Nvarchar(40),
--@ParentComponentID Nvarchar(50) = null,
--@COO Nvarchar(50) = null,
--@TIER Nvarchar(50)  = null,
--@Receipt_num Nvarchar(50)  = null,
--@MSL   Nvarchar(50)  = null,
--@DESC   Nvarchar(400)  = null,
--@Vendor   Nvarchar(500)  = null,
--@DEV int
--as
--set nocount on 

--if   charindex('MSL',@Receipt_num ,0) >0
--set @MSL =@Receipt_num 



--Declare @YWeek Nvarchar(20)
--set @YWeek= dbo.[YearOfWeek]  (GetDate())
--Declare @MaxSN as int 
--Select @MaxSN=max(Endsn)  from  dbo.ComponentIDController   where YWeek=@YWeek
--If @MaxSN is NULL  set @MaxSN=0




---- Generate Start No. and End No.
--Declare  @SnEnd int
--Declare  @SnStart int 

--Set @SnEnd =@MaxSN+ @NoOfPackages
--Set @SnStart=@MaxSN+1


--if @SnEnd>65535
--Begin
--RAISERROR (N'ConponentID is over maxmiun range for this week', -- Message text.
--           10, -- Severity,
--           1, -- State,
--           N'number', -- First argument.
--           5); -- Second argument.
--return
--End
------******************************-------------
----jerry add data for new table whs
--declare @chk int =(select LEN(@DateCode))
--declare @EX_datecode date
----declare @numric_chk int =(select isnumeric(@DateCode))
--if(@chk=4) and isnumeric(@DateCode) =1
--begin
--declare @Years nvarchar(10)=(SELECT  SUBSTRING( @DateCode, 1, 2) )
--declare @Week_Numbers int =(SELECT  SUBSTRING( @DateCode, 3, 2))

--declare @Week_Number nvarchar(10), @Year nvarchar(10)
-- declare @Year_Start_Day date, @Week_Day date
--select @Week_Number =@Week_Numbers,@Year =@Years

--select @Year_Start_Day = cast(@Year as nvarchar(4)) + '0101'
--select @Week_Day =  dateadd(wk, cast(@Week_Number as int), @Year_Start_Day)
----select @Week_Day =  dateadd(wk, @Week_Number, @Year_Start_Day)

--select @EX_datecode =(select dateadd(dd, 1 - datepart(weekday, @Week_Day), @Week_Day) as EX_DateCode)
--end
--else 
--begin
--select @EX_datecode=@DateCode
--end
----------------
------Cong ngay thang expire date
----declare @ShelfLife int
----select @ShelfLife=(SELECT top 1 shelflife FROM [172.16.1.26\UGHNSQL1].[WI].[dbo].[TblPNDetail] where UnigenPN=@UGPN order by DateLog desc )


--declare @ShelfLife int
--declare @msllevel nvarchar(50)
--select @msllevel=(SELECT top 1 msllevel FROM [172.16.1.26\UGHNSQL1].[WI].[dbo].[TblPNDetail] where UnigenPN=@UGPN and MfgPN =@MfgPN order by DateLog desc )
--if @msllevel !='' or @msllevel is not null
--begin
-----select @ShelfLife=(SELECT top 1 shelflife FROM [172.16.1.26\UGHNSQL1].[WI].[dbo].[tblMslLevel] where msllevel=@msllevel  )
--select @ShelfLife=(SELECT top 1 shelflife FROM [172.16.1.26\UGHNSQL1].[WI].[dbo].[TblPNDetail] where UnigenPN=@UGPN and MfgPN =@MfgPN order by DateLog desc  )
--end
--else
--begin
--select @ShelfLife=0
--end



--declare @Plusdate date
--if @ShelfLife =0 or @ShelfLife is null
--begin
--select @Plusdate=(SELECT DATEADD(day, 3600,@EX_datecode))
--end
--else
--begin
--select @Plusdate=(SELECT DATEADD(day, @ShelfLife,@EX_datecode))
--end

------------------Kiem tra dc có over so với hien tai hay khong)
--if @DEV=0
--   begin
--	declare @value int
--	select @value= (SELECT DATEDIFF(day,getdate() , @Plusdate) )
--	if( @value <=0)
--	begin
--	RAISERROR (N'Kiểm tra lại datecode của PN này đã hết hạn', -- Message text.
--				   16, -- Severity.
--				   1 -- State.
--				   );
--	end

--end

-------end cong ngay thang
------******************************-------------



--declare @ControlID int

----Insert into ComponentIDController (NoOfPackages, StartSN, EndSN, QtyPerPackage, PO, UGPN, MfgPN, Mfger, LotCode, DateCode, FirmWareVersion, YWeek, UserName, StorageLoc, ParentComponentID, COO,TIER,Receipt_num  ) 
----Values  (@NoOfPackages, @SnStart, @SnEnd, @QtyPerPackage, @PO, @UGPN, @MfgPN, @Mfger, @LotCode, @DateCode, @FirmWareVersion, @YWeek, @UserName, @Loc, @ParentComponentID ,@COO,@TIER,@Receipt_num ) 


----select @ControlID=SCOPE_IDENTITY()


----generate Sn Based On @SnStar, @SnEnd
--Declare @ErrorMsg Nvarchar (30)
--Declare @TestSN Nvarchar(11)
--Declare @TSN Nvarchar(20)
--declare @cnt int 
--set @cnt = @SnStart
--		While @cnt  <= @SnEnd   ---loop
--		begin 

		
--		--declare @ControlID int

--		Insert into ComponentIDController (NoOfPackages, StartSN, EndSN, QtyPerPackage, PO, UGPN, MfgPN, Mfger, LotCode, DateCode, FirmWareVersion, YWeek, UserName, StorageLoc, ParentComponentID, COO,TIER,Receipt_num, MSL, [Description],[VENDOR]   ) 
--		Values  (@NoOfPackages, @SnStart, @SnEnd, @QtyPerPackage, @PO, @UGPN, @MfgPN, @Mfger, @LotCode, @DateCode, @FirmWareVersion, @YWeek, @UserName, @Loc, @ParentComponentID ,@COO,@TIER,@Receipt_num,@MSL,@DESC ,@Vendor ) 


--		select @ControlID=SCOPE_IDENTITY()

--		set @TSN  = [dbo].[ComponentID] (@QtyPerPackage , @cnt)
--		if not exists (select [ControllID] from [dbo].[ComponentID_tbl] where ControllID=@ControlID)
--		begin
--		 Insert into  dbo.ComponentID_tbl (ComponentID, ControllID)
--		 Values (@TSN, @ControlID)
--		end



--		set @cnt = @cnt + 1

--		end


----jerry add new--
--declare @ControlID_WH int

----Insert into ComponentIDController_WH (NoOfPackages, StartSN, EndSN, QtyPerPackage, PO, UGPN, MfgPN, Mfger, LotCode, DateCode, FirmWareVersion, YWeek, UserName, StorageLoc, ParentComponentID, COO,TIER,Receipt_num,Ex_DateCode,DateExpire,OriginQty) 
----Values  (@NoOfPackages, @SnStart, @SnEnd, @QtyPerPackage, @PO, @UGPN, @MfgPN, @Mfger, @LotCode, @DateCode, @FirmWareVersion, @YWeek, @UserName, @Loc, @ParentComponentID ,@COO,@TIER,@Receipt_num,@EX_datecode,@Plusdate,0 ) 


----select @ControlID_WH=SCOPE_IDENTITY()

------add OriginQty and process it when it change qty------------
--Declare @OriginQty int


--Declare @TSN_WH Nvarchar(20)
--declare @cnt_wh int 
--set @cnt_wh = @SnStart
--		While @cnt_wh  <= @SnEnd   ---loop
--			begin 

--			--declare @ControlID_WH int

--			Insert into ComponentIDController_WH (NoOfPackages, StartSN, EndSN, QtyPerPackage, PO, UGPN, MfgPN, Mfger, LotCode, DateCode, FirmWareVersion, YWeek, UserName, StorageLoc, ParentComponentID, COO,TIER,Receipt_num,Ex_DateCode,DateExpire,OriginQty, MSL, [Description],[VENDOR]) 
--			Values  (@NoOfPackages, @SnStart, @SnEnd, @QtyPerPackage, @PO, @UGPN, @MfgPN, @Mfger, @LotCode, @DateCode, @FirmWareVersion, @YWeek, @UserName, @Loc, @ParentComponentID ,@COO,@TIER,@Receipt_num,@EX_datecode,@Plusdate,0,@MSL,@DESC ,@Vendor ) 


--			select @ControlID_WH=SCOPE_IDENTITY()

--			set @TSN_WH  = [dbo].[ComponentID] (@QtyPerPackage , @cnt_wh)
--		if not exists (select [ControllID] from [dbo].[ComponentID_tbl_WH] where ControllID=@ControlID_WH)
--		begin
--			Insert into  dbo.ComponentID_tbl_WH (ComponentID, ControllID)
--			Values (@TSN_WH, @ControlID_WH)
--		end
			

--			--UPdate Origin Qty-----
--			update [dbo].[ComponentIDController_WH] set OriginQty =@QtyPerPackage where ControlID=@ControlID_WH --and ParentComponentID is null
--			-----end update qty---

--			----insert history from product-------
--			if (@ParentComponentID <> '' or @ParentComponentID <> null)
--			begin
--			insert into [dbo].[tblHistory_FromProduct] values (@ParentComponentID,@TSN_WH,@QtyPerPackage,getdate())

--			----History return product
--			Insert into tblReturn_Product (NoOfPackages, StartSN, EndSN, QtyPerPackage, PO, UGPN, MfgPN, Mfger, LotCode, DateCode, FirmWareVersion, YWeek, UserName, StorageLoc, ParentComponentID, COO,TIER,Receipt_num,Ex_DateCode,DateExpire,OriginQty, MSL, [Description],[VENDOR],ComponentID) 
--			Values  (@NoOfPackages, @SnStart, @SnEnd, @QtyPerPackage, @PO, @UGPN, @MfgPN, @Mfger, @LotCode, @DateCode, @FirmWareVersion, @YWeek, @UserName, @Loc, @ParentComponentID ,@COO,@TIER,@Receipt_num,@EX_datecode,@Plusdate,@QtyPerPackage,@MSL,@DESC ,@Vendor,@TSN_WH ) 



--			end 
--			-------------end-----------

--			set @cnt_wh = @cnt_wh + 1
--		end
----end jerry----
--declare @ControlID_Temp int
----delete temp
--delete Temp_ComponentIDController 

--	Insert into Temp_ComponentIDController (NoOfPackages, StartSN, EndSN, QtyPerPackage, PO, UGPN, MfgPN, Mfger, LotCode, DateCode, FirmWareVersion, YWeek, UserName, StorageLoc, ParentComponentID, COO,TIER,Receipt_num,MSL, [Description],[VENDOR]  ) 
--		Values  (@NoOfPackages, @SnStart, @SnEnd, @QtyPerPackage, @PO, @UGPN, @MfgPN, @Mfger, @LotCode, @DateCode, @FirmWareVersion, @YWeek, @UserName, @Loc, @ParentComponentID ,@COO,@TIER,@Receipt_num,@MSL,@DESC ,@Vendor ) 


--select @ControlID_Temp=SCOPE_IDENTITY()

----Declare @ErrorMsg Nvarchar (30)
----Declare @TestSN Nvarchar(11)
--Declare @TSN_temp Nvarchar(20)
--declare @cnt_temp int 
--set @cnt_temp = @SnStart

--delete Temp_ComponentID
--		While @cnt_temp  <= @SnEnd   ---loop
--		begin 

--		set @TSN_temp  = [dbo].[ComponentID] (@QtyPerPackage , @cnt_temp)
	

--        Insert into  dbo.Temp_ComponentID (ComponentID, ControllID)
--		Values (@TSN_temp, @ControlID_Temp)


--		set @cnt_temp = @cnt_temp + 1

--		end





-----Get Infor to printing lable--------
--SELECT        dbo.Temp_ComponentID.ComponentID, dbo.Temp_ComponentIDController.QtyPerPackage, dbo.Temp_ComponentIDController.UGPN, dbo.Temp_ComponentIDController.LotCode, 
--                         dbo.Temp_ComponentIDController.StorageLoc, dbo.Temp_ComponentIDController.MfgPN, dbo.Temp_ComponentIDController.DateCode, dbo.Temp_ComponentIDController.TIER,dbo.Temp_ComponentIDController.Receipt_num,dbo.Temp_ComponentIDController.FirmWareVersion,isnull(dbo.Temp_ComponentIDController.MSL,'')  MSL, Temp_ComponentIDController.[Description],Temp_ComponentIDController.[VENDOR]
--FROM            dbo.Temp_ComponentID INNER JOIN
--                         dbo.Temp_ComponentIDController ON dbo.Temp_ComponentID.ControllID = dbo.Temp_ComponentIDController.ControlID
--WHERE     (dbo.Temp_ComponentID.ControllID = @ControlID_Temp)

		

----SELECT        dbo.ComponentID_tbl.ComponentID, dbo.ComponentIDController.QtyPerPackage, dbo.ComponentIDController.UGPN, dbo.ComponentIDController.LotCode, 
----                         dbo.ComponentIDController.StorageLoc, dbo.ComponentIDController.MfgPN, dbo.ComponentIDController.DateCode, dbo.ComponentIDController.TIER
----FROM            dbo.ComponentID_tbl INNER JOIN
----                         dbo.ComponentIDController ON dbo.ComponentID_tbl.ControllID = dbo.ComponentIDController.ControlID
----WHERE     (dbo.ComponentID_tbl.ControllID = @ControlID)










-----------------------------------Jerry modify 19/1/2026----------------------------------



ALTER PROC [dbo].[p_InsertNewComponent1_]
    @NoOfPackages      int,
    @QtyPerPackage     int,
    @PO                nvarchar(20),
    @UGPN              nvarchar(40),
    @MfgPN             nvarchar(40),
    @Mfger             nvarchar(50),
    @LotCode           nvarchar(40),
    @DateCode          nvarchar(40),
    @FirmWareVersion   nvarchar(20),
    @UserName          nvarchar(20),
    @Loc               nvarchar(40),
    @ParentComponentID nvarchar(50) = NULL,
    @COO               nvarchar(50) = NULL,
    @TIER              nvarchar(50) = NULL,
    @Receipt_num       nvarchar(50) = NULL,
    @MSL               nvarchar(50) = NULL,
    @DESC              nvarchar(400) = NULL,
    @Vendor            nvarchar(500) = NULL,
    @DEV               int,
	@Area            nvarchar(20)
AS
BEGIN
    SET NOCOUNT ON;
    SET XACT_ABORT ON;

    /* Receipt_num có chứa 'MSL' thì lấy làm MSL */
    IF CHARINDEX('MSL', @Receipt_num, 1) > 0
        SET @MSL = @Receipt_num;

    DECLARE
        @YWeek         nvarchar(20),
        @MaxSN         int,
        @SnStart       int,
        @SnEnd         int,
        @EX_datecode   date,
        @ShelfLife     int,
        @msllevel      nvarchar(50),
        @Plusdate      date,
        @ControlID     int,
        @ControlID_WH  int,
        @ControlID_Temp int;

    SET @YWeek = dbo.[YearOfWeek](GETDATE());

    BEGIN TRY
        BEGIN TRAN;

        /* 1) Cấp dải SN có khóa để tránh trùng tuần */
        SELECT @MaxSN = MAX(EndSN)
        FROM dbo.ComponentIDController WITH (UPDLOCK, HOLDLOCK)
        WHERE YWeek = @YWeek;

        IF @MaxSN IS NULL SET @MaxSN = 0;

        SET @SnStart = @MaxSN + 1;
        SET @SnEnd   = @MaxSN + @NoOfPackages;

        IF @SnEnd > 65535
        BEGIN
            RAISERROR (N'ConponentID is over maxmiun range for this week', 16, 1);
        END

        /* 2) Use the shared ISO + UHAN week-53 hybrid parser; reject invalid DateCode rather than substituting today. */
        SET @EX_datecode = dbo.fn_ComponentID_ParseDateCode(@DateCode,@MfgPN);
        IF @EX_datecode IS NULL
            THROW 51001, N'DateCode không hợp lệ. Dùng YYWW theo ISO week hoặc ngày yyyy-MM-dd / yyyymmdd.', 1;

        /* 3) Lấy msllevel/shelflife từ linked server 1 lần */
        SELECT TOP (1)
            @msllevel  = msllevel,
            @ShelfLife = shelflife
        FROM [172.16.1.26\UGHNSQL1].[WI].[dbo].[TblPNDetail]
        WHERE UnigenPN = @UGPN
          AND MfgPN    = @MfgPN
        ORDER BY DateLog DESC;

        /* Sửa điều kiện sai của code cũ: dùng OR sẽ luôn đúng */
        IF (ISNULL(LTRIM(RTRIM(@msllevel)), N'') = N'')
            SET @ShelfLife = 0;

        IF @ShelfLife IS NULL OR @ShelfLife = 0
            SET @Plusdate = DATEADD(DAY, 3600, @EX_datecode);
        ELSE
            SET @Plusdate = DATEADD(DAY, @ShelfLife, @EX_datecode);

        /* 4) Chặn hết hạn nếu DEV=0 */
        IF @DEV = 0
        BEGIN
            DECLARE @value int;
            SELECT @value = DATEDIFF(DAY, GETDATE(), @Plusdate);
            IF (@value <= 0)
            BEGIN
                RAISERROR (N'Kiểm tra lại datecode của PN này đã hết hạn', 16, 1);
            END
        END

        /* 5) Insert ComponentIDController 1 lần */
        INSERT INTO dbo.ComponentIDController
        (
            NoOfPackages, StartSN, EndSN, QtyPerPackage, PO, UGPN, MfgPN, Mfger, LotCode,
            DateCode, FirmWareVersion, YWeek, UserName, StorageLoc, ParentComponentID, COO,
            TIER, Receipt_num, MSL, [Description], [VENDOR]
        )
        VALUES
        (
            @NoOfPackages, @SnStart, @SnEnd, @QtyPerPackage, @PO, @UGPN, @MfgPN, @Mfger, @LotCode,
            @DateCode, @FirmWareVersion, @YWeek, @UserName, @Loc, @ParentComponentID, @COO,
            @TIER, @Receipt_num, @MSL, @DESC, @Vendor
        );

        SET @ControlID = SCOPE_IDENTITY();

        /* 6) Insert full list vào ComponentID_tbl (backup detail) */
        ;WITH N AS
        (
            SELECT TOP (@NoOfPackages)
                   ROW_NUMBER() OVER (ORDER BY (SELECT NULL)) - 1 AS n
            FROM sys.all_objects a
            CROSS JOIN sys.all_objects b
        ),
        S AS
        (
            SELECT
                n,
                TSN = dbo.[ComponentID](@QtyPerPackage, @SnStart + n)
            FROM N
        )
        INSERT INTO dbo.ComponentID_tbl (ComponentID, ControllID)
        SELECT s.TSN, @ControlID
        FROM S s
        WHERE NOT EXISTS
        (
            SELECT 1
            FROM dbo.ComponentID_tbl t
            WHERE t.ControllID = @ControlID
              AND t.ComponentID = s.TSN
        );

        /* 7) Insert ComponentIDController_WH 1 lần */
        INSERT INTO dbo.ComponentIDController_WH
        (
            NoOfPackages, StartSN, EndSN, QtyPerPackage, PO, UGPN, MfgPN, Mfger, LotCode,
            DateCode, FirmWareVersion, YWeek, UserName, StorageLoc, ParentComponentID, COO,
            TIER, Receipt_num, Ex_DateCode, DateExpire, OriginQty, MSL, [Description], [VENDOR],Area
        )
        VALUES
        (
            @NoOfPackages, @SnStart, @SnEnd, @QtyPerPackage, @PO, @UGPN, @MfgPN, @Mfger, @LotCode,
            @DateCode, @FirmWareVersion, @YWeek, @UserName, @Loc, @ParentComponentID, @COO,
            @TIER, @Receipt_num, @EX_datecode, @Plusdate, @QtyPerPackage, @MSL, @DESC, @Vendor,@Area
        );

        SET @ControlID_WH = SCOPE_IDENTITY();

        /* 8) Insert full list vào ComponentID_tbl_WH */
        ;WITH N AS
        (
            SELECT TOP (@NoOfPackages)
                   ROW_NUMBER() OVER (ORDER BY (SELECT NULL)) - 1 AS n
            FROM sys.all_objects a
            CROSS JOIN sys.all_objects b
        ),
        S AS
        (
            SELECT
                n,
                TSN = dbo.[ComponentID](@QtyPerPackage, @SnStart + n)
            FROM N
        )
        INSERT INTO dbo.ComponentID_tbl_WH (ComponentID, ControllID)
        SELECT s.TSN, @ControlID_WH
        FROM S s
        WHERE NOT EXISTS
        (
            SELECT 1
            FROM dbo.ComponentID_tbl_WH t
            WHERE t.ControllID = @ControlID_WH
              AND t.ComponentID = s.TSN
        );

        /* 9) History/Return_Product: chỉ chạy khi ParentComponentID có giá trị */
        IF (@ParentComponentID IS NOT NULL AND LTRIM(RTRIM(@ParentComponentID)) <> N'')
        BEGIN
            ;WITH N AS
            (
                SELECT TOP (@NoOfPackages)
                       ROW_NUMBER() OVER (ORDER BY (SELECT NULL)) - 1 AS n
                FROM sys.all_objects a
                CROSS JOIN sys.all_objects b
            ),
            S AS
            (
                SELECT TSN = dbo.[ComponentID](@QtyPerPackage, @SnStart + n)
                FROM N
            )
            INSERT INTO dbo.tblHistory_FromProduct
            SELECT @ParentComponentID, s.TSN, @QtyPerPackage, GETDATE()
            FROM S s;

            ;WITH N AS
            (
                SELECT TOP (@NoOfPackages)
                       ROW_NUMBER() OVER (ORDER BY (SELECT NULL)) - 1 AS n
                FROM sys.all_objects a
                CROSS JOIN sys.all_objects b
            ),
            S AS
            (
                SELECT TSN = dbo.[ComponentID](@QtyPerPackage, @SnStart + n)
                FROM N
            )
            INSERT INTO dbo.tblReturn_Product
            (
                NoOfPackages, StartSN, EndSN, QtyPerPackage, PO, UGPN, MfgPN, Mfger, LotCode,
                DateCode, FirmWareVersion, YWeek, UserName, StorageLoc, ParentComponentID, COO,
                TIER, Receipt_num, Ex_DateCode, DateExpire, OriginQty, MSL, [Description], [VENDOR],
                ComponentID
            )
            SELECT
                @NoOfPackages, @SnStart, @SnEnd, @QtyPerPackage, @PO, @UGPN, @MfgPN, @Mfger, @LotCode,
                @DateCode, @FirmWareVersion, @YWeek, @UserName, @Loc, @ParentComponentID, @COO,
                @TIER, @Receipt_num, @EX_datecode, @Plusdate, @QtyPerPackage, @MSL, @DESC, @Vendor,
                s.TSN
            FROM S s;
        END

        /* 10) TEMP tables: giữ hành vi như code anh đang chạy */
        DELETE dbo.Temp_ComponentIDController;
        DELETE dbo.Temp_ComponentID;

        INSERT INTO dbo.Temp_ComponentIDController
        (
            NoOfPackages, StartSN, EndSN, QtyPerPackage, PO, UGPN, MfgPN, Mfger, LotCode, DateCode,
            FirmWareVersion, YWeek, UserName, StorageLoc, ParentComponentID, COO, TIER, Receipt_num,
            MSL, [Description], [VENDOR]
        )
        VALUES
        (
            @NoOfPackages, @SnStart, @SnEnd, @QtyPerPackage, @PO, @UGPN, @MfgPN, @Mfger, @LotCode, @DateCode,
            @FirmWareVersion, @YWeek, @UserName, @Loc, @ParentComponentID, @COO, @TIER, @Receipt_num,
            @MSL, @DESC, @Vendor
        );

        SET @ControlID_Temp = SCOPE_IDENTITY();

        ;WITH N AS
        (
            SELECT TOP (@NoOfPackages)
                   ROW_NUMBER() OVER (ORDER BY (SELECT NULL)) - 1 AS n
            FROM sys.all_objects a
            CROSS JOIN sys.all_objects b
        ),
        S AS
        (
            SELECT TSN = dbo.[ComponentID](@QtyPerPackage, @SnStart + n)
            FROM N
        )
        INSERT INTO dbo.Temp_ComponentID (ComponentID, ControllID)
        SELECT s.TSN, @ControlID_Temp
        FROM S s;

        COMMIT;

        /* 11) Output in label giữ nguyên format */
        SELECT
            t.ComponentID,
            c.QtyPerPackage,
            c.UGPN,
            c.LotCode,
            c.StorageLoc,
            c.MfgPN,
            c.DateCode,
            c.TIER,
            c.Receipt_num,
            c.FirmWareVersion,
            ISNULL(c.MSL,'') AS MSL,
            c.[Description],
            c.[VENDOR]
        FROM dbo.Temp_ComponentID t
        INNER JOIN dbo.Temp_ComponentIDController c
            ON t.ControllID = c.ControlID
        WHERE t.ControllID = @ControlID_Temp;

    END TRY
    BEGIN CATCH
        IF @@TRANCOUNT > 0 ROLLBACK;

        DECLARE
            @ErrMsg nvarchar(2048) = ERROR_MESSAGE(),
            @ErrSev int = ERROR_SEVERITY(),
            @ErrSta int = ERROR_STATE();

        RAISERROR(@ErrMsg, @ErrSev, @ErrSta);
        RETURN;
    END CATCH
END

GO

ALTER PROC [dbo].[p_InsertNewComponent2]
    @NoOfPackages       int,
    @QtyPerPackage      int,
    @PO                 nvarchar(20),
    @UGPN               nvarchar(40),
    @MfgPN              nvarchar(40),
    @Mfger              nvarchar(50),
    @LotCode            nvarchar(40),
    @DateCode           nvarchar(40),
    @FirmWareVersion    nvarchar(20),
    @UserName           nvarchar(20),
    @Loc                nvarchar(40),
    @ParentComponentID  nvarchar(50) = NULL,
    @COO                nvarchar(50) = NULL,
    @TIER               nvarchar(50) = NULL,
    @Receipt_num        nvarchar(50) = NULL,
    @MSL                nvarchar(50) = NULL,
    @DESC               nvarchar(400) = NULL,
    @Vendor             nvarchar(300) = NULL,
	@Area				nvarchar(20)=NULL
AS
BEGIN
    SET NOCOUNT ON;
    SET XACT_ABORT ON;

    DECLARE
        @YWeek            nvarchar(20),
        @MaxSN            int,
        @SnStart          int,
        @SnEnd            int,
        @EX_datecode      date,
        @Plusdate         date,
        @ESDS             int = 0,
        @None_InSpection  int = 0,
        @msllevel         nvarchar(50),
        @ShelfLife        int;

    BEGIN TRY
        BEGIN TRAN;

        /* 0) Validate cơ bản */
        IF @NoOfPackages IS NULL OR @NoOfPackages <= 0
            RAISERROR(N'@NoOfPackages must be > 0', 16, 1);

        IF @QtyPerPackage IS NULL OR @QtyPerPackage <= 0
            RAISERROR(N'@QtyPerPackage must be > 0', 16, 1);

        /* 1) Cấp dải SN có khóa chống trùng */
        SET @YWeek = dbo.[YearOfWeek](GETDATE());

        SELECT @MaxSN = MAX(EndSN)
        FROM dbo.ComponentIDController WITH (UPDLOCK, HOLDLOCK)
        WHERE YWeek = @YWeek;

        IF @MaxSN IS NULL SET @MaxSN = 0;

        SET @SnStart = @MaxSN + 1;
        SET @SnEnd   = @MaxSN + @NoOfPackages;

        IF @SnEnd > 65535
            RAISERROR (N'ComponentID is over maximum range for this week', 16, 1);

        /* 2) DateCode is parsed by the shared ISO + UHAN week-53 hybrid parser. Invalid values are rejected. */
        SET @EX_datecode = dbo.fn_ComponentID_ParseDateCode(@DateCode,@MfgPN);

        IF @EX_datecode IS NULL
            THROW 51001, N'DateCode không hợp lệ. Dùng YYWW theo ISO week hoặc ngày yyyy-MM-dd / yyyymmdd.', 1;

        /* 3) Lấy ESDS/None_InSpection/msllevel/shelflife 1 lần */
        SELECT TOP (1)
            @ESDS            = TRY_CONVERT(int, ESDS),
            @None_InSpection = TRY_CONVERT(int, None_InSpection),
            @msllevel        = msllevel,
            @ShelfLife       = shelflife
        FROM [172.16.1.26\UGHNSQL1].[WI].[dbo].[TblPNDetail]
        WHERE UnigenPN = @UGPN
          AND MfgPN    = @MfgPN
        ORDER BY DateLog DESC;

        IF @ESDS IS NULL SET @ESDS = 0;
        IF @None_InSpection IS NULL SET @None_InSpection = 0;

        IF (ISNULL(LTRIM(RTRIM(@msllevel)), N'') = N'')
            SET @ShelfLife = 0;

        SET @Plusdate =
            CASE WHEN @ShelfLife IS NULL OR @ShelfLife = 0
                 THEN DATEADD(DAY, 3600, @EX_datecode)
                 ELSE DATEADD(DAY, @ShelfLife, @EX_datecode)
            END;

        /* 4) Map theo từng tem: Sn + ComponentID */
        DECLARE @Map TABLE
        (
            Sn           int           NOT NULL PRIMARY KEY,
            ComponentID  nvarchar(20)  NOT NULL,
            ControlID_BK int           NULL,
            ControlID_WH int           NULL
        );

        ;WITH N AS
        (
            SELECT TOP (@NoOfPackages)
                   ROW_NUMBER() OVER (ORDER BY (SELECT NULL)) - 1 AS n
            FROM sys.all_objects a
            CROSS JOIN sys.all_objects b
        )
        INSERT INTO @Map(Sn, ComponentID)
        SELECT
            @SnStart + n,
            dbo.[ComponentID](@QtyPerPackage, @SnStart + n)
        FROM N;

        /* 5) Insert BK Controller: 1 row/tem, OUTPUT StartSN để map ControlID */
        DECLARE @OutBK TABLE (StartSN int NOT NULL PRIMARY KEY, ControlID int NOT NULL);

        INSERT INTO dbo.ComponentIDController
        (
            NoOfPackages, StartSN, EndSN, QtyPerPackage, PO, UGPN, MfgPN, Mfger, LotCode,
            DateCode, FirmWareVersion, YWeek, UserName, StorageLoc, ParentComponentID,
            COO, TIER, Receipt_num, MSL, [Description], [VENDOR], ESDS, None_InSpection
        )
        OUTPUT inserted.StartSN, inserted.ControlID INTO @OutBK(StartSN, ControlID)
        SELECT
            1,
            m.Sn,
            m.Sn,
            @QtyPerPackage, @PO, @UGPN, @MfgPN, @Mfger, @LotCode,
            @DateCode, @FirmWareVersion, @YWeek, @UserName, @Loc, @ParentComponentID,
            @COO, @TIER, @Receipt_num, @MSL, @DESC, @Vendor, @ESDS, @None_InSpection
        FROM @Map m;

        UPDATE m
        SET m.ControlID_BK = o.ControlID
        FROM @Map m
        INNER JOIN @OutBK o ON o.StartSN = m.Sn;

        INSERT INTO dbo.ComponentID_tbl (ComponentID, ControllID)
        SELECT m.ComponentID, m.ControlID_BK
        FROM @Map m;

        /* 6) Insert WH Controller: 1 row/tem, OUTPUT StartSN để map ControlID */
        DECLARE @OutWH TABLE (StartSN int NOT NULL PRIMARY KEY, ControlID int NOT NULL);

        INSERT INTO dbo.ComponentIDController_WH
        (
            NoOfPackages, StartSN, EndSN, QtyPerPackage, PO, UGPN, MfgPN, Mfger, LotCode,
            DateCode, FirmWareVersion, YWeek, UserName, StorageLoc, ParentComponentID,
            COO, TIER, Receipt_num, Ex_DateCode, DateExpire, OriginQty,
            MSL, [Description], [VENDOR], ESDS, None_InSpection,Area
        )
        OUTPUT inserted.StartSN, inserted.ControlID INTO @OutWH(StartSN, ControlID)
        SELECT
            1,
            m.Sn,
            m.Sn,
            @QtyPerPackage, @PO, @UGPN, @MfgPN, @Mfger, @LotCode,
            @DateCode, @FirmWareVersion, @YWeek, @UserName, @Loc, @ParentComponentID,
            @COO, @TIER, @Receipt_num, @EX_datecode, @Plusdate, 0,
            @MSL, @DESC, @Vendor, @ESDS, @None_InSpection,@Area
        FROM @Map m;

        UPDATE m
        SET m.ControlID_WH = o.ControlID
        FROM @Map m
        INNER JOIN @OutWH o ON o.StartSN = m.Sn;

        INSERT INTO dbo.ComponentID_tbl_WH (ComponentID, ControllID)
        SELECT m.ComponentID, m.ControlID_WH
        FROM @Map m;

        COMMIT;

        /* 7) Output schema cố định cho VB/BarTender: không thiếu cột, không lệch */
        SELECT
            m.ComponentID                                  AS ComponentID,
            @QtyPerPackage                                 AS QtyPerPackage,
            ISNULL(@UGPN, N'')                             AS UGPN,
            ISNULL(@LotCode, N'')                          AS LotCode,
            ISNULL(@Loc, N'')                              AS StorageLoc,
            ISNULL(@MfgPN, N'')                            AS MfgPN,
            ISNULL(@DateCode, N'')                         AS DateCode,
            ISNULL(@TIER, N'')                             AS TIER,
            ISNULL(@Receipt_num, N'')                      AS Receipt_num,
            ISNULL(@FirmWareVersion, N'')                  AS FirmWareVersion,
            ISNULL(@MSL, N'')                              AS MSL,
            ISNULL(@DESC, N'')                             AS [Description],
            ISNULL(@Vendor, N'')                           AS [VENDOR],
			 ISNULL(@COO, N'')                              AS COO, 
            ISNULL(@ESDS, 0)                               AS ESDS,
            ISNULL(@None_InSpection, 0)                    AS None_InSpection,
			ISNULL(@Area, N'')                             AS Area 
        FROM @Map m
        ORDER BY m.Sn;

    END TRY
    BEGIN CATCH
        IF @@TRANCOUNT > 0 ROLLBACK;

        DECLARE @ErrMsg nvarchar(2048) = ERROR_MESSAGE();
        RAISERROR(@ErrMsg, 16, 1);
        RETURN;
    END CATCH
END

GO
