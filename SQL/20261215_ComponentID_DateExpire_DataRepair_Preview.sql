/*
    READ-ONLY PREVIEW
    Run only after 20261215_ComponentID_DateExpire_Hardening.sql has been applied.
    No UPDATE/INSERT/DELETE is performed.
*/
USE [UnigenTrax];
GO

;WITH Candidate AS
(
    SELECT
        c.ControlID,
        w.ComponentID,
        c.UGPN,
        c.MfgPN,
        c.DateCode,
        c.OriginQty,
        c.Ex_DateCode AS Current_ExDate,
        c.DateExpire AS Current_Expire,
        p.ShelfLife,
        d.ExDate AS Calculated_ExDate,
        h.New_ExDate AS Approved_ExDate,
        h.New_Expire AS Approved_Expire,
        CASE
            WHEN c.UGPN=N'PURET-12-0017-00' AND c.DateCode=N'2435'
                THEN d.ExDate
            WHEN c.UGPN=N'LUC-P21-KA3100-00' AND c.DateCode=N'2549'
                THEN d.ExDate
            WHEN c.UGPN=N'LUC-P21-KA3100-00' AND c.DateCode=N'2548'
                THEN h.New_ExDate
        END AS Proposed_ExDate,
        CASE
            WHEN c.UGPN=N'PURET-12-0017-00' AND c.DateCode=N'2435'
                THEN DATEADD(DAY,p.ShelfLife,d.ExDate)
            WHEN c.UGPN=N'LUC-P21-KA3100-00' AND c.DateCode=N'2549'
                THEN DATEADD(DAY,p.ShelfLife,d.ExDate)
            WHEN c.UGPN=N'LUC-P21-KA3100-00' AND c.DateCode=N'2548'
                THEN h.New_Expire
        END AS Proposed_Expire
    FROM dbo.ComponentIDController_WH c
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
      )
)
SELECT
    UGPN, MfgPN, DateCode,
    COUNT(*) AS Records,
    SUM(CONVERT(BIGINT,OriginQty)) AS CurrentQty,
    MIN(Current_ExDate) AS Current_ExDate,
    MAX(Current_ExDate) AS Current_ExDate_Max,
    MIN(Current_Expire) AS Current_Expire,
    MAX(Current_Expire) AS Current_Expire_Max,
    MIN(Proposed_ExDate) AS Proposed_ExDate,
    MAX(Proposed_ExDate) AS Proposed_ExDate_Max,
    MIN(Proposed_Expire) AS Proposed_Expire,
    MAX(Proposed_Expire) AS Proposed_Expire_Max,
    SUM(CASE WHEN Proposed_ExDate IS NULL OR Proposed_Expire IS NULL THEN 1 ELSE 0 END) AS InvalidProposals,
    SUM(CASE WHEN DateCode=N'2548' AND (Approved_ExDate IS NULL OR Approved_Expire IS NULL) THEN 1 ELSE 0 END) AS MissingCustomerApprovalHistory,
    MIN(ShelfLife) AS MinShelfLife,
    MAX(ShelfLife) AS MaxShelfLife
FROM Candidate
GROUP BY UGPN,MfgPN,DateCode
ORDER BY UGPN,DateCode;

GO
