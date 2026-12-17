USE [UnigenTrax];
GO
SET NOCOUNT ON;
SET XACT_ABORT ON;
SET LOCK_TIMEOUT 15000;
-- Residual +7 day repair only. Existing 3600-day interval required for fallback when WI is absent/zero/blank. Set @Apply=0 for preview.
DECLARE @Apply bit=1, @IncludeOtherOffsets bit=0, @IncludeExpiryOnly bit=0;
IF @@TRANCOUNT<>0 THROW 51200,N'Use a new session without an active transaction.',1;
DECLARE @Actor nvarchar(50)=LEFT(ORIGINAL_LOGIN(),50), @Reason nvarchar(200)=N'ISO UHAN residual repair: WI or existing 3600-day fallback', @Correlation nvarchar(36)=CONVERT(nvarchar(36),NEWID());
DROP TABLE IF EXISTS #Base,#Pairs,#WI,#Calc,#Plan;
SELECT c.ControlID,c.UGPN,c.MfgPN,c.DateCode,c.Ex_DateCode OldEx,c.DateExpire OldExpire,c.OriginQty,c.MSL,c.UpdateBy,c.UpdateDate,
dbo.fn_ComponentID_ParseDateCode(c.DateCode,c.MfgPN) NewEx,
CONVERT(bit,CASE WHEN EXISTS(SELECT 1 FROM dbo.ComponentID_DateExpire_Log l WHERE l.ControlID=TRY_CONVERT(int,c.ControlID)) THEN 1 ELSE 0 END) HasHistory
INTO #Base FROM dbo.ComponentIDController_WH c WHERE c.OriginQty>0 AND DATEDIFF(day,dbo.fn_ComponentID_ParseDateCode(c.DateCode,c.MfgPN),c.Ex_DateCode)=7;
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
SELECT *,CASE WHEN HasHistory=1 THEN 'PROTECTED_HISTORY' WHEN NewEx IS NULL THEN 'INVALID_DATECODE' WHEN NewExpire IS NULL THEN 'REVIEW_WI' WHEN OldEx=NewEx AND OldExpire=NewExpire THEN 'MATCH' WHEN OffsetDays=7 THEN 'REPAIR_7' WHEN OldEx=NewEx THEN 'REVIEW_EXPIRY_ONLY' ELSE 'REVIEW_OTHER_OFFSET' END Category
INTO #Plan FROM #Calc;
SELECT Category,COUNT_BIG(*) Records,SUM(CONVERT(bigint,OriginQty)) Qty FROM #Plan GROUP BY Category ORDER BY Category;
SELECT ControlID,UGPN,MfgPN,DateCode,OldEx,NewEx,OldExpire,NewExpire,ShelfLife,WIMSL,OffsetDays,Category,UpdateBy,UpdateDate FROM #Plan WHERE Category NOT IN ('MATCH','PROTECTED_HISTORY') ORDER BY Category,UGPN,MfgPN,ControlID;
IF @Apply=0 RETURN;
DELETE FROM #Plan WHERE Category<>'REPAIR_7' AND NOT(@IncludeOtherOffsets=1 AND Category='REVIEW_OTHER_OFFSET') AND NOT(@IncludeExpiryOnly=1 AND Category='REVIEW_EXPIRY_ONLY');
DECLARE @Expected int=(SELECT COUNT(*) FROM #Plan),@Actual int,@Audited int;
IF @Expected=0 RETURN;
IF @Expected>100 THROW 51230,N'Residual count exceeds 100; review scope.',1;
IF EXISTS(SELECT 1 FROM #Plan WHERE TRY_CONVERT(int,ControlID) IS NULL) THROW 51201,N'Audit ControlID exceeds INT.',1;
BEGIN TRY
 EXEC sys.sp_set_session_context @key=N'ComponentID.Actor',@value=@Actor;
 EXEC sys.sp_set_session_context @key=N'ComponentID.Module',@value=N'InventoryDateRepair';
 EXEC sys.sp_set_session_context @key=N'ComponentID.Reason',@value=@Reason;
 EXEC sys.sp_set_session_context @key=N'ComponentID.CorrelationId',@value=@Correlation;
 BEGIN TRAN;
 SELECT @Actual=COUNT(*) FROM dbo.ComponentIDController_WH c WITH(UPDLOCK,HOLDLOCK) JOIN #Plan p ON p.ControlID=c.ControlID
 WHERE EXISTS(SELECT c.UGPN,c.MfgPN,c.DateCode,c.Ex_DateCode,c.DateExpire,c.OriginQty,c.MSL,c.UpdateBy,c.UpdateDate INTERSECT SELECT p.UGPN,p.MfgPN,p.DateCode,p.OldEx,p.OldExpire,p.OriginQty,p.MSL,p.UpdateBy,p.UpdateDate);
 IF @Actual<>@Expected THROW 51202,N'Snapshot changed. Rollback; rerun preview.',1;
 IF EXISTS(SELECT 1 FROM #Plan p JOIN dbo.ComponentID_DateExpire_Log l WITH(UPDLOCK,HOLDLOCK) ON l.ControlID=CONVERT(int,p.ControlID)) THROW 51203,N'New date history detected; rollback.',1;
 IF EXISTS(SELECT 1 FROM #Plan p OUTER APPLY(SELECT COUNT_BIG(*) N FROM dbo.ComponentID_tbl_WH w WHERE w.ControllID=p.ControlID)x WHERE x.N<>1) THROW 51204,N'ComponentID mapping is not unique.',1;
 INSERT dbo.ComponentID_DateExpire_Log(ControlID,ComponentID,UGPN,MfgPN,Old_ExDate,Old_Expire,New_ExDate,New_Expire,UpdateBy,Reason,Old_MSL,New_MSL)
 SELECT CONVERT(int,p.ControlID),w.ComponentID,p.UGPN,p.MfgPN,p.OldEx,p.OldExpire,p.NewEx,p.NewExpire,@Actor,@Reason,p.MSL,p.MSL FROM #Plan p JOIN dbo.ComponentID_tbl_WH w ON w.ControllID=p.ControlID;
 SET @Audited=@@ROWCOUNT;
 UPDATE c SET Ex_DateCode=p.NewEx,DateExpire=p.NewExpire,UpdateBy=@Actor,UpdateDate=SYSDATETIME() FROM dbo.ComponentIDController_WH c JOIN #Plan p ON p.ControlID=c.ControlID;
 SET @Actual=@@ROWCOUNT;
 IF @Actual<>@Expected OR @Audited<>@Expected THROW 51205,N'Row count mismatch.',1;
 IF EXISTS(SELECT 1 FROM #Plan p LEFT JOIN dbo.ComponentIDController_WH c ON c.ControlID=p.ControlID WHERE c.ControlID IS NULL OR NOT EXISTS(SELECT c.Ex_DateCode,c.DateExpire,c.OriginQty INTERSECT SELECT p.NewEx,p.NewExpire,p.OriginQty)) THROW 51206,N'Validation failed.',1;
 COMMIT;
 SELECT @Actual RowsUpdated,@Audited RowsAudited,@Correlation CorrelationId;
END TRY
BEGIN CATCH
 IF XACT_STATE()<>0 ROLLBACK;
 EXEC sys.sp_set_session_context @key=N'ComponentID.Actor',@value=NULL;
 EXEC sys.sp_set_session_context @key=N'ComponentID.Module',@value=NULL;
 EXEC sys.sp_set_session_context @key=N'ComponentID.Reason',@value=NULL;
 EXEC sys.sp_set_session_context @key=N'ComponentID.CorrelationId',@value=NULL;
 THROW;
END CATCH;
EXEC sys.sp_set_session_context @key=N'ComponentID.Actor',@value=NULL;
EXEC sys.sp_set_session_context @key=N'ComponentID.Module',@value=NULL;
EXEC sys.sp_set_session_context @key=N'ComponentID.Reason',@value=NULL;
EXEC sys.sp_set_session_context @key=N'ComponentID.CorrelationId',@value=NULL;
