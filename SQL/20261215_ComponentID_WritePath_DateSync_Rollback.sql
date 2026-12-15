USE [UnigenTrax];
GO
:ON ERROR EXIT
SET XACT_ABORT ON;
BEGIN TRANSACTION;
GO
ALTER PROC [dbo].[p_updateOriginQty]
@QtyPerPackage int,
@UserName nVARCHAR(50),
@ControlID nVARCHAR(50)
as
set nocount on 


update  ComponentIDController_WH set  OriginQty=@QtyPerPackage, UserName=@UserName 
where dbo.ComponentIDController_WH.ControlID =@ControlID  









GO
ALTER PROC [dbo].[p_updateQtyPackage]
@QtyPerPackage int,
@UserName nVARCHAR(20),
@ControlID nVARCHAR(50),
@OriginQty int
as
set nocount on 


update  ComponentIDController_WH set  QtyPerPackage =@QtyPerPackage, OriginQty=@OriginQty, UserName=@UserName 
where dbo.ComponentIDController_WH.ControlID =@ControlID 









GO
ALTER PROC dbo.p_updateQty_reduce
@QtyPerPackage int,
@QtyOrigin int,
@UserName NVARCHAR(20),
@ControlID int
AS
BEGIN
    SET NOCOUNT ON;

    UPDATE ComponentIDController_WH
    SET QtyPerPackage=@QtyPerPackage,
        OriginQty=@QtyOrigin,
        UpdateBy=@UserName,
		UpdateDate =Getdate()
    WHERE ControlID = @ControlID;
END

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
END

GO
DROP PROCEDURE IF EXISTS dbo.p_ComponentID_SynchronizeDates_OnWrite;
COMMIT TRANSACTION;
GO
