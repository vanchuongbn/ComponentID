USE [UnigenTrax];
GO
SET NOCOUNT ON;
SET XACT_ABORT ON;
SET LOCK_TIMEOUT 15000;
-- Active inventory only. Preview first; apply in independently committed batches.
DECLARE @Apply bit=0, @BatchSize int=200, @MaxBatches int=1000;
DECLARE @OnlyUGPN nvarchar(40)=NULL; -- NULL = all active stock

IF @BatchSize NOT BETWEEN 1 AND 500 OR @MaxBatches<1 THROW 51240,N'Invalid batch limits.',1;
IF @@TRANCOUNT<>0 THROW 51200,N'Use a new session without an active transaction.',1;
DECLARE @Actor nvarchar(50)=LEFT(ORIGINAL_LOGIN(),50), @Reason nvarchar(200)=N'ISO UHAN historical batch repair: WI verified', @Correlation nvarchar(36)=CONVERT(nvarchar(36),NEWID());
DROP TABLE IF EXISTS #Base,#Pairs,#WI,#Calc,#Plan,#Batch,#Eligible,#Results;
SELECT c.ControlID,c.UGPN,c.MfgPN,c.DateCode,c.Ex_DateCode OldEx,c.DateExpire OldExpire,c.OriginQty,c.MSL,c.UpdateBy,c.UpdateDate,
dbo.fn_ComponentID_ParseDateCode(c.DateCode,c.MfgPN) NewEx,
CONVERT(bit,CASE WHEN EXISTS(SELECT 1 FROM dbo.ComponentID_DateExpire_Log l WHERE l.ControlID=TRY_CONVERT(int,c.ControlID) AND (l.Reason IS NULL OR l.Reason NOT IN (N'ISO UHAN historical batch repair: WI verified',N'Normalize legacy DATEFIRST-dependent YYWW calculation to ISO week; shift Ex_DateCode and DateExpire by -7 days while preserving shelf-life interval.',N'ISO UHAN inventory repair: latest WI shelf life',N'One-time correction: normalize YYWW to ISO week Monday and recalculate DateExpire from latest WI ShelfLife.',N'ISO UHAN residual repair: WI or existing 3600-day fallback',N'ISO UHAN write-path synchronization',N'Restore ComponentID 20261215 LUC: ISO-week date and WI ShelfLife.',N'UpdateMSLPure trigger recalculation'))) THEN 1 ELSE 0 END) HasHistory
INTO #Base FROM dbo.ComponentIDController_WH c WHERE c.OriginQty>0 AND (@OnlyUGPN IS NULL OR c.UGPN=@OnlyUGPN);
CREATE UNIQUE CLUSTERED INDEX IX_Base ON #Base(ControlID);
SELECT DISTINCT CONVERT(nchar(50),LTRIM(RTRIM(UGPN))) UGPN,CONVERT(nchar(50),LTRIM(RTRIM(MfgPN))) MfgPN
INTO #Pairs FROM #Base WHERE HasHistory=0 AND NewEx IS NOT NULL AND NULLIF(LTRIM(RTRIM(UGPN)),N'') IS NOT NULL AND NULLIF(LTRIM(RTRIM(MfgPN)),N'') IS NOT NULL;
CREATE UNIQUE CLUSTERED INDEX IX_Pairs ON #Pairs(UGPN,MfgPN);
-- TOP WITH TIES preserves conflicting latest WI rows for review.
SELECT p.UGPN,p.MfgPN,MIN(w.shelflife) ShelfLife,MIN(w.msllevel) WIMSL,
COUNT_BIG(w.UnigenPN) WIHits,COUNT(DISTINCT ISNULL(w.shelflife,-2147483648)) ShelfVariants,
COUNT(DISTINCT ISNULL(w.msllevel,N'<NULL>')) MSLVariants
INTO #WI FROM #Pairs p OUTER APPLY(
 SELECT TOP(1) WITH TIES d.UnigenPN,d.shelflife,d.msllevel
 FROM [172.16.1.26\UGHNSQL1].[WI].[dbo].[TblPNDetail] d
 WHERE d.UnigenPN=p.UGPN AND d.MfgPN=p.MfgPN ORDER BY d.DateLog DESC
) w GROUP BY p.UGPN,p.MfgPN;
SELECT b.*,w.ShelfLife,w.WIMSL,w.WIHits,w.ShelfVariants,w.MSLVariants,
DATEADD(day,CASE WHEN w.WIHits>0 AND w.ShelfVariants=1 AND w.MSLVariants=1 AND w.ShelfLife BETWEEN 1 AND DATEDIFF(day,b.NewEx,CONVERT(date,'99991231',112)) AND NULLIF(LTRIM(RTRIM(w.WIMSL)),N'') IS NOT NULL THEN w.ShelfLife WHEN DATEDIFF(day,b.OldEx,b.OldExpire)=3600 AND (w.WIHits=0 OR (w.WIHits>0 AND w.ShelfVariants=1 AND w.MSLVariants=1 AND (w.ShelfLife IS NULL OR w.ShelfLife=0 OR NULLIF(LTRIM(RTRIM(w.WIMSL)),N'') IS NULL))) THEN 3600 END,b.NewEx) NewExpire,
DATEDIFF(day,b.NewEx,b.OldEx) OffsetDays
INTO #Calc FROM #Base b LEFT JOIN #WI w ON w.UGPN=CONVERT(nchar(50),LTRIM(RTRIM(b.UGPN))) AND w.MfgPN=CONVERT(nchar(50),LTRIM(RTRIM(b.MfgPN)));
SELECT *,CASE WHEN HasHistory=1 THEN 'PROTECTED_HISTORY' WHEN NewEx IS NULL THEN 'INVALID_DATECODE' WHEN NewExpire IS NULL THEN 'REVIEW_WI' WHEN OldEx=NewEx AND OldExpire=NewExpire THEN 'MATCH' WHEN OldEx=NewEx THEN 'REPAIR_EXPIRY' ELSE 'REPAIR_DATES' END Category
INTO #Plan FROM #Calc;
SELECT Category,COUNT_BIG(*) Records,SUM(CONVERT(bigint,OriginQty)) Qty FROM #Plan GROUP BY Category ORDER BY Category;
SELECT TOP(5000) ControlID,UGPN,MfgPN,DateCode,OldEx,NewEx,OldExpire,NewExpire,ShelfLife,WIMSL,OffsetDays,Category,UpdateBy,UpdateDate FROM #Plan WHERE Category NOT IN ('MATCH','PROTECTED_HISTORY') ORDER BY CASE WHEN OriginQty>0 THEN 0 ELSE 1 END,Category,UGPN,MfgPN,ControlID;
IF @Apply=0 RETURN;
DELETE FROM #Plan WHERE Category NOT IN ('REPAIR_EXPIRY','REPAIR_DATES');
CREATE UNIQUE CLUSTERED INDEX IX_Plan ON #Plan(ControlID);
DECLARE @Planned int=(SELECT COUNT(*) FROM #Plan), @Actual int,@Audited int,@BatchNo int=0,@Total int=0,@Skipped int=0,@N int;
SELECT TOP(0) * INTO #Batch FROM #Plan;
CREATE UNIQUE CLUSTERED INDEX IX_Batch ON #Batch(ControlID);
CREATE TABLE #Eligible(ControlID bigint PRIMARY KEY);
CREATE TABLE #Results(BatchNo int,RowsUpdated int,RowsSkipped int,CorrelationId nvarchar(36),CommittedAt datetime2);
BEGIN TRY
 EXEC sys.sp_set_session_context @key=N'ComponentID.Actor',@value=@Actor;
 EXEC sys.sp_set_session_context @key=N'ComponentID.Module',@value=N'ActiveInventoryWIShelfLifeRepair';
 EXEC sys.sp_set_session_context @key=N'ComponentID.Reason',@value=@Reason;
 WHILE @BatchNo<@MaxBatches AND EXISTS(SELECT 1 FROM #Plan)
 BEGIN
  SET @BatchNo+=1;
  TRUNCATE TABLE #Batch;
  TRUNCATE TABLE #Eligible;
  INSERT #Batch SELECT TOP(@BatchSize) * FROM #Plan ORDER BY CASE WHEN OriginQty>0 THEN 0 ELSE 1 END,ControlID;
  SET @N=@@ROWCOUNT;
  SET @Correlation=CONVERT(nvarchar(36),NEWID());
  EXEC sys.sp_set_session_context @key=N'ComponentID.CorrelationId',@value=@Correlation;
  BEGIN TRAN;
  INSERT #Eligible
  SELECT c.ControlID FROM dbo.ComponentIDController_WH c WITH(UPDLOCK,HOLDLOCK)
  JOIN #Batch p ON p.ControlID=c.ControlID
  WHERE c.OriginQty>0 AND TRY_CONVERT(int,c.ControlID) IS NOT NULL
  AND EXISTS(SELECT c.UGPN,c.MfgPN,c.DateCode,c.Ex_DateCode,c.DateExpire,c.OriginQty,c.MSL,c.UpdateBy,c.UpdateDate INTERSECT SELECT p.UGPN,p.MfgPN,p.DateCode,p.OldEx,p.OldExpire,p.OriginQty,p.MSL,p.UpdateBy,p.UpdateDate)
  AND NOT EXISTS(SELECT 1 FROM dbo.ComponentID_DateExpire_Log l WITH(UPDLOCK,HOLDLOCK) WHERE l.ControlID=TRY_CONVERT(int,c.ControlID) AND (l.Reason IS NULL OR l.Reason NOT IN (N'ISO UHAN historical batch repair: WI verified',N'Normalize legacy DATEFIRST-dependent YYWW calculation to ISO week; shift Ex_DateCode and DateExpire by -7 days while preserving shelf-life interval.',N'ISO UHAN inventory repair: latest WI shelf life',N'One-time correction: normalize YYWW to ISO week Monday and recalculate DateExpire from latest WI ShelfLife.',N'ISO UHAN residual repair: WI or existing 3600-day fallback',N'ISO UHAN write-path synchronization',N'Restore ComponentID 20261215 LUC: ISO-week date and WI ShelfLife.',N'UpdateMSLPure trigger recalculation')))
  AND (SELECT COUNT_BIG(*) FROM dbo.ComponentID_tbl_WH w WITH(HOLDLOCK) WHERE w.ControllID=c.ControlID)=1;
  INSERT dbo.ComponentID_DateExpire_Log(ControlID,ComponentID,UGPN,MfgPN,Old_ExDate,Old_Expire,New_ExDate,New_Expire,UpdateBy,Reason,Old_MSL,New_MSL)
  SELECT CONVERT(int,p.ControlID),w.ComponentID,p.UGPN,p.MfgPN,p.OldEx,p.OldExpire,p.NewEx,p.NewExpire,@Actor,@Reason,p.MSL,p.MSL
  FROM #Batch p JOIN #Eligible e ON e.ControlID=p.ControlID JOIN dbo.ComponentID_tbl_WH w ON w.ControllID=p.ControlID;
  SET @Audited=@@ROWCOUNT;
  UPDATE c SET Ex_DateCode=p.NewEx,DateExpire=p.NewExpire,UpdateBy=@Actor,UpdateDate=SYSDATETIME()
  FROM dbo.ComponentIDController_WH c JOIN #Eligible e ON e.ControlID=c.ControlID JOIN #Batch p ON p.ControlID=c.ControlID;
  SET @Actual=@@ROWCOUNT;
  IF @Actual<>@Audited OR @Actual<>(SELECT COUNT(*) FROM #Eligible) THROW 51241,N'Batch count mismatch.',1;
  IF EXISTS(SELECT 1 FROM #Eligible e JOIN #Batch p ON p.ControlID=e.ControlID LEFT JOIN dbo.ComponentIDController_WH c ON c.ControlID=e.ControlID WHERE c.ControlID IS NULL OR NOT EXISTS(SELECT c.Ex_DateCode,c.DateExpire,c.OriginQty,c.MSL INTERSECT SELECT p.NewEx,p.NewExpire,p.OriginQty,p.MSL)) THROW 51242,N'Batch validation failed.',1;
  COMMIT;
  SET @Total+=@Actual;
  SET @Skipped+=@N-@Actual;
  INSERT #Results VALUES(@BatchNo,@Actual,@N-@Actual,@Correlation,SYSDATETIME());
  DELETE p FROM #Plan p JOIN #Batch b ON b.ControlID=p.ControlID;
  WAITFOR DELAY '00:00:00.100';
 END;
 SELECT @Planned Planned,@Total RowsUpdated,@Total RowsAudited,@Skipped RowsSkipped,(SELECT COUNT(*) FROM #Plan) Pending;
 SELECT * FROM #Results ORDER BY BatchNo;
END TRY
BEGIN CATCH
 IF XACT_STATE()<>0 ROLLBACK;
 EXEC sys.sp_set_session_context @key=N'ComponentID.Actor',@value=NULL;
 EXEC sys.sp_set_session_context @key=N'ComponentID.Module',@value=NULL;
 EXEC sys.sp_set_session_context @key=N'ComponentID.Reason',@value=NULL;
 EXEC sys.sp_set_session_context @key=N'ComponentID.CorrelationId',@value=NULL;
 SELECT @Total PreviouslyCommittedRows,@BatchNo FailedBatch;
 THROW;
END CATCH;
EXEC sys.sp_set_session_context @key=N'ComponentID.Actor',@value=NULL;
EXEC sys.sp_set_session_context @key=N'ComponentID.Module',@value=NULL;
EXEC sys.sp_set_session_context @key=N'ComponentID.Reason',@value=NULL;
EXEC sys.sp_set_session_context @key=N'ComponentID.CorrelationId',@value=NULL;
