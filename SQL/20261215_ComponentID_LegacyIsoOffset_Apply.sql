/*
    CONTROLLED APPLY - LEGACY DATEFIRST OFFSET TO ISO YYWW
    DO NOT RUN until the matching Preview script has been reviewed and approved.

    Exact expected candidate count from the 2026-12-15 read-only scan: 54,402.
    The script aborts if the candidate set has changed.

    It changes only Ex_DateCode and DateExpire for rows satisfying ALL:
      - OriginQty > 0
      - valid four-digit ISO YYWW
      - current Ex_DateCode = calculated ISO Monday + 7 days
      - UpdateBy IS NULL and UpdateDate IS NULL
      - no DateExpire audit history for this ControlID
      - DateExpire >= current Ex_DateCode

    Both date fields move back 7 days, preserving the existing shelf-life interval.
    Every changed row is written to ComponentID_DateExpire_Log in the same transaction.
*/
USE [UnigenTrax];
GO
SET NOCOUNT ON;
SET XACT_ABORT ON;

DECLARE @RowsExpected INT=54402;
DECLARE @RowsAudited INT=0;
DECLARE @RowsUpdated INT=0;
DECLARE @Actor NVARCHAR(100)=LEFT(SUSER_SNAME(),100);
DECLARE @Reason NVARCHAR(400)=N'Normalize legacy DATEFIRST-dependent YYWW calculation to ISO week; shift Ex_DateCode and DateExpire by -7 days while preserving shelf-life interval.';

IF OBJECT_ID('tempdb..#LegacyIsoCandidates') IS NOT NULL DROP TABLE #LegacyIsoCandidates;

;WITH A AS
(
    SELECT
        c.ControlID,w.ComponentID,c.UGPN,c.MfgPN,c.DateCode,
        c.Ex_DateCode AS Old_ExDate,c.DateExpire AS Old_Expire,
        c.OriginQty,c.MSL AS Old_MSL,
        TRY_CONVERT(INT,LEFT(LTRIM(RTRIM(c.DateCode)),2)) AS YY,
        TRY_CONVERT(INT,RIGHT(LTRIM(RTRIM(c.DateCode)),2)) AS WW
    FROM dbo.ComponentIDController_WH c
    LEFT JOIN dbo.ComponentID_tbl_WH w ON w.ControllID=c.ControlID
    WHERE ISNULL(c.OriginQty,0)>0
      AND c.UpdateBy IS NULL AND c.UpdateDate IS NULL
      AND c.DateExpire IS NOT NULL AND c.Ex_DateCode IS NOT NULL
      AND c.DateExpire>=c.Ex_DateCode
      AND LEN(LTRIM(RTRIM(c.DateCode)))=4
      AND c.DateCode NOT LIKE '%[^0-9]%'
      AND NOT EXISTS
      (
          SELECT 1 FROM dbo.ComponentID_DateExpire_Log l
          WHERE l.ControlID=TRY_CONVERT(INT,c.ControlID)
      )
), D AS
(
    SELECT *,DATEFROMPARTS(2000+YY,1,4) AS Jan4
    FROM A WHERE YY BETWEEN 0 AND 99 AND WW BETWEEN 1 AND 53
), P AS
(
    SELECT *,
        DATEADD(DAY,1-((DATEDIFF(DAY,CONVERT(DATE,'19000101',112),Jan4)%7)+1),Jan4) AS Week1Monday
    FROM D
), E AS
(
    SELECT *,DATEADD(DAY,(WW-1)*7,Week1Monday) AS ExpectedExDate
    FROM P
), V AS
(
    SELECT * FROM E
    WHERE YEAR(DATEADD(DAY,3,ExpectedExDate))=2000+YY
      AND DATEPART(ISO_WEEK,ExpectedExDate)=WW
)
SELECT
    ControlID,ComponentID,UGPN,MfgPN,DateCode,OriginQty,Old_MSL,
    Old_ExDate,Old_Expire,ExpectedExDate AS New_ExDate,
    DATEADD(DAY,-7,Old_Expire) AS New_Expire
INTO #LegacyIsoCandidates
FROM V
WHERE DATEDIFF(DAY,ExpectedExDate,Old_ExDate)=7;

IF (SELECT COUNT(*) FROM #LegacyIsoCandidates)<>@RowsExpected
    THROW 51100,N'Candidate count is no longer 54,402. No production data was changed; rerun Preview and review.',1;

IF EXISTS(SELECT 1 FROM #LegacyIsoCandidates WHERE TRY_CONVERT(INT,ControlID) IS NULL)
    THROW 51101,N'ControlID cannot be represented in Audit table. No production data was changed.',1;

IF EXISTS(SELECT 1 FROM #LegacyIsoCandidates WHERE New_Expire<New_ExDate OR New_Expire IS NULL)
    THROW 51102,N'Proposed dates are invalid. No production data was changed.',1;

BEGIN TRY
    BEGIN TRANSACTION;

    -- Concurrency guard: abort if any candidate changed or acquired audit history after staging.
    IF EXISTS
    (
        SELECT 1
        FROM #LegacyIsoCandidates t
        INNER JOIN dbo.ComponentIDController_WH c WITH(UPDLOCK,HOLDLOCK)
            ON c.ControlID=t.ControlID
        WHERE ISNULL(c.OriginQty,0)<=0
           OR c.UpdateBy IS NOT NULL OR c.UpdateDate IS NOT NULL
           OR ISNULL(c.Ex_DateCode,CONVERT(DATE,'19000101',112))<>t.Old_ExDate
           OR ISNULL(c.DateExpire,CONVERT(DATE,'19000101',112))<>t.Old_Expire
           OR EXISTS
           (
               SELECT 1 FROM dbo.ComponentID_DateExpire_Log l
               WHERE l.ControlID=TRY_CONVERT(INT,c.ControlID)
           )
    )
        THROW 51103,N'At least one candidate changed after Preview. Entire operation rolled back.',1;

    INSERT dbo.ComponentID_DateExpire_Log
    (
        ControlID,ComponentID,UGPN,MfgPN,
        Old_ExDate,Old_Expire,New_ExDate,New_Expire,
        UpdateBy,Reason,Old_MSL,New_MSL
    )
    SELECT
        CONVERT(INT,ControlID),ComponentID,UGPN,MfgPN,
        Old_ExDate,Old_Expire,New_ExDate,New_Expire,
        @Actor,@Reason,Old_MSL,Old_MSL
    FROM #LegacyIsoCandidates;
    SET @RowsAudited=@@ROWCOUNT;

    UPDATE c
       SET c.Ex_DateCode=t.New_ExDate,
           c.DateExpire=t.New_Expire,
           c.UpdateBy=@Actor,
           c.UpdateDate=SYSDATETIME()
    FROM dbo.ComponentIDController_WH c
    INNER JOIN #LegacyIsoCandidates t ON t.ControlID=c.ControlID
    WHERE c.Ex_DateCode=t.Old_ExDate AND c.DateExpire=t.Old_Expire
      AND c.OriginQty>0;
    SET @RowsUpdated=@@ROWCOUNT;

    IF @RowsAudited<>@RowsExpected OR @RowsUpdated<>@RowsExpected
        THROW 51104,N'Audit/UPDATE row count mismatch. Entire operation rolled back.',1;

    COMMIT TRANSACTION;

    SELECT @RowsAudited AS RowsAudited,@RowsUpdated AS RowsUpdated,
           SUM(CONVERT(BIGINT,OriginQty)) AS QuantityAffected
    FROM #LegacyIsoCandidates;
END TRY
BEGIN CATCH
    IF XACT_STATE()<>0 ROLLBACK TRANSACTION;
    THROW;
END CATCH;

DROP TABLE #LegacyIsoCandidates;
GO
