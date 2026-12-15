/* Step 1A: extend existing audit to INSERT; no business-row changes.
Run in a maintenance window; test bulk/MERGE behavior before release.
Statement snapshots are not paired by row order. */
USE [UnigenTrax];
GO
SET XACT_ABORT ON;
GO
BEGIN TRANSACTION;
IF OBJECT_ID(N'dbo.ComponentID_DataChangeAudit',N'U') IS NULL
    THROW 51120,N'Install global audit first.',1;
ALTER TABLE dbo.ComponentID_DataChangeAudit DROP CONSTRAINT CK_ComponentID_DataChangeAudit_Operation;
ALTER TABLE dbo.ComponentID_DataChangeAudit WITH CHECK ADD CONSTRAINT CK_ComponentID_DataChangeAudit_Operation CHECK (Operation IN ('I','U','D'));
GO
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

    IF @Operation IS NOT NULL AND @Operation NOT IN ('I','U','D')
        THROW 51100,N'Operation chỉ nhận I, U hoặc D.',1;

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
    Create one AFTER INSERT, UPDATE, DELETE trigger for each application-owned table.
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
    IF OBJECT_ID(N'dbo.'+QUOTENAME(@Table),N'U') IS NULL THROW 51121,N'Expected audit table missing.',1;
    IF OBJECT_ID(N'dbo.'+QUOTENAME(@Table),N'U') IS NOT NULL
    BEGIN
        SET @Trigger=N'trg_ComponentID_DataAudit_'+@Table;
        SET @Sql=N'
CREATE OR ALTER TRIGGER dbo.'+QUOTENAME(@Trigger)+N'
ON dbo.'+QUOTENAME(@Table)+N'
AFTER INSERT, UPDATE, DELETE
AS
BEGIN
    SET NOCOUNT ON;

    IF NOT EXISTS(SELECT 1 FROM inserted)
       AND NOT EXISTS(SELECT 1 FROM deleted)
        RETURN;

    DECLARE @Operation CHAR(1)=
        CASE WHEN NOT EXISTS(SELECT 1 FROM deleted) THEN ''I'' WHEN NOT EXISTS(SELECT 1 FROM inserted) THEN ''D'' ELSE ''U'' END;

    DECLARE @RowsAffected INT=
        CASE WHEN EXISTS(SELECT 1 FROM inserted)
             THEN (SELECT COUNT(*) FROM inserted)
             ELSE (SELECT COUNT(*) FROM deleted)
        END;

    DECLARE @BeforeData NVARCHAR(MAX)=
        (SELECT * FROM deleted FOR JSON PATH, INCLUDE_NULL_VALUES);

    DECLARE @AfterData NVARCHAR(MAX)=
        CASE WHEN @Operation IN (''I'',''U'')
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

COMMIT TRANSACTION;
GO
