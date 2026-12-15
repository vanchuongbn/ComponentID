USE [UnigenTrax];
GO
SET NOCOUNT ON;
SELECT v.ObjectName, CASE WHEN OBJECT_ID(v.ObjectName) IS NULL THEN 'MISSING' ELSE 'PRESENT' END AS Result
FROM (VALUES (N'dbo.ComponentID_DataChangeAudit'),(N'dbo.ComponentID_AuditFailure'),(N'dbo.p_ComponentID_DataChangeAudit_Search'),(N'dbo.p_ComponentID_DataChangeAudit_Detail'),(N'dbo.p_ComponentID_AuditFailure_Write'),(N'dbo.p_DeleteComponentIDWO_TRINITY_V2')) v(ObjectName);
SELECT OBJECT_NAME(t.parent_id) AS TableName,t.name,t.is_disabled,
MAX(CASE WHEN e.type_desc='INSERT' THEN 1 ELSE 0 END) AS HasInsert,
MAX(CASE WHEN e.type_desc='UPDATE' THEN 1 ELSE 0 END) AS HasUpdate,
MAX(CASE WHEN e.type_desc='DELETE' THEN 1 ELSE 0 END) AS HasDelete
FROM sys.triggers t JOIN sys.trigger_events e ON t.object_id=e.object_id
WHERE t.name LIKE N'trg_ComponentID_DataAudit_%'
GROUP BY t.parent_id,t.name,t.is_disabled ORDER BY TableName;
SELECT Operation,COUNT_BIG(*) AS Events FROM dbo.ComponentID_DataChangeAudit GROUP BY Operation;
GO
