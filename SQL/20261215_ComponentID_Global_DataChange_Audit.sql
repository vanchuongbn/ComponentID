/*
    ComponentID - Global Data Change Audit
    Target: MES 172.16.1.66 / UnigenTrax
    Scope: application-owned ComponentID, WO, Broker, Authentic and existing audit/history tables.
    Captures UPDATE and DELETE before/after rowsets as JSON, including multi-row statements.
    Fail-closed: if audit insert fails, the originating UPDATE/DELETE is rolled back.
    Safe to rerun. No existing business data is updated or deleted by this migration.
*/
USE [UnigenTrax];
GO
SET NOCOUNT ON;
SET XACT_ABORT ON;
GO

IF OBJECT_ID(N'dbo.ComponentID_DataChangeAudit',N'U') IS NULL
BEGIN
    CREATE TABLE dbo.ComponentID_DataChangeAudit
    (
        AuditID          BIGINT IDENTITY(1,1) NOT NULL CONSTRAINT PK_ComponentID_DataChangeAudit PRIMARY KEY,
        EventTimeUtc     DATETIME2(3) NOT NULL CONSTRAINT DF_ComponentID_DataChangeAudit_EventTime DEFAULT SYSUTCDATETIME(),
        DatabaseName     SYSNAME NOT NULL CONSTRAINT DF_ComponentID_DataChangeAudit_Database DEFAULT DB_NAME(),
        SchemaName       SYSNAME NOT NULL,
        TableName        SYSNAME NOT NULL,
        Operation        CHAR(1) NOT NULL,
        RowsAffected     INT NOT NULL,
        Actor            NVARCHAR(128) NOT NULL,
        SqlLogin         NVARCHAR(128) NOT NULL,
        HostName         NVARCHAR(128) NULL,
        ApplicationName  NVARCHAR(256) NULL,
        ClientAddress    VARCHAR(48) NULL,
        ModuleName       NVARCHAR(128) NULL,
        Reason           NVARCHAR(400) NULL,
        CorrelationId    NVARCHAR(36) NULL,
        SessionID        SMALLINT NOT NULL,
        BeforeData       NVARCHAR(MAX) NULL,
        AfterData        NVARCHAR(MAX) NULL,
        CONSTRAINT CK_ComponentID_DataChangeAudit_Operation CHECK (Operation IN ('U','D')),
        CONSTRAINT CK_ComponentID_DataChangeAudit_Rows CHECK (RowsAffected >= 0)
    );
END;
GO

IF NOT EXISTS
(
    SELECT 1 FROM sys.indexes
    WHERE object_id=OBJECT_ID(N'dbo.ComponentID_DataChangeAudit')
      AND name=N'IX_ComponentID_DataChangeAudit_EventTime'
)
    CREATE INDEX IX_ComponentID_DataChangeAudit_EventTime
    ON dbo.ComponentID_DataChangeAudit(EventTimeUtc DESC)
    INCLUDE(TableName,Operation,Actor,RowsAffected);
GO

IF NOT EXISTS
(
    SELECT 1 FROM sys.indexes
    WHERE object_id=OBJECT_ID(N'dbo.ComponentID_DataChangeAudit')
      AND name=N'IX_ComponentID_DataChangeAudit_TableTime'
)
    CREATE INDEX IX_ComponentID_DataChangeAudit_TableTime
    ON dbo.ComponentID_DataChangeAudit(TableName,EventTimeUtc DESC)
    INCLUDE(Actor,Operation,RowsAffected);
GO

/* Prevent ordinary database principals from modifying/deleting the audit ledger.
   Sysadmin/db_owner administration is still privileged and must be separately controlled. */
DENY UPDATE, DELETE ON OBJECT::dbo.ComponentID_DataChangeAudit TO public;
GO

/*
    Central search procedure. BeforeData/AfterData contain complete JSON rowsets,
    so every column value before and after the statement is available for review.
*/
CREATE OR ALTER PROCEDURE dbo.p_ComponentID_DataChangeAudit_Search
    @DateFrom       DATETIME2(3) = NULL,
    @DateTo         DATETIME2(3) = NULL,
    @TableName      SYSNAME = NULL,
    @Operation      CHAR(1) = NULL,
    @Actor          NVARCHAR(128) = NULL,
    @SearchText     NVARCHAR(200) = NULL,
    @Top            INT = 500
AS
BEGIN
    SET NOCOUNT ON;

    SET @TableName = NULLIF(LTRIM(RTRIM(@TableName)),N'');
    SET @Operation = NULLIF(UPPER(LTRIM(RTRIM(@Operation))),N'');
    SET @Actor = NULLIF(LTRIM(RTRIM(@Actor)),N'');
    SET @SearchText = NULLIF(LTRIM(RTRIM(@SearchText)),N'');

    IF @Operation IS NOT NULL AND @Operation NOT IN ('U','D')
        THROW 51100,N'Operation chỉ nhận U hoặc D.',1;

    IF @Top IS NULL OR @Top<1 SET @Top=500;
    IF @Top>5000 SET @Top=5000;

    SELECT TOP (@Top)
        AuditID,EventTimeUtc,DatabaseName,SchemaName,TableName,Operation,RowsAffected,
        Actor,SqlLogin,HostName,ApplicationName,ClientAddress,ModuleName,Reason,
        CorrelationId,SessionID,BeforeData,AfterData
    FROM dbo.ComponentID_DataChangeAudit
    WHERE (@DateFrom IS NULL OR EventTimeUtc>=@DateFrom)
      AND (@DateTo IS NULL OR EventTimeUtc<@DateTo)
      AND (@TableName IS NULL OR TableName=@TableName)
      AND (@Operation IS NULL OR Operation=@Operation)
      AND (@Actor IS NULL OR Actor=@Actor)
      AND
      (
          @SearchText IS NULL
          OR BeforeData LIKE N'%'+@SearchText+N'%'
          OR AfterData LIKE N'%'+@SearchText+N'%'
      )
    ORDER BY AuditID DESC;
END;
GO

/*
    Create one AFTER UPDATE, DELETE trigger for each application-owned table.
    One audit row is written per SQL statement; JSON contains every affected row.
    History tables are included for UPDATE/DELETE tamper visibility.
*/
DECLARE @AuditTables TABLE(TableName SYSNAME NOT NULL PRIMARY KEY);
INSERT INTO @AuditTables(TableName)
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

DECLARE @Table SYSNAME,@Trigger SYSNAME,@Sql NVARCHAR(MAX);
DECLARE AuditTableCursor CURSOR LOCAL FAST_FORWARD FOR
    SELECT TableName FROM @AuditTables ORDER BY TableName;
OPEN AuditTableCursor;
FETCH NEXT FROM AuditTableCursor INTO @Table;

WHILE @@FETCH_STATUS=0
BEGIN
    IF OBJECT_ID(N'dbo.'+QUOTENAME(@Table),N'U') IS NOT NULL
    BEGIN
        SET @Trigger=N'trg_ComponentID_DataAudit_'+@Table;
        SET @Sql=N'
CREATE OR ALTER TRIGGER dbo.'+QUOTENAME(@Trigger)+N'
ON dbo.'+QUOTENAME(@Table)+N'
AFTER UPDATE, DELETE
AS
BEGIN
    SET NOCOUNT ON;

    IF NOT EXISTS(SELECT 1 FROM inserted)
       AND NOT EXISTS(SELECT 1 FROM deleted)
        RETURN;

    DECLARE @Operation CHAR(1)=
        CASE WHEN EXISTS(SELECT 1 FROM inserted) THEN ''U'' ELSE ''D'' END;

    DECLARE @RowsAffected INT=
        CASE WHEN EXISTS(SELECT 1 FROM inserted)
             THEN (SELECT COUNT(*) FROM inserted)
             ELSE (SELECT COUNT(*) FROM deleted)
        END;

    DECLARE @BeforeData NVARCHAR(MAX)=
        (SELECT * FROM deleted FOR JSON PATH, INCLUDE_NULL_VALUES);

    DECLARE @AfterData NVARCHAR(MAX)=
        CASE WHEN @Operation=''U''
             THEN (SELECT * FROM inserted FOR JSON PATH, INCLUDE_NULL_VALUES)
             ELSE NULL
        END;

    DECLARE @Actor NVARCHAR(128)=
        COALESCE
        (
            NULLIF(CONVERT(NVARCHAR(128),SESSION_CONTEXT(N''ComponentID.Actor'')),N''''),
            ORIGINAL_LOGIN()
        );

    DECLARE @ModuleName NVARCHAR(128)=
        COALESCE
        (
            NULLIF(CONVERT(NVARCHAR(128),SESSION_CONTEXT(N''ComponentID.Module'')),N''''),
            APP_NAME()
        );

    DECLARE @Reason NVARCHAR(400)=
        COALESCE
        (
            NULLIF(CONVERT(NVARCHAR(400),SESSION_CONTEXT(N''ComponentID.Reason'')),N''''),
            N''No reason supplied by legacy caller; review before/after snapshots.''
        );

    DECLARE @CorrelationId NVARCHAR(36)=
        CONVERT(NVARCHAR(36),SESSION_CONTEXT(N''ComponentID.CorrelationId''));

    INSERT dbo.ComponentID_DataChangeAudit
    (
        SchemaName,TableName,Operation,RowsAffected,Actor,SqlLogin,
        HostName,ApplicationName,ClientAddress,ModuleName,Reason,
        CorrelationId,SessionID,BeforeData,AfterData
    )
    VALUES
    (
        N''dbo'',N'''+REPLACE(@Table,'''','''''')+N''',@Operation,@RowsAffected,
        LEFT(@Actor,128),LEFT(ORIGINAL_LOGIN(),128),
        LEFT(HOST_NAME(),128),LEFT(APP_NAME(),256),
        TRY_CONVERT(VARCHAR(48),CONNECTIONPROPERTY(''client_net_address'')),
        LEFT(@ModuleName,128),@Reason,@CorrelationId,@@SPID,@BeforeData,@AfterData
    );
END;';
        EXEC sys.sp_executesql @Sql;
    END;
    FETCH NEXT FROM AuditTableCursor INTO @Table;
END;
CLOSE AuditTableCursor;
DEALLOCATE AuditTableCursor;
GO

/*
    Make legacy delete workflows atomic with the audit triggers:
    - WO delete writes the business history and deletes the row in one transaction.
    - Convert-material delete either removes both related rows or neither.
    - Single ComponentID delete either removes both related rows or neither.
*/
CREATE OR ALTER PROCEDURE dbo.p_DeleteComponentIDWO_TRINITY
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

CREATE OR ALTER PROCEDURE dbo.p_delete_convert_material
    @ControlID NVARCHAR(50)
AS
BEGIN
    SET NOCOUNT ON;
    SET XACT_ABORT ON;

    BEGIN TRY
        BEGIN TRANSACTION;

        DELETE dbo.ComponentIDController_WH
        WHERE ControlID=@ControlID;

        DELETE dbo.ComponentID_tbl_WH
        WHERE ControllID=@ControlID;

        COMMIT TRANSACTION;
    END TRY
    BEGIN CATCH
        IF XACT_STATE()<>0 ROLLBACK TRANSACTION;
        THROW;
    END CATCH;
END;
GO

CREATE OR ALTER PROCEDURE dbo.p_DeleteComponentID
    @ComponentID NVARCHAR(50),
    @ControllID INT,
    @controllID_wh INT
AS
BEGIN
    SET NOCOUNT ON;
    SET XACT_ABORT ON;

    BEGIN TRY
        BEGIN TRANSACTION;

        DELETE dbo.ComponentID_tbl_WH
        WHERE ComponentID=@ComponentID;

        DELETE dbo.ComponentIDController_WH
        WHERE ControlID=@controllID_wh;

        COMMIT TRANSACTION;
    END TRY
    BEGIN CATCH
        IF XACT_STATE()<>0 ROLLBACK TRANSACTION;
        THROW;
    END CATCH;
END;
GO

/* Deployment verification */
SELECT
    t.name AS TableName,
    tr.name AS AuditTrigger,
    tr.is_disabled AS IsDisabled
FROM sys.tables t
LEFT JOIN sys.triggers tr
    ON tr.parent_id=t.object_id
   AND tr.name LIKE N'trg_ComponentID_DataAudit_%'
WHERE t.name IN
(
 N'ComponentIDController_WH',N'ComponentID_tbl_WH',
 N'ComponentIDController',N'ComponentID_tbl',N'WO_ComponentID',
 N'tblComponentID_Reduce',N'tblBroker',N'tblAuthentic',N'tblUnAuthentic',
 N'ComponentID_DateExpire_Log',N'ComponentID_StorageLoc_Log',
 N'ComponentLocationTransferHistory_WH',N'tblHistoryDeleteCoponetID',
 N'tblHistoryDelete_WO_ComponentID',N'tblHistoryUpdateMRB'
)
ORDER BY t.name;
GO

/*
    Notes:
    - This migration does not UPDATE or DELETE any existing business row.
    - Audit is fail-closed: an audit insert failure aborts the originating DML.
    - UPDATE stores both deleted and inserted rowsets; DELETE stores deleted rowsets.
    - Existing specialized history tables remain in place; this audit supplements them.
    - TRUNCATE TABLE and DDL changes are not captured by DML triggers.
    - A sysadmin/sa account can still alter or remove audit records. Replace embedded
      sysadmin credentials with a dedicated least-privilege application login and
      restrict UPDATE/DELETE on this audit table before claiming tamper resistance.
*/
