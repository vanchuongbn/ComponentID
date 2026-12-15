/*
    READ-ONLY VALIDATION
    Run after the hardening migration. Safe to rerun.
*/
USE [UnigenTrax];
GO

DECLARE @DateCodeTests TABLE
(
    DateCode NVARCHAR(20) NOT NULL,
    MfgPN NVARCHAR(150) NULL,
    Expected DATE NULL
);
INSERT INTO @DateCodeTests(DateCode,MfgPN,Expected)
VALUES
    (N'2435',NULL,CONVERT(DATE,'20240826',112)),
    (N'2548',NULL,CONVERT(DATE,'20251124',112)),
    (N'2549',NULL,CONVERT(DATE,'20251201',112)),
    (N'2053',NULL,CONVERT(DATE,'20201228',112)), -- ISO-valid week 53
    (N'2653',NULL,CONVERT(DATE,'20261228',112)), -- ISO-valid week 53
    (N'2153',N'17-0123-01',CONVERT(DATE,'20220103',112)), -- UHAN active-stock mapping
    (N'2253',N'EN6337QI',CONVERT(DATE,'20230102',112)),
    (N'2453',N'141-002694',CONVERT(DATE,'20241230',112)), -- MfgPN-specific UHAN mapping
    (N'2453',N'5W1.2511B-13100.102',CONVERT(DATE,'20250106',112)),
    (N'2453',NULL,NULL), -- ambiguous UHAN dates require MfgPN
    (N'2553',N'SML-D12U1WT86',CONVERT(DATE,'20260105',112)),
    (N'2453',N'UNKNOWN-MFG-PN',CONVERT(DATE,'20250106',112)), -- deterministic UHAN fallback
    (N'2753',N'NEW-MFG-PN',CONVERT(DATE,'20280103',112)), -- future non-ISO week 53 fallback
    (N'2500',NULL,NULL),
    (N'2454',NULL,NULL);

SELECT
    DateCode,MfgPN,Expected,
    dbo.fn_ComponentID_ParseDateCode(DateCode,MfgPN) AS Actual,
    CASE WHEN dbo.fn_ComponentID_ParseDateCode(DateCode,MfgPN)=Expected
              OR (dbo.fn_ComponentID_ParseDateCode(DateCode,MfgPN) IS NULL AND Expected IS NULL)
         THEN N'PASS' ELSE N'FAIL' END AS TestResult
FROM @DateCodeTests
ORDER BY DateCode,MfgPN;

IF EXISTS
(
    SELECT 1
    FROM @DateCodeTests
    WHERE NOT
    (
        dbo.fn_ComponentID_ParseDateCode(DateCode,MfgPN)=Expected
        OR (dbo.fn_ComponentID_ParseDateCode(DateCode,MfgPN) IS NULL AND Expected IS NULL)
    )
)
    THROW 51050,N'Hybrid fn_ComponentID_ParseDateCode failed one or more tests.',1;

-- Confirm all currently active week-53 stock mappings resolve to their existing Ex_DateCode.
SELECT
    c.DateCode,c.MfgPN,c.Ex_DateCode,
    dbo.fn_ComponentID_ParseDateCode(c.DateCode,c.MfgPN) AS ParsedExDate,
    COUNT_BIG(*) AS Records,
    SUM(CONVERT(BIGINT,c.OriginQty)) AS Quantity,
    CASE WHEN dbo.fn_ComponentID_ParseDateCode(c.DateCode,c.MfgPN)=c.Ex_DateCode
         THEN N'PASS' ELSE N'REVIEW' END AS MappingResult
FROM dbo.ComponentIDController_WH c
WHERE ISNULL(c.OriginQty,0)>0
  AND LEN(LTRIM(RTRIM(c.DateCode)))=4
  AND RIGHT(LTRIM(RTRIM(c.DateCode)),2)=N'53'
GROUP BY c.DateCode,c.MfgPN,c.Ex_DateCode
ORDER BY c.DateCode,c.MfgPN,c.Ex_DateCode;

-- Mapping table inventory; exact MfgPN overrides take precedence over the deterministic UHAN fallback.
SELECT DateCode,MfgPN,Ex_DateCode,RuleSource,IsActive,CreatedBy,CreatedAt
FROM dbo.ComponentID_DateCode_Week53_UHAN
ORDER BY DateCode,MfgPN;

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
