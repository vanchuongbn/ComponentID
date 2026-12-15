/* Incremental deployment for database with 16 I/U/D triggers already active. Stop on first error. Does not rerun initial audit or date repairs. */
/* Step 1B: read-only field-level audit detail. Match snapshots by the verified
   table primary key, never by JSON array order. A changed key is shown as
   removed/added row; this does not imply two separate database operations. */
USE [UnigenTrax];
GO
CREATE OR ALTER PROCEDURE dbo.p_ComponentID_DataChangeAudit_Detail
    @AuditID BIGINT
AS
BEGIN
    SET NOCOUNT ON;
    DECLARE @Table SYSNAME,@Before NVARCHAR(MAX),@After NVARCHAR(MAX);
    SELECT @Table=TableName,@Before=BeforeData,@After=AfterData
    FROM dbo.ComponentID_DataChangeAudit WHERE AuditID=@AuditID;
    IF @Table IS NULL THROW 51130,N'AuditID not found.',1;
    IF (@Before IS NOT NULL AND ISJSON(@Before)<>1) OR (@After IS NOT NULL AND ISJSON(@After)<>1)
        THROW 51131,N'Invalid audit snapshot.',1;

    DECLARE @Keys TABLE(Ordinal INT PRIMARY KEY, ColumnName SYSNAME);
    INSERT @Keys VALUES
    (1,CASE @Table
        WHEN N'ComponentID_DateCode_Week53_UHAN' THEN N'DateCode'
        WHEN N'ComponentID_DateExpire_Log' THEN N'LogID'
        WHEN N'ComponentID_StorageLoc_Log' THEN N'LogID'
        WHEN N'ComponentID_tbl' THEN N'ComponentID'
        WHEN N'ComponentID_tbl_WH' THEN N'ComponentID'
        WHEN N'ComponentIDController' THEN N'ControlID'
        WHEN N'ComponentIDController_WH' THEN N'ControlID'
        WHEN N'ComponentLocationTransferHistory_WH' THEN N'HistoryID'
        WHEN N'tblBroker' THEN N'SupplierName'
        WHEN N'tblComponentID_Reduce' THEN N'ComponetID_reduce'
        WHEN N'WO_ComponentID' THEN N'WOComPID'
        ELSE N'ID' END);
    IF @Table=N'ComponentID_DateCode_Week53_UHAN' INSERT @Keys VALUES(2,N'MfgPN');
    IF @Table=N'tblComponentID_Reduce' INSERT @Keys VALUES(2,N'ComponentID_increase');
    IF @Table NOT IN (N'ComponentID_DateCode_Week53_UHAN',N'ComponentID_DateExpire_Log',
        N'ComponentID_StorageLoc_Log',N'ComponentID_tbl',N'ComponentID_tbl_WH',
        N'ComponentIDController',N'ComponentIDController_WH',N'ComponentLocationTransferHistory_WH',
        N'tblAuthentic',N'tblBroker',N'tblComponentID_Reduce',N'tblHistoryDelete_WO_ComponentID',
        N'tblHistoryDeleteCoponetID',N'tblHistoryUpdateMRB',N'tblUnAuthentic',N'WO_ComponentID')
        THROW 51132,N'No verified key definition for this audit table.',1;

    CREATE TABLE #Rows(Side CHAR(1), RowOrdinal INT, RowJson NVARCHAR(MAX), RowKey NVARCHAR(1000) COLLATE Latin1_General_100_BIN2 NULL);
    INSERT #Rows(Side,RowOrdinal,RowJson)
    SELECT 'B',CONVERT(INT,[key]),value FROM OPENJSON(COALESCE(@Before,N'[]'))
    UNION ALL
    SELECT 'A',CONVERT(INT,[key]),value FROM OPENJSON(COALESCE(@After,N'[]'));

    IF EXISTS(SELECT 1 FROM #Rows r CROSS JOIN @Keys k
        WHERE NOT EXISTS(SELECT 1 FROM OPENJSON(r.RowJson) j WHERE j.[key]=k.ColumnName COLLATE Latin1_General_100_BIN2 AND j.type<>0))
        THROW 51133,N'Snapshot missing a primary key; inspect raw JSON.',1;

    UPDATE r SET RowKey=(SELECT k.ColumnName AS [column],j.value AS [value]
        FROM @Keys k CROSS APPLY OPENJSON(r.RowJson) j
        WHERE j.[key]=k.ColumnName COLLATE Latin1_General_100_BIN2
        ORDER BY k.Ordinal FOR JSON PATH)
    FROM #Rows r;
    IF EXISTS(SELECT 1 FROM #Rows GROUP BY Side,RowKey HAVING COUNT(*)>1)
        THROW 51134,N'Duplicate snapshot key; inspect raw JSON.',1;

    ;WITH B AS (SELECT r.RowKey,j.[key] FieldName,j.value FieldValue,j.type JsonType FROM #Rows r CROSS APPLY OPENJSON(r.RowJson) j WHERE r.Side='B'),
    A AS (SELECT r.RowKey,j.[key] FieldName,j.value FieldValue,j.type JsonType FROM #Rows r CROSS APPLY OPENJSON(r.RowJson) j WHERE r.Side='A')
    SELECT COALESCE(B.RowKey,A.RowKey) AS RecordKey,COALESCE(B.FieldName,A.FieldName) AS FieldName,
        B.FieldValue AS OldValue,A.FieldValue AS NewValue,
        CASE WHEN B.FieldName IS NULL THEN 'ADDED' WHEN A.FieldName IS NULL THEN 'REMOVED' ELSE 'CHANGED' END AS ChangeType,
        B.JsonType AS OldJsonType,A.JsonType AS NewJsonType
    FROM B FULL OUTER JOIN A ON B.RowKey=A.RowKey AND B.FieldName=A.FieldName
    WHERE B.FieldName IS NULL OR A.FieldName IS NULL OR B.JsonType<>A.JsonType
       OR ISNULL(B.FieldValue,N'') COLLATE Latin1_General_100_BIN2<>ISNULL(A.FieldValue,N'') COLLATE Latin1_General_100_BIN2
       OR DATALENGTH(B.FieldValue)<>DATALENGTH(A.FieldValue)
    ORDER BY RecordKey,FieldName;
END;
GO

/* Step 1C: separate failure ledger. Application calls after failed operation,
   outside the failed transaction. No production business rows changed. */
USE [UnigenTrax];
GO
IF OBJECT_ID(N'dbo.ComponentID_AuditFailure',N'U') IS NULL
BEGIN
 CREATE TABLE dbo.ComponentID_AuditFailure(
  FailureID BIGINT IDENTITY PRIMARY KEY,
  EventTimeUtc DATETIME2(3) NOT NULL DEFAULT SYSUTCDATETIME(),
  Actor NVARCHAR(128) NOT NULL, ModuleName NVARCHAR(128) NOT NULL,
  ActionName NVARCHAR(128) NOT NULL, Reason NVARCHAR(400) NULL,
  ErrorNumber INT NULL, SqlLogin SYSNAME NOT NULL DEFAULT ORIGINAL_LOGIN(),
  HostName SYSNAME NULL DEFAULT HOST_NAME()
 );
END;
GO
DENY UPDATE, DELETE ON dbo.ComponentID_AuditFailure TO public;
GO
CREATE OR ALTER PROCEDURE dbo.p_ComponentID_AuditFailure_Write
 @ActionName NVARCHAR(128), @Reason NVARCHAR(400)=NULL, @ErrorNumber INT=NULL
AS
BEGIN
 SET NOCOUNT ON;
 INSERT dbo.ComponentID_AuditFailure(Actor,ModuleName,ActionName,Reason,ErrorNumber)
 VALUES(COALESCE(NULLIF(CONVERT(NVARCHAR(128),SESSION_CONTEXT(N'ComponentID.Actor')),N''),ORIGINAL_LOGIN()),
 COALESCE(NULLIF(CONVERT(NVARCHAR(128),SESSION_CONTEXT(N'ComponentID.Module')),N''),N'Unknown'),
 @ActionName,@Reason,@ErrorNumber);
END;
GO

/* Compatibility upgrade: no business data changes. Deploy before new client. */
USE [UnigenTrax];
GO
CREATE OR ALTER PROCEDURE dbo.p_DeleteComponentIDWO_TRINITY_V2
    @ComponentID NVARCHAR(50),
    @WO NVARCHAR(10),
    @WOComPID INT,
    @Users NVARCHAR(50) = NULL
AS
BEGIN
    SET NOCOUNT ON;
    SET XACT_ABORT ON;

    DECLARE @Actor NVARCHAR(50)=COALESCE(NULLIF(LTRIM(RTRIM(@Users)),N''),ORIGINAL_LOGIN());
    DECLARE @RowsToDelete INT=0;

    BEGIN TRY
        BEGIN TRANSACTION;

        INSERT INTO dbo.tblHistoryDelete_WO_ComponentID
        (
            WOComPID,WO,ComponentID,Qty,[Date],Optr,EnableBOMCheck,Users,DateIn
        )
        SELECT
            WOComPID,WO,ComponentID,Qty,[Date],Optr,EnableBOMCheck,@Actor,GETDATE()
        FROM dbo.WO_ComponentID WITH (UPDLOCK,HOLDLOCK)
        WHERE ComponentID=@ComponentID
          AND WO=@WO
          AND WOComPID=@WOComPID;

        SET @RowsToDelete=@@ROWCOUNT;
        IF @RowsToDelete=0
            THROW 51110,N'Không tìm thấy bản ghi WO_ComponentID để xóa; không ghi lịch sử.',1;

        DELETE dbo.WO_ComponentID
        WHERE ComponentID=@ComponentID
          AND WO=@WO
          AND WOComPID=@WOComPID;

        IF @@ROWCOUNT<>@RowsToDelete
            THROW 51111,N'Số dòng xóa WO_ComponentID không khớp lịch sử; đã rollback.',1;

        COMMIT TRANSACTION;
    END TRY
    BEGIN CATCH
        IF XACT_STATE()<>0 ROLLBACK TRANSACTION;
        THROW;
    END CATCH;
END;
GO

CREATE OR ALTER PROCEDURE dbo.p_DeleteComponentIDWO_TRINITY
    @ComponentID NVARCHAR(50),
    @WO NVARCHAR(10),
    @WOComPID INT,
    @Users NVARCHAR(50)=NULL
AS
BEGIN
    SET NOCOUNT ON;
    SET XACT_ABORT ON;
    -- Older clients wrote specialized history separately. Preserve the three-argument contract.
    -- Intermediate clients with @Users already expect atomic history and delete.
    IF @Users IS NOT NULL
    BEGIN
        EXEC dbo.p_DeleteComponentIDWO_TRINITY_V2 @ComponentID,@WO,@WOComPID,@Users;
        RETURN;
    END;
    DELETE dbo.WO_ComponentID
    WHERE ComponentID=@ComponentID AND WO=@WO AND WOComPID=@WOComPID;
END;
GO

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
