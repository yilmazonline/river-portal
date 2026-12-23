/* ==========================================================================
   69) KULLANICI TALEPLERI (giris ekranindan "Kullanici Talebi Olustur")
   - AccessCodes: e-posta dogrulama kodlari. Kodun kendisi degil ozeti (HMAC) saklanir; 10 dakika gecerli,
     en fazla 5 deneme, tek kullanim. IP adresi de yalniz ozet olarak tutulur (hiz siniri icin).
     2 gunden eski satirlar yeni kod istenirken uygulama tarafindan silinir.
   - AccessRequests: e-postasi dogrulanmis talepler. Vendor ana sayfasinda onaylanir ya da reddedilir.
     Ayni e-posta icin ayni anda yalniz bir bekleyen talep olabilir (AR_UX_Pending).
   Yalniz yeni tablo ekler; mevcut veriye dokunmaz. Tekrar calistirmaya dayanikli. Kisitlar AR_ onekli.
   ========================================================================== */
USE PARTNER;
GO
SET QUOTED_IDENTIFIER ON;
SET ANSI_NULLS ON;
GO
IF OBJECT_ID('dbo.AccessCodes', 'U') IS NULL
CREATE TABLE dbo.AccessCodes
(
    CodeId     INT IDENTITY(1,1) NOT NULL CONSTRAINT AR_PK_Code PRIMARY KEY,
    Token      UNIQUEIDENTIFIER  NOT NULL CONSTRAINT AR_UQ_Token UNIQUE,
    Email      NVARCHAR(256)     NOT NULL,
    CodeHash   NVARCHAR(64)      NOT NULL,
    IpHash     NVARCHAR(64)      NOT NULL,
    Attempts   INT               NOT NULL CONSTRAINT AR_DF_Att DEFAULT(0),
    CreatedAt  DATETIME2(0)      NOT NULL CONSTRAINT AR_DF_CodeAt DEFAULT(SYSUTCDATETIME()),
    ExpiresAt  DATETIME2(0)      NOT NULL,
    UsedAt     DATETIME2(0)      NULL
);
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'AR_IX_CodeAt') CREATE INDEX AR_IX_CodeAt ON dbo.AccessCodes(CreatedAt) INCLUDE (Email, IpHash);
GO
IF OBJECT_ID('dbo.AccessRequests', 'U') IS NULL
CREATE TABLE dbo.AccessRequests
(
    RequestId    INT IDENTITY(1,1) NOT NULL CONSTRAINT AR_PK_Req PRIMARY KEY,
    CompanyName  NVARCHAR(200)  NOT NULL,                 -- talep edenin yazdigi firma adi
    FullName     NVARCHAR(150)  NOT NULL,
    Phone        NVARCHAR(40)   NOT NULL,
    Email        NVARCHAR(256)  NOT NULL,                 -- dogrulanmis adres
    JobRole      NVARCHAR(100)  NOT NULL,                 -- firmadaki gorevi (serbest metin)
    Culture      NVARCHAR(5)    NOT NULL CONSTRAINT AR_DF_Cul DEFAULT(N'tr'),
    Status       NVARCHAR(10)   NOT NULL CONSTRAINT AR_DF_St DEFAULT(N'pending'),
    CreatedAt    DATETIME2(0)   NOT NULL CONSTRAINT AR_DF_ReqAt DEFAULT(SYSUTCDATETIME()),
    DecidedBy    INT            NULL,
    DecidedAt    DATETIME2(0)   NULL,
    RejectReason NVARCHAR(1000) NULL,
    CompanyId    INT            NULL,                     -- onayda secilen firma
    GrantedRole  NVARCHAR(20)   NULL,                     -- onayda verilen rol
    UserId       INT            NULL,                     -- olusan kullanici
    CONSTRAINT AR_CK_St CHECK (Status IN (N'pending', N'approved', N'rejected'))
);
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'AR_UX_Pending') CREATE UNIQUE INDEX AR_UX_Pending ON dbo.AccessRequests(Email) WHERE Status = N'pending';
GO
PRINT N'Kullanıcı talepleri tabloları hazır.';
GO
