USE [UnigenTrax];
GO
-- Run in SSMS SQLCMD mode. First test on restored copy; linked WI SELECT must work inside caller transaction.
:ON ERROR EXIT
SET XACT_ABORT ON;
BEGIN TRANSACTION;
GO
CREATE OR ALTER PROCEDURE dbo.p_ComponentID_SynchronizeDates_OnWrite
 @ControlID bigint, @Actor nvarchar(50), @IdentityChanged bit
AS
BEGIN
 SET NOCOUNT ON;
 SET XACT_ABORT ON;
 IF @@TRANCOUNT=0 THROW 51250,N'Caller transaction required.',1;
 DECLARE @UGPN nvarchar(40),@MfgPN nvarchar(50),@DateCode nvarchar(40),@OldEx date,@OldExpire date,@MSL nvarchar(50),@NewEx date,@NewExpire date,@Shelf int,@WIMSL nvarchar(50),@Hits int,@ShelfVariants int,@MSLVariants int;
 SELECT @UGPN=UGPN,@MfgPN=MfgPN,@DateCode=DateCode,@OldEx=Ex_DateCode,@OldExpire=DateExpire,@MSL=MSL
 FROM dbo.ComponentIDController_WH WITH(UPDLOCK,HOLDLOCK) WHERE ControlID=@ControlID;
 IF @@ROWCOUNT=0 RETURN;
 -- Unknown/manual history is protected; changing a protected identity requires an explicit reviewed workflow.
 IF EXISTS(SELECT 1 FROM dbo.ComponentID_DateExpire_Log l WITH(UPDLOCK,HOLDLOCK)
 WHERE l.ControlID=TRY_CONVERT(int,@ControlID) AND (l.Reason IS NULL OR l.Reason NOT IN (N'ISO UHAN historical batch repair: WI verified',
        N'Normalize legacy DATEFIRST-dependent YYWW calculation to ISO week; shift Ex_DateCode and DateExpire by -7 days while preserving shelf-life interval.',
        N'ISO UHAN inventory repair: latest WI shelf life',
        N'One-time correction: normalize YYWW to ISO week Monday and recalculate DateExpire from latest WI ShelfLife.',
        N'ISO UHAN residual repair: WI or existing 3600-day fallback',
        N'UpdateMSLPure trigger recalculation',
        N'Restore ComponentID 20261215 LUC: ISO-week date and WI ShelfLife.',
        N'ISO UHAN write-path synchronization')))
 BEGIN
  IF @IdentityChanged=1 THROW 51251,N'ComponentID has protected date history. Review the date override before changing part or DateCode.',1;
  RETURN;
 END;
 SET @NewEx=dbo.fn_ComponentID_ParseDateCode(@DateCode,@MfgPN);
 IF @NewEx IS NULL THROW 51252,N'Invalid DateCode; cannot synchronize dates.',1;
 IF @IdentityChanged=0 AND @OldEx=@NewEx AND @OldExpire>=@OldEx RETURN;
 IF NULLIF(LTRIM(RTRIM(@UGPN)),N'') IS NULL OR NULLIF(LTRIM(RTRIM(@MfgPN)),N'') IS NULL
  THROW 51253,N'UGPN and MfgPN are required.',1;
 SELECT @Hits=COUNT(*),@Shelf=MIN(w.shelflife),@WIMSL=MIN(w.msllevel),
 @ShelfVariants=COUNT(DISTINCT ISNULL(w.shelflife,-2147483648)),@MSLVariants=COUNT(DISTINCT ISNULL(w.msllevel,N'<NULL>'))
 FROM (SELECT TOP(1) WITH TIES shelflife,msllevel FROM [172.16.1.26\UGHNSQL1].[WI].[dbo].[TblPNDetail]
 WHERE UnigenPN=CONVERT(nchar(50),LTRIM(RTRIM(@UGPN))) AND MfgPN=CONVERT(nchar(50),LTRIM(RTRIM(@MfgPN))) ORDER BY DateLog DESC) w;
 IF @ShelfVariants>1 OR @MSLVariants>1 THROW 51254,N'Conflicting latest WI rows; review required.',1;
 IF @Hits=0 OR @Shelf IS NULL OR @Shelf=0 OR NULLIF(LTRIM(RTRIM(@WIMSL)),N'') IS NULL
 BEGIN
  IF @IdentityChanged=0 AND ISNULL(DATEDIFF(day,@OldEx,@OldExpire),-1)<>3600
   THROW 51255,N'WI missing/zero and existing interval is not 3600 days; review required.',1;
  SET @Shelf=3600;
 END;
 IF @Shelf<1 OR @Shelf>DATEDIFF(day,@NewEx,CONVERT(date,'99991231',112)) THROW 51256,N'Invalid WI ShelfLife.',1;
 SET @NewExpire=DATEADD(day,@Shelf,@NewEx);
 IF EXISTS(SELECT @OldEx,@OldExpire INTERSECT SELECT @NewEx,@NewExpire) RETURN;
 IF TRY_CONVERT(int,@ControlID) IS NULL THROW 51257,N'ControlID outside audit INT range.',1;
 DECLARE @ComponentID nvarchar(50);
 SELECT @ComponentID=MIN(ComponentID) FROM dbo.ComponentID_tbl_WH WITH(HOLDLOCK) WHERE ControllID=@ControlID;
 IF @ComponentID IS NULL OR (SELECT COUNT_BIG(*) FROM dbo.ComponentID_tbl_WH WHERE ControllID=@ControlID)<>1
  THROW 51258,N'ComponentID mapping must be unique.',1;
 SET @Actor=LEFT(COALESCE(NULLIF(@Actor,N''),ORIGINAL_LOGIN()),50);
 INSERT dbo.ComponentID_DateExpire_Log(ControlID,ComponentID,UGPN,MfgPN,Old_ExDate,Old_Expire,New_ExDate,New_Expire,UpdateBy,Reason,Old_MSL,New_MSL)
 VALUES(CONVERT(int,@ControlID),@ComponentID,@UGPN,@MfgPN,@OldEx,@OldExpire,@NewEx,@NewExpire,@Actor,N'ISO UHAN write-path synchronization',@MSL,@MSL);
 UPDATE dbo.ComponentIDController_WH SET Ex_DateCode=@NewEx,DateExpire=@NewExpire,UpdateBy=@Actor,UpdateDate=SYSDATETIME() WHERE ControlID=@ControlID;
 IF @@ROWCOUNT<>1 THROW 51259,N'Date synchronization row count mismatch.',1;
END;

GO
ALTER PROC [dbo].[p_updateOriginQty]
@QtyPerPackage int,
@UserName nVARCHAR(50),
@ControlID nVARCHAR(50)

AS
BEGIN
 SET NOCOUNT ON;
 SET XACT_ABORT ON;
 
 DECLARE @SyncID bigint=TRY_CONVERT(bigint,@ControlID),@OldQty int,@Found bit=0,@IdentityChanged bit=0;
 DECLARE @OwnTran bit=CASE WHEN @@TRANCOUNT=0 THEN 1 ELSE 0 END;
 BEGIN TRY
 IF @OwnTran=1 BEGIN TRANSACTION;
 ELSE SAVE TRANSACTION ComponentIDWriteSync;
 SELECT @Found=1,@OldQty=OriginQty
 FROM dbo.ComponentIDController_WH WITH(UPDLOCK,HOLDLOCK) WHERE ControlID=@SyncID;
 update  ComponentIDController_WH set  OriginQty=@QtyPerPackage, UserName=@UserName 
where dbo.ComponentIDController_WH.ControlID =@ControlID;
 IF @Found=1 AND (@IdentityChanged=1 OR (ISNULL(@OldQty,0)<=0 AND @QtyPerPackage>0))
  EXEC dbo.p_ComponentID_SynchronizeDates_OnWrite @ControlID=@SyncID,@Actor=@UserName,@IdentityChanged=@IdentityChanged;
 IF @OwnTran=1 COMMIT TRANSACTION;
 END TRY
 BEGIN CATCH
 IF @OwnTran=1 AND XACT_STATE()<>0 ROLLBACK TRANSACTION;
 ELSE IF @OwnTran=0 AND XACT_STATE()=1 ROLLBACK TRANSACTION ComponentIDWriteSync;
 THROW;
 END CATCH;
END;

GO
ALTER PROC [dbo].[p_updateQtyPackage]
@QtyPerPackage int,
@UserName nVARCHAR(20),
@ControlID nVARCHAR(50),
@OriginQty int

AS
BEGIN
 SET NOCOUNT ON;
 SET XACT_ABORT ON;
 
 DECLARE @SyncID bigint=TRY_CONVERT(bigint,@ControlID),@OldQty int,@Found bit=0,@IdentityChanged bit=0;
 DECLARE @OwnTran bit=CASE WHEN @@TRANCOUNT=0 THEN 1 ELSE 0 END;
 BEGIN TRY
 IF @OwnTran=1 BEGIN TRANSACTION;
 ELSE SAVE TRANSACTION ComponentIDWriteSync;
 SELECT @Found=1,@OldQty=OriginQty
 FROM dbo.ComponentIDController_WH WITH(UPDLOCK,HOLDLOCK) WHERE ControlID=@SyncID;
 update  ComponentIDController_WH set  QtyPerPackage =@QtyPerPackage, OriginQty=@OriginQty, UserName=@UserName 
where dbo.ComponentIDController_WH.ControlID =@ControlID;
 IF @Found=1 AND (@IdentityChanged=1 OR (ISNULL(@OldQty,0)<=0 AND @OriginQty>0))
  EXEC dbo.p_ComponentID_SynchronizeDates_OnWrite @ControlID=@SyncID,@Actor=@UserName,@IdentityChanged=@IdentityChanged;
 IF @OwnTran=1 COMMIT TRANSACTION;
 END TRY
 BEGIN CATCH
 IF @OwnTran=1 AND XACT_STATE()<>0 ROLLBACK TRANSACTION;
 ELSE IF @OwnTran=0 AND XACT_STATE()=1 ROLLBACK TRANSACTION ComponentIDWriteSync;
 THROW;
 END CATCH;
END;

GO
ALTER PROC dbo.p_updateQty_reduce
@QtyPerPackage int,
@QtyOrigin int,
@UserName NVARCHAR(20),
@ControlID int

AS
BEGIN
 SET NOCOUNT ON;
 SET XACT_ABORT ON;
 
 DECLARE @SyncID bigint=TRY_CONVERT(bigint,@ControlID),@OldQty int,@Found bit=0,@IdentityChanged bit=0;
 DECLARE @OwnTran bit=CASE WHEN @@TRANCOUNT=0 THEN 1 ELSE 0 END;
 BEGIN TRY
 IF @OwnTran=1 BEGIN TRANSACTION;
 ELSE SAVE TRANSACTION ComponentIDWriteSync;
 SELECT @Found=1,@OldQty=OriginQty
 FROM dbo.ComponentIDController_WH WITH(UPDLOCK,HOLDLOCK) WHERE ControlID=@SyncID;
 UPDATE ComponentIDController_WH
    SET QtyPerPackage=@QtyPerPackage,
        OriginQty=@QtyOrigin,
        UpdateBy=@UserName,
		UpdateDate =Getdate()
    WHERE ControlID = @ControlID;
 IF @Found=1 AND (@IdentityChanged=1 OR (ISNULL(@OldQty,0)<=0 AND @QtyOrigin>0))
  EXEC dbo.p_ComponentID_SynchronizeDates_OnWrite @ControlID=@SyncID,@Actor=@UserName,@IdentityChanged=@IdentityChanged;
 IF @OwnTran=1 COMMIT TRANSACTION;
 END TRY
 BEGIN CATCH
 IF @OwnTran=1 AND XACT_STATE()<>0 ROLLBACK TRANSACTION;
 ELSE IF @OwnTran=0 AND XACT_STATE()=1 ROLLBACK TRANSACTION ComponentIDWriteSync;
 THROW;
 END CATCH;
END;

GO
ALTER PROC [dbo].[p_updateComponent_j]
    @NoOfPackages  int,
    @QtyPerPackage int,
    @LotCode       nvarchar(40),
    @DateCode      nvarchar(40),
    @UserName      nvarchar(20),
    @ControlID     nvarchar(20),
    @MfgPN         nvarchar(50),
    @PO            nvarchar(20),
    @UGPN          nvarchar(40),
    @Mfger         nvarchar(50),
    @StoLocation   nvarchar(40),
    @QtyOrigin     int

AS
BEGIN
 SET NOCOUNT ON;
 SET XACT_ABORT ON;
 -- chuẩn hóa chuỗi rỗng -> NULL (không đổi bản chất update)
    SET @PO          = NULLIF(LTRIM(RTRIM(@PO)), '');
    SET @MfgPN       = NULLIF(LTRIM(RTRIM(@MfgPN)), '');
    SET @UGPN        = NULLIF(LTRIM(RTRIM(@UGPN)), '');
    SET @Mfger       = NULLIF(LTRIM(RTRIM(@Mfger)), '');
    SET @LotCode     = NULLIF(LTRIM(RTRIM(@LotCode)), '');
    SET @DateCode    = NULLIF(LTRIM(RTRIM(@DateCode)), '');
    SET @StoLocation = NULLIF(LTRIM(RTRIM(@StoLocation)), '');
    SET @UserName    = NULLIF(LTRIM(RTRIM(@UserName)), '');
    SET @ControlID   = NULLIF(LTRIM(RTRIM(@ControlID)), '');

    
 DECLARE @SyncID bigint=TRY_CONVERT(bigint,@ControlID),@OldQty int,@Found bit=0,@IdentityChanged bit=0;
 DECLARE @OwnTran bit=CASE WHEN @@TRANCOUNT=0 THEN 1 ELSE 0 END;
 BEGIN TRY
 IF @OwnTran=1 BEGIN TRANSACTION;
 ELSE SAVE TRANSACTION ComponentIDWriteSync;
 SELECT @Found=1,@OldQty=OriginQty,@IdentityChanged=CASE WHEN EXISTS(SELECT DateCode,UGPN,MfgPN INTERSECT SELECT @DateCode,@UGPN,@MfgPN) THEN 0 ELSE 1 END
 FROM dbo.ComponentIDController_WH WITH(UPDLOCK,HOLDLOCK) WHERE ControlID=@SyncID;
 UPDATE dbo.ComponentIDController_WH
       SET NoOfPackages  = @NoOfPackages,
           PO            = @PO,
           MfgPN         = @MfgPN,
           UGPN          = @UGPN,
           Mfger         = @Mfger,
           LotCode       = @LotCode,
           DateCode      = @DateCode,
           QtyPerPackage = @QtyPerPackage,
           OriginQty     = @QtyOrigin,
           StorageLoc    = @StoLocation,
           UpdateBy      = @UserName
     WHERE ControlID = @ControlID;
 IF @Found=1 AND (@IdentityChanged=1 OR (ISNULL(@OldQty,0)<=0 AND @QtyOrigin>0))
  EXEC dbo.p_ComponentID_SynchronizeDates_OnWrite @ControlID=@SyncID,@Actor=@UserName,@IdentityChanged=@IdentityChanged;
 IF @OwnTran=1 COMMIT TRANSACTION;
 END TRY
 BEGIN CATCH
 IF @OwnTran=1 AND XACT_STATE()<>0 ROLLBACK TRANSACTION;
 ELSE IF @OwnTran=0 AND XACT_STATE()=1 ROLLBACK TRANSACTION ComponentIDWriteSync;
 THROW;
 END CATCH;
END;

GO
COMMIT TRANSACTION;
GO
