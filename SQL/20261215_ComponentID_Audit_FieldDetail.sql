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
