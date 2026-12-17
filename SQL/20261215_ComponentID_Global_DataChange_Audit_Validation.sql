/*
    READ-ONLY validation for ComponentID global UPDATE/DELETE audit.
    Run after 20261215_ComponentID_Global_DataChange_Audit.sql.
    Does not modify production data.
*/
USE [UnigenTrax];
GO

-- 1) Audit objects
SELECT
    OBJECT_ID(N'dbo.ComponentID_DataChangeAudit',N'U') AS AuditTableObjectId,
    OBJECT_ID(N'dbo.p_ComponentID_DataChangeAudit_Search',N'P') AS SearchProcedureObjectId;

-- 2) Every expected table must have one enabled audit trigger.
DECLARE @Expected TABLE(TableName SYSNAME NOT NULL PRIMARY KEY);
INSERT INTO @Expected(TableName)
VALUES
 (N'ComponentIDController_WH'),
 (N'ComponentID_tbl_WH'),
 (N'ComponentIDController'),
 (N'ComponentID_tbl'),
 (N'WO_ComponentID'),
 (N'tblComponentID_Reduce'),
 (N'tblBroker'),
 (N'tblAuthentic'),
 (N'tblUnAuthentic'),
 (N'ComponentID_DateCode_Week53_UHAN'),
 (N'ComponentID_DateExpire_Log'),
 (N'ComponentID_StorageLoc_Log'),
 (N'ComponentLocationTransferHistory_WH'),
 (N'tblHistoryDeleteCoponetID'),
 (N'tblHistoryDelete_WO_ComponentID'),
 (N'tblHistoryUpdateMRB');

SELECT
    e.TableName,
    tr.name AS AuditTrigger,
    tr.is_disabled AS IsDisabled,
    CASE
        WHEN t.object_id IS NULL THEN N'MISSING_TABLE'
        WHEN tr.object_id IS NULL THEN N'MISSING_TRIGGER'
        WHEN tr.is_disabled=1 THEN N'TRIGGER_DISABLED'
        ELSE N'PASS'
    END AS ValidationResult
FROM @Expected e
LEFT JOIN sys.tables t ON t.name=e.TableName AND SCHEMA_NAME(t.schema_id)=N'dbo'
LEFT JOIN sys.triggers tr
    ON tr.parent_id=t.object_id
   AND tr.name=N'trg_ComponentID_DataAudit_'+e.TableName
ORDER BY e.TableName;

-- 3) Summary of captured changes. Zero rows is normal until an UPDATE/DELETE occurs after deployment.
SELECT
    COUNT_BIG(*) AS AuditEvents,
    SUM(CASE WHEN Operation='U' THEN 1 ELSE 0 END) AS UpdateEvents,
    SUM(CASE WHEN Operation='D' THEN 1 ELSE 0 END) AS DeleteEvents,
    SUM(CONVERT(BIGINT,RowsAffected)) AS TotalAffectedRows,
    MIN(EventTimeUtc) AS FirstEventUtc,
    MAX(EventTimeUtc) AS LastEventUtc
FROM dbo.ComponentID_DataChangeAudit;

-- 4) Latest audit events with full before/after snapshots.
SELECT TOP (50)
    AuditID,EventTimeUtc,TableName,Operation,RowsAffected,
    Actor,SqlLogin,HostName,ApplicationName,ClientAddress,
    ModuleName,Reason,CorrelationId,BeforeData,AfterData
FROM dbo.ComponentID_DataChangeAudit
ORDER BY AuditID DESC;
GO
