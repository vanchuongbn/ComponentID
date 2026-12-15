/*
    READ-ONLY VALIDATION
    Run after the hardening migration. Safe to rerun.
*/
USE [UnigenTrax];
GO

DECLARE @DateCodeTests TABLE
(
    DateCode NVARCHAR(20) NOT NULL,
    Expected DATE NULL
);
INSERT INTO @DateCodeTests(DateCode,Expected)
VALUES
    (N'2435',CONVERT(DATE,'20240826',112)),
    (N'2548',CONVERT(DATE,'20251124',112)),
    (N'2549',CONVERT(DATE,'20251201',112)),
    (N'2153',NULL), -- ISO year 2021 has no week 53
    (N'2500',NULL),
    (N'2454',NULL);

SELECT
    DateCode,
    Expected,
    dbo.fn_ComponentID_ParseDateCode(DateCode) AS Actual,
    CASE WHEN dbo.fn_ComponentID_ParseDateCode(DateCode)=Expected
              OR (dbo.fn_ComponentID_ParseDateCode(DateCode) IS NULL AND Expected IS NULL)
         THEN N'PASS' ELSE N'FAIL' END AS TestResult
FROM @DateCodeTests
ORDER BY DateCode;

IF EXISTS
(
    SELECT 1
    FROM @DateCodeTests
    WHERE NOT
    (
        dbo.fn_ComponentID_ParseDateCode(DateCode)=Expected
        OR (dbo.fn_ComponentID_ParseDateCode(DateCode) IS NULL AND Expected IS NULL)
    )
)
    THROW 51050, N'fn_ComponentID_ParseDateCode failed one or more tests.', 1;

-- Confirm all active insert/recalculation paths use the shared parser.
SELECT
    o.name AS ModuleName,
    CASE WHEN m.definition LIKE N'%fn_ComponentID_ParseDateCode%'
         THEN N'PASS' ELSE N'FAIL' END AS SharedParserCheck,
    CASE WHEN m.definition LIKE N'%ComponentID_DateExpire_Log%'
         THEN N'Audit enabled / not required for insert path'
         ELSE N'Check audit scope' END AS AuditCheck
FROM sys.sql_modules m
JOIN sys.objects o ON o.object_id=m.object_id
WHERE o.name IN
(
    N'p_InsertNewComponent1',
    N'p_InsertNewComponent1_',
    N'p_InsertNewComponent2',
    N'p_Recalc_DateExpire_WH',
    N'p_UpdateDateExpire_Jerry',
    N'Get_date_expire_EXchange'
)
ORDER BY o.name;

-- No active stock row should retain the three known invalid date pairs.
SELECT
    UGPN, MfgPN, DateCode, Ex_DateCode, DateExpire,
    COUNT(*) AS Records,
    SUM(CONVERT(BIGINT,OriginQty)) AS Quantity
FROM dbo.ComponentIDController_WH
WHERE ISNULL(OriginQty,0)>0
  AND
  (
    (UGPN=N'PURET-12-0017-00' AND MfgPN=N'RC0402FR-071KL'
     AND DateCode=N'2435' AND Ex_DateCode='20261106' AND DateExpire='20261106')
    OR
    (UGPN=N'LUC-P21-KA3100-00' AND MfgPN=N'69-11-48667-PAD30G'
     AND DateCode=N'2549' AND Ex_DateCode='20301208' AND DateExpire='20301208')
    OR
    (UGPN=N'LUC-P21-KA3100-00' AND MfgPN=N'69-11-48667-PAD30G'
     AND DateCode=N'2548' AND Ex_DateCode='20301124' AND DateExpire='20301124')
  )
GROUP BY UGPN,MfgPN,DateCode,Ex_DateCode,DateExpire;

-- Expected repaired stock groups.
SELECT
    UGPN, MfgPN, DateCode, Ex_DateCode, DateExpire,
    COUNT(*) AS Records,
    SUM(CONVERT(BIGINT,OriginQty)) AS Quantity
FROM dbo.ComponentIDController_WH
WHERE ISNULL(OriginQty,0)>0
  AND
  (
    (UGPN=N'PURET-12-0017-00' AND DateCode=N'2435')
    OR
    (UGPN=N'LUC-P21-KA3100-00' AND DateCode IN (N'2548',N'2549'))
  )
GROUP BY UGPN,MfgPN,DateCode,Ex_DateCode,DateExpire
ORDER BY UGPN,DateCode,Ex_DateCode;

-- Latest repair audit rows.
SELECT TOP (100)
    LogID,ControlID,ComponentID,UGPN,MfgPN,
    Old_ExDate,Old_Expire,New_ExDate,New_Expire,
    UpdateBy,UpdateTime,Reason
FROM dbo.ComponentID_DateExpire_Log
WHERE Reason LIKE N'Restore %'
ORDER BY UpdateTime DESC,LogID DESC;
GO
