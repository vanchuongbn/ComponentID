/*
    READ-ONLY PREVIEW - LEGACY DATEFIRST OFFSET TO ISO YYWW
    Database: UnigenTrax (MES 172.16.1.66)

    Candidate policy:
      - Active stock only (OriginQty > 0).
      - Four-digit numeric YYWW with a valid ISO week.
      - Current Ex_DateCode is exactly ISO week Monday + 7 days.
      - No row in ComponentID_DateExpire_Log for the ControlID.
      - UpdateBy and UpdateDate are both NULL (conservative subset).
      - DateExpire is present and not earlier than current Ex_DateCode.
    Proposed action:
      - Move Ex_DateCode back 7 days to ISO week Monday.
      - Move DateExpire back 7 days as well, preserving the existing shelf-life interval.
      - Do not change DateCode, OriginQty, MSL, ComponentID, or any other field.
    This script creates only a local temp table; it does not modify production tables.
*/
USE [UnigenTrax];
GO
SET NOCOUNT ON;

IF OBJECT_ID('tempdb..#LegacyIsoCandidates') IS NOT NULL DROP TABLE #LegacyIsoCandidates;

;WITH A AS
(
    SELECT
        c.ControlID,
        w.ComponentID,
        c.UGPN,
        c.MfgPN,
        c.DateCode,
        c.Ex_DateCode AS Old_ExDate,
        c.DateExpire AS Old_Expire,
        c.OriginQty,
        c.MSL AS Old_MSL,
        TRY_CONVERT(INT,LEFT(LTRIM(RTRIM(c.DateCode)),2)) AS YY,
        TRY_CONVERT(INT,RIGHT(LTRIM(RTRIM(c.DateCode)),2)) AS WW
    FROM dbo.ComponentIDController_WH c
    LEFT JOIN dbo.ComponentID_tbl_WH w ON w.ControllID=c.ControlID
    WHERE ISNULL(c.OriginQty,0)>0
      AND c.UpdateBy IS NULL
      AND c.UpdateDate IS NULL
      AND c.DateExpire IS NOT NULL
      AND c.Ex_DateCode IS NOT NULL
      AND c.DateExpire>=c.Ex_DateCode
      AND LEN(LTRIM(RTRIM(c.DateCode)))=4
      AND c.DateCode NOT LIKE '%[^0-9]%'
      AND NOT EXISTS
      (
          SELECT 1
          FROM dbo.ComponentID_DateExpire_Log l
          WHERE l.ControlID=TRY_CONVERT(INT,c.ControlID)
      )
), D AS
(
    SELECT *,DATEFROMPARTS(2000+YY,1,4) AS Jan4
    FROM A
    WHERE YY BETWEEN 0 AND 99 AND WW BETWEEN 1 AND 53
), P AS
(
    SELECT *,
        DATEADD(DAY,
            1-((DATEDIFF(DAY,CONVERT(DATE,'19000101',112),Jan4)%7)+1),
            Jan4) AS Week1Monday
    FROM D
), E AS
(
    SELECT *,DATEADD(DAY,(WW-1)*7,Week1Monday) AS ExpectedExDate
    FROM P
), V AS
(
    SELECT *
    FROM E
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

-- Summary: expected current baseline is 54,402 rows; recheck live values before any Apply.
SELECT
    COUNT_BIG(*) AS CandidateRows,
    SUM(CONVERT(BIGINT,OriginQty)) AS CandidateQuantity,
    COUNT(DISTINCT UGPN) AS DistinctUGPN,
    COUNT(DISTINCT MfgPN) AS DistinctMfgPN,
    MIN(Old_ExDate) AS MinOldExDate,
    MAX(Old_ExDate) AS MaxOldExDate,
    MIN(New_ExDate) AS MinNewExDate,
    MAX(New_ExDate) AS MaxNewExDate,
    MIN(Old_Expire) AS MinOldExpire,
    MAX(Old_Expire) AS MaxOldExpire
FROM #LegacyIsoCandidates;

-- Group by DateCode and part number for review.
SELECT
    UGPN,MfgPN,DateCode,
    COUNT_BIG(*) AS Records,
    SUM(CONVERT(BIGINT,OriginQty)) AS Quantity,
    MIN(Old_ExDate) AS OldExDate,
    MIN(New_ExDate) AS ProposedExDate,
    MIN(Old_Expire) AS OldExpire,
    MIN(New_Expire) AS ProposedExpire
FROM #LegacyIsoCandidates
GROUP BY UGPN,MfgPN,DateCode
ORDER BY UGPN,DateCode,MfgPN;

-- Representative rows.
SELECT TOP (100) *
FROM #LegacyIsoCandidates
ORDER BY ControlID DESC;

DROP TABLE #LegacyIsoCandidates;
GO
