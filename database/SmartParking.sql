-- SmartParking D24: install only in a new, empty SQL Server database.
-- No customer data or passwords. Run once, using sqlcmd -b.
SET ANSI_NULLS ON; SET QUOTED_IDENTIFIER ON; SET ANSI_PADDING ON; SET ANSI_WARNINGS ON; SET CONCAT_NULL_YIELDS_NULL ON; SET ARITHABORT ON; SET NUMERIC_ROUNDABORT OFF;
GO
IF OBJECT_ID(N'[__EFMigrationsHistory]') IS NULL
BEGIN
    CREATE TABLE [__EFMigrationsHistory] (
        [MigrationId] nvarchar(150) NOT NULL,
        [ProductVersion] nvarchar(32) NOT NULL,
        CONSTRAINT [PK___EFMigrationsHistory] PRIMARY KEY ([MigrationId])
    );
END;
GO

BEGIN TRANSACTION;
CREATE TABLE [ParkingLots] (
    [Id] int NOT NULL IDENTITY,
    [OwnerId] int NOT NULL,
    [Name] nvarchar(150) NOT NULL,
    [Address] nvarchar(250) NOT NULL,
    [OpenHours] nvarchar(100) NOT NULL,
    [Status] nvarchar(20) NOT NULL,
    [GraceMinutes] int NOT NULL,
    [UnitMinutes] int NOT NULL,
    [PricePerUnit] decimal(18,2) NOT NULL,
    [MaxDailyPrice] decimal(18,2) NULL,
    [ExitWindowMinutes] int NOT NULL,
    [StaleSessionHours] int NOT NULL,
    [CreatedAt] datetime2 NOT NULL,
    CONSTRAINT [PK_ParkingLots] PRIMARY KEY ([Id])
);

CREATE TABLE [ParkingSessions] (
    [Id] bigint NOT NULL IDENTITY,
    [ParkingLotId] int NOT NULL,
    [LicensePlateRaw] nvarchar(30) NOT NULL,
    [LicensePlateNormalized] nvarchar(20) NOT NULL,
    [Status] nvarchar(20) NOT NULL,
    [CheckInAt] datetime2 NOT NULL,
    [PaidAt] datetime2 NULL,
    [CheckOutAt] datetime2 NULL,
    [AmountDue] decimal(18,2) NOT NULL,
    [AmountPaid] decimal(18,2) NOT NULL,
    [QuotedAmount] decimal(18,2) NULL,
    [QuoteExpiresAt] datetime2 NULL,
    [EntryImageUrl] nvarchar(500) NULL,
    [ExitImageUrl] nvarchar(500) NULL,
    [Note] nvarchar(500) NULL,
    [CreatedAt] datetime2 NOT NULL,
    [UpdatedAt] datetime2 NOT NULL,
    CONSTRAINT [PK_ParkingSessions] PRIMARY KEY ([Id]),
    CONSTRAINT [FK_ParkingSessions_ParkingLots_ParkingLotId] FOREIGN KEY ([ParkingLotId]) REFERENCES [ParkingLots] ([Id]) ON DELETE NO ACTION
);

CREATE TABLE [Users] (
    [Id] int NOT NULL IDENTITY,
    [Email] nvarchar(150) NOT NULL,
    [PasswordHash] nvarchar(max) NOT NULL,
    [FullName] nvarchar(120) NOT NULL,
    [Phone] nvarchar(20) NOT NULL,
    [Role] nvarchar(20) NOT NULL,
    [IsActive] bit NOT NULL,
    [ParkingLotId] int NULL,
    [CreatedAt] datetime2 NOT NULL,
    CONSTRAINT [PK_Users] PRIMARY KEY ([Id]),
    CONSTRAINT [FK_Users_ParkingLots_ParkingLotId] FOREIGN KEY ([ParkingLotId]) REFERENCES [ParkingLots] ([Id]) ON DELETE SET NULL
);

CREATE TABLE [PaymentTransactions] (
    [Id] bigint NOT NULL IDENTITY,
    [SessionId] bigint NOT NULL,
    [PaymentRef] nvarchar(50) NOT NULL,
    [Amount] decimal(18,2) NOT NULL,
    [Status] nvarchar(20) NOT NULL,
    [CreatedAt] datetime2 NOT NULL,
    [PaidAt] datetime2 NULL,
    CONSTRAINT [PK_PaymentTransactions] PRIMARY KEY ([Id]),
    CONSTRAINT [FK_PaymentTransactions_ParkingSessions_SessionId] FOREIGN KEY ([SessionId]) REFERENCES [ParkingSessions] ([Id]) ON DELETE CASCADE
);

CREATE INDEX [IX_ParkingLots_OwnerId] ON [ParkingLots] ([OwnerId]);

CREATE INDEX [IX_ParkingSessions_LicensePlateNormalized] ON [ParkingSessions] ([LicensePlateNormalized]);

CREATE INDEX [IX_ParkingSessions_ParkingLotId] ON [ParkingSessions] ([ParkingLotId]);

CREATE INDEX [IX_ParkingSessions_Status] ON [ParkingSessions] ([Status]);

CREATE UNIQUE INDEX [IX_PaymentTransactions_PaymentRef] ON [PaymentTransactions] ([PaymentRef]);

CREATE INDEX [IX_PaymentTransactions_SessionId] ON [PaymentTransactions] ([SessionId]);

CREATE UNIQUE INDEX [IX_Users_Email] ON [Users] ([Email]);

CREATE INDEX [IX_Users_ParkingLotId] ON [Users] ([ParkingLotId]);

ALTER TABLE [ParkingLots] ADD CONSTRAINT [FK_ParkingLots_Users_OwnerId] FOREIGN KEY ([OwnerId]) REFERENCES [Users] ([Id]) ON DELETE NO ACTION;

INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
VALUES (N'20261212094001_InitialHybridCreate', N'10.0.0');

COMMIT;
GO

BEGIN TRANSACTION;
ALTER TABLE [ParkingLots] ADD [MapCols] int NOT NULL DEFAULT 0;

ALTER TABLE [ParkingLots] ADD [MapRows] int NOT NULL DEFAULT 0;

CREATE TABLE [ParkingMapCells] (
    [Id] bigint NOT NULL IDENTITY,
    [ParkingLotId] int NOT NULL,
    [Row] int NOT NULL,
    [Col] int NOT NULL,
    [CellType] nvarchar(20) NOT NULL,
    [SlotCode] nvarchar(20) NULL,
    [Zone] nvarchar(50) NULL,
    [Status] nvarchar(20) NOT NULL,
    CONSTRAINT [PK_ParkingMapCells] PRIMARY KEY ([Id]),
    CONSTRAINT [FK_ParkingMapCells_ParkingLots_ParkingLotId] FOREIGN KEY ([ParkingLotId]) REFERENCES [ParkingLots] ([Id]) ON DELETE CASCADE
);

CREATE UNIQUE INDEX [IX_ParkingMapCells_ParkingLotId_Row_Col] ON [ParkingMapCells] ([ParkingLotId], [Row], [Col]);

INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
VALUES (N'20261212112256_AddCadMapCells', N'10.0.0');

COMMIT;
GO

BEGIN TRANSACTION;
DROP INDEX [IX_ParkingMapCells_ParkingLotId_Row_Col] ON [ParkingMapCells];

ALTER TABLE [ParkingMapCells] ADD [Floor] int NOT NULL DEFAULT 0;

CREATE UNIQUE INDEX [IX_ParkingMapCells_ParkingLotId_Floor_Row_Col] ON [ParkingMapCells] ([ParkingLotId], [Floor], [Row], [Col]);

INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
VALUES (N'20261212113806_AddFloorToCadMap', N'10.0.0');

COMMIT;
GO

BEGIN TRANSACTION;
ALTER TABLE [Users] ADD [Shift] nvarchar(50) NULL;

ALTER TABLE [ParkingLots] ADD [BankAccountName] nvarchar(120) NULL;

ALTER TABLE [ParkingLots] ADD [BankAccountNumber] nvarchar(40) NULL;

ALTER TABLE [ParkingLots] ADD [BankName] nvarchar(80) NULL;

ALTER TABLE [ParkingLots] ADD [ServicePlanExpiresAt] datetime2 NOT NULL DEFAULT '0001-01-01T00:00:00.0000000';

ALTER TABLE [ParkingLots] ADD [ServicePlanName] nvarchar(100) NOT NULL DEFAULT N'';

CREATE TABLE [ParkingDevices] (
    [Id] int NOT NULL IDENTITY,
    [ParkingLotId] int NOT NULL,
    [Name] nvarchar(120) NOT NULL,
    [DeviceType] nvarchar(30) NOT NULL,
    [Location] nvarchar(100) NOT NULL,
    [Status] nvarchar(20) NOT NULL,
    [LastCheckedAt] datetime2 NOT NULL,
    CONSTRAINT [PK_ParkingDevices] PRIMARY KEY ([Id]),
    CONSTRAINT [FK_ParkingDevices_ParkingLots_ParkingLotId] FOREIGN KEY ([ParkingLotId]) REFERENCES [ParkingLots] ([Id]) ON DELETE CASCADE
);

CREATE INDEX [IX_ParkingDevices_ParkingLotId] ON [ParkingDevices] ([ParkingLotId]);

INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
VALUES (N'20261212140704_AddOwnerFeatures', N'10.0.0');

COMMIT;
GO

BEGIN TRANSACTION;
ALTER TABLE [ParkingLots] ADD [ServicePackageId] int NULL;

CREATE TABLE [ServicePackages] (
    [PackageId] int NOT NULL IDENTITY,
    [PackageName] nvarchar(120) NOT NULL,
    [Description] nvarchar(500) NOT NULL,
    [Price] decimal(18,2) NOT NULL,
    [DurationDays] int NOT NULL,
    [MaxParkingLots] int NULL,
    [MaxSlotsPerLot] int NULL,
    [MaxLanes] int NULL,
    [MaxStaff] int NULL,
    [AllowAutoBarrier] bit NOT NULL,
    [AllowSlotSensor] bit NOT NULL,
    [AllowExportReport] bit NOT NULL,
    [IsActive] bit NOT NULL,
    CONSTRAINT [PK_ServicePackages] PRIMARY KEY ([PackageId])
);

CREATE INDEX [IX_ParkingLots_ServicePackageId] ON [ParkingLots] ([ServicePackageId]);

ALTER TABLE [ParkingLots] ADD CONSTRAINT [FK_ParkingLots_ServicePackages_ServicePackageId] FOREIGN KEY ([ServicePackageId]) REFERENCES [ServicePackages] ([PackageId]) ON DELETE SET NULL;

INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
VALUES (N'20261212142625_AddServicePackagesTable', N'10.0.0');

COMMIT;
GO

BEGIN TRANSACTION;
ALTER TABLE [ParkingDevices] ADD [StreamUrl] nvarchar(500) NULL;

INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
VALUES (N'20261212144503_AddDeviceStreamUrl', N'10.0.0');

COMMIT;
GO

BEGIN TRANSACTION;
ALTER TABLE [ParkingSessions] ADD [NeedsReview] bit NOT NULL DEFAULT CAST(0 AS bit);

ALTER TABLE [ParkingSessions] ADD [SlotId] bigint NULL;

ALTER TABLE [ParkingSessions] ADD [Ticket] uniqueidentifier NOT NULL DEFAULT (NEWID());

ALTER TABLE [ParkingLots] ADD [Capacity] int NULL;

ALTER TABLE [ParkingLots] ADD [DemoLocation] bit NOT NULL DEFAULT CAST(0 AS bit);

ALTER TABLE [ParkingLots] ADD [GateLatitude] float NULL;

ALTER TABLE [ParkingLots] ADD [GateLongitude] float NULL;

ALTER TABLE [ParkingLots] ADD [UsesMap] bit NOT NULL DEFAULT CAST(1 AS bit);

GO
UPDATE ParkingLots SET UsesMap=0, Capacity=10, DemoLocation=1,
    GateLatitude=18.6746, GateLongitude=105.6923
WHERE Id=1 AND Name=N'Bãi đỗ ô tô Trung Tâm TP. Vinh' AND MapRows=7 AND MapCols=10
    AND (SELECT COUNT(*) FROM ParkingMapCells WHERE ParkingLotId=1 AND Floor=1 AND CellType='SLOT')=10;
UPDATE ParkingLots SET DemoLocation=1, GateLatitude=18.6681, GateLongitude=105.6805
WHERE Id=2 AND Name=N'Bãi đỗ ô tô Vincom Vinh';
UPDATE ParkingLots SET DemoLocation=1, GateLatitude=18.6712, GateLongitude=105.6941
WHERE Id=3 AND Name=N'Bãi đỗ xe Hầm Ngầm Quảng Trường Vinh (Demo CAD)';

CREATE TABLE [Reservations] (
    [Id] bigint NOT NULL IDENTITY,
    [Code] uniqueidentifier NOT NULL,
    [ParkingLotId] int NOT NULL,
    [PhoneKey] nvarchar(64) NOT NULL,
    [Plate] nvarchar(20) NOT NULL,
    [Status] nvarchar(12) NOT NULL,
    [CreatedUtc] datetime2 NOT NULL,
    [ExpiresUtc] datetime2 NOT NULL,
    [ArrivedUtc] datetime2 NULL,
    [DistanceMeters] int NOT NULL,
    [TravelSeconds] int NOT NULL,
    [IsDemo] bit NOT NULL,
    [SessionId] bigint NULL,
    CONSTRAINT [PK_Reservations] PRIMARY KEY ([Id]),
    CONSTRAINT [FK_Reservations_ParkingLots_ParkingLotId] FOREIGN KEY ([ParkingLotId]) REFERENCES [ParkingLots] ([Id]) ON DELETE NO ACTION,
    CONSTRAINT [FK_Reservations_ParkingSessions_SessionId] FOREIGN KEY ([SessionId]) REFERENCES [ParkingSessions] ([Id]) ON DELETE NO ACTION
);

CREATE UNIQUE INDEX [IX_ParkingSessions_ParkingLotId_LicensePlateNormalized] ON [ParkingSessions] ([ParkingLotId], [LicensePlateNormalized]) WHERE [Status] IN ('PARKING','PAID');

CREATE UNIQUE INDEX [IX_ParkingSessions_SlotId] ON [ParkingSessions] ([SlotId]) WHERE [SlotId] IS NOT NULL AND [Status] IN ('PARKING','PAID');

CREATE UNIQUE INDEX [IX_ParkingSessions_Ticket] ON [ParkingSessions] ([Ticket]);

CREATE UNIQUE INDEX [IX_Reservations_Code] ON [Reservations] ([Code]);

CREATE INDEX [IX_Reservations_ParkingLotId_Status_ExpiresUtc] ON [Reservations] ([ParkingLotId], [Status], [ExpiresUtc]);

CREATE UNIQUE INDEX [IX_Reservations_PhoneKey] ON [Reservations] ([PhoneKey]) WHERE [Status] IN ('HELD','ARRIVED');

CREATE UNIQUE INDEX [IX_Reservations_Plate] ON [Reservations] ([Plate]) WHERE [Status] IN ('HELD','ARRIVED');

CREATE UNIQUE INDEX [IX_Reservations_SessionId] ON [Reservations] ([SessionId]) WHERE [SessionId] IS NOT NULL;

ALTER TABLE [ParkingSessions] ADD CONSTRAINT [FK_ParkingSessions_ParkingMapCells_SlotId] FOREIGN KEY ([SlotId]) REFERENCES [ParkingMapCells] ([Id]) ON DELETE NO ACTION;

INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
VALUES (N'20261215035415_NearbyReservations', N'10.0.0');

COMMIT;
GO

BEGIN TRANSACTION;
ALTER TABLE [Reservations] ADD [RequestId] uniqueidentifier NOT NULL DEFAULT (NEWID());

CREATE UNIQUE INDEX [IX_Reservations_RequestId] ON [Reservations] ([RequestId]);

INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
VALUES (N'20261215035949_UniqueReservationRequest', N'10.0.0');

COMMIT;
GO

BEGIN TRANSACTION;
ALTER TABLE [Users] ADD [SessionVersion] uniqueidentifier NOT NULL DEFAULT (NEWID());

CREATE TABLE [AuditEvents] (
    [Id] bigint NOT NULL IDENTITY,
    [OccurredUtc] datetime2 NOT NULL,
    [CorrelationId] uniqueidentifier NOT NULL,
    [ActorId] int NULL,
    [ActorRole] nvarchar(20) NOT NULL,
    [ParkingLotId] int NULL,
    [Action] nvarchar(48) NOT NULL,
    [TargetType] nvarchar(32) NOT NULL,
    [TargetId] bigint NOT NULL,
    [Reason] nvarchar(160) NOT NULL,
    [Changes] nvarchar(1000) NOT NULL,
    [Result] nvarchar(16) NOT NULL,
    CONSTRAINT [PK_AuditEvents] PRIMARY KEY ([Id])
);

CREATE INDEX [IX_AuditEvents_Action_OccurredUtc] ON [AuditEvents] ([Action], [OccurredUtc]);

CREATE INDEX [IX_AuditEvents_CorrelationId] ON [AuditEvents] ([CorrelationId]);

CREATE INDEX [IX_AuditEvents_ParkingLotId_OccurredUtc_Id] ON [AuditEvents] ([ParkingLotId], [OccurredUtc], [Id]);

INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
VALUES (N'20261215083315_PhaseOneAccessAudit', N'10.0.0');

COMMIT;
GO

BEGIN TRANSACTION;
ALTER TABLE [ParkingSessions] ADD [VehicleId] bigint NULL;

CREATE TABLE [Vehicles] (
    [Id] bigint NOT NULL IDENTITY,
    [Plate] nvarchar(20) NOT NULL,
    CONSTRAINT [PK_Vehicles] PRIMARY KEY ([Id]),
    CONSTRAINT [AK_Vehicles_Id_Plate] UNIQUE ([Id], [Plate]),
    CONSTRAINT [CK_Vehicles_Plate] CHECK (LEN([Plate]) BETWEEN 7 AND 9 AND DATALENGTH([Plate]) = 2 * LEN([Plate]) AND [Plate] COLLATE Latin1_General_100_BIN2 NOT LIKE '%[^A-Z0-9]%')
);

GO
INSERT INTO Vehicles (Plate)
SELECT LicensePlateNormalized FROM ParkingSessions
GROUP BY LicensePlateNormalized ORDER BY MIN(Id);

UPDATE s SET VehicleId = v.Id
FROM ParkingSessions s JOIN Vehicles v ON v.Plate = s.LicensePlateNormalized;

DECLARE @var nvarchar(max);
SELECT @var = QUOTENAME([d].[name])
FROM [sys].[default_constraints] [d]
INNER JOIN [sys].[columns] [c] ON [d].[parent_column_id] = [c].[column_id] AND [d].[parent_object_id] = [c].[object_id]
WHERE ([d].[parent_object_id] = OBJECT_ID(N'[ParkingSessions]') AND [c].[name] = N'VehicleId');
IF @var IS NOT NULL EXEC(N'ALTER TABLE [ParkingSessions] DROP CONSTRAINT ' + @var + ';');
ALTER TABLE [ParkingSessions] ALTER COLUMN [VehicleId] bigint NOT NULL;

DECLARE @var1 nvarchar(max);
SELECT @var1 = QUOTENAME([d].[name])
FROM [sys].[default_constraints] [d]
INNER JOIN [sys].[columns] [c] ON [d].[parent_column_id] = [c].[column_id] AND [d].[parent_object_id] = [c].[object_id]
WHERE ([d].[parent_object_id] = OBJECT_ID(N'[ParkingSessions]') AND [c].[name] = N'LicensePlateRaw');
IF @var1 IS NOT NULL EXEC(N'ALTER TABLE [ParkingSessions] DROP CONSTRAINT ' + @var1 + ';');
ALTER TABLE [ParkingSessions] DROP COLUMN [LicensePlateRaw];

CREATE INDEX [IX_ParkingSessions_VehicleId_LicensePlateNormalized] ON [ParkingSessions] ([VehicleId], [LicensePlateNormalized]);

CREATE UNIQUE INDEX [IX_Vehicles_Plate] ON [Vehicles] ([Plate]);

ALTER TABLE [ParkingSessions] ADD CONSTRAINT [FK_ParkingSessions_Vehicles_VehicleId_LicensePlateNormalized] FOREIGN KEY ([VehicleId], [LicensePlateNormalized]) REFERENCES [Vehicles] ([Id], [Plate]) ON DELETE NO ACTION;

INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
VALUES (N'20261215090433_PersistentVehicles', N'10.0.0');

COMMIT;
GO

BEGIN TRANSACTION;
ALTER TABLE [Vehicles] DROP CONSTRAINT [CK_Vehicles_Plate];

ALTER TABLE [Vehicles] ADD CONSTRAINT [CK_Vehicles_Plate] CHECK (DATALENGTH([Plate]) = 16 AND [Plate] COLLATE Latin1_General_100_BIN2 LIKE '[0-9][0-9][A-Z][0-9][0-9][0-9][0-9][0-9]');

ALTER TABLE [Reservations] ADD CONSTRAINT [CK_Reservations_Plate] CHECK (DATALENGTH([Plate]) = 16 AND [Plate] COLLATE Latin1_General_100_BIN2 LIKE '[0-9][0-9][A-Z][0-9][0-9][0-9][0-9][0-9]');

INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
VALUES (N'20261215091226_FixedCarPlateFormat', N'10.0.0');

COMMIT;
GO

BEGIN TRANSACTION;
ALTER TABLE [PaymentTransactions] ADD [CollectedById] int NULL;

ALTER TABLE [PaymentTransactions] ADD [Method] nvarchar(20) NULL;

ALTER TABLE [ParkingSessions] ADD [PhoneKey] nvarchar(64) NULL;

GO
UPDATE s SET PhoneKey = r.PhoneKey
FROM ParkingSessions s INNER JOIN Reservations r ON r.SessionId = s.Id
WHERE r.Status = 'USED' AND r.Plate = s.LicensePlateNormalized
  AND r.ParkingLotId = s.ParkingLotId AND s.Status IN ('PARKING','PAID');

CREATE TABLE [GatePhotos] (
    [SessionId] bigint NOT NULL,
    [Jpeg] varbinary(max) NOT NULL,
    CONSTRAINT [PK_GatePhotos] PRIMARY KEY ([SessionId]),
    CONSTRAINT [FK_GatePhotos_ParkingSessions_SessionId] FOREIGN KEY ([SessionId]) REFERENCES [ParkingSessions] ([Id]) ON DELETE CASCADE
);

INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
VALUES (N'20261215092531_TicketlessParking', N'10.0.0');

COMMIT;
GO

BEGIN TRANSACTION;
ALTER TABLE [Reservations] ADD [ResolutionReason] nvarchar(160) NULL;

ALTER TABLE [Reservations] ADD [ResolvedById] int NULL;

ALTER TABLE [Reservations] ADD [ResolvedUtc] datetime2 NULL;

ALTER TABLE [ParkingLots] ADD [StatusReason] nvarchar(200) NULL;

CREATE TABLE [Incidents] (
    [Id] bigint NOT NULL IDENTITY,
    [ParkingLotId] int NOT NULL,
    [Kind] nvarchar(32) NOT NULL,
    [TargetType] nvarchar(32) NOT NULL,
    [TargetId] bigint NOT NULL,
    [Status] nvarchar(16) NOT NULL,
    [Version] uniqueidentifier NOT NULL DEFAULT (NEWID()),
    [Summary] nvarchar(200) NOT NULL,
    [ClaimedById] int NULL,
    [ResolvedById] int NULL,
    [Resolution] nvarchar(32) NULL,
    [Conclusion] nvarchar(200) NULL,
    [CreatedUtc] datetime2 NOT NULL,
    [UpdatedUtc] datetime2 NULL,
    [ResolvedUtc] datetime2 NULL,
    CONSTRAINT [PK_Incidents] PRIMARY KEY ([Id]),
    CONSTRAINT [FK_Incidents_ParkingLots_ParkingLotId] FOREIGN KEY ([ParkingLotId]) REFERENCES [ParkingLots] ([Id]) ON DELETE NO ACTION
);

CREATE UNIQUE INDEX [IX_Incidents_ParkingLotId_Kind_TargetType_TargetId] ON [Incidents] ([ParkingLotId], [Kind], [TargetType], [TargetId]) WHERE [Status] IN ('OPEN','IN_PROGRESS');

CREATE INDEX [IX_Incidents_ParkingLotId_Status_CreatedUtc] ON [Incidents] ([ParkingLotId], [Status], [CreatedUtc]);

INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
VALUES (N'20261215110115_PhaseTwoOperationsIncidents', N'10.0.0');

COMMIT;
GO

BEGIN TRANSACTION;
ALTER TABLE [PaymentTransactions] ADD [IsSimulated] bit NOT NULL DEFAULT CAST(0 AS bit);

ALTER TABLE [ParkingSessions] ADD [AppliedExitWindowMinutes] int NULL;

ALTER TABLE [ParkingSessions] ADD [AppliedGraceMinutes] int NULL;

ALTER TABLE [ParkingSessions] ADD [AppliedMaxDailyPrice] decimal(18,2) NULL;

ALTER TABLE [ParkingSessions] ADD [AppliedPricePerUnit] decimal(18,2) NULL;

ALTER TABLE [ParkingSessions] ADD [AppliedUnitMinutes] int NULL;

ALTER TABLE [ParkingSessions] ADD [PricingVersion] int NOT NULL DEFAULT 0;

CREATE TABLE [ServiceRenewals] (
    [Id] bigint NOT NULL IDENTITY,
    [RequestId] uniqueidentifier NOT NULL,
    [ParkingLotId] int NOT NULL,
    [PackageId] int NULL,
    [PackageName] nvarchar(120) NOT NULL,
    [UnitPrice] decimal(18,2) NOT NULL,
    [Periods] int NOT NULL,
    [Amount] decimal(18,2) NOT NULL,
    [PreviousExpiresAt] datetime2 NOT NULL,
    [NewExpiresAt] datetime2 NOT NULL,
    [Source] nvarchar(24) NOT NULL,
    [IsSimulated] bit NOT NULL,
    [ActorId] int NOT NULL,
    [ActorRole] nvarchar(20) NOT NULL,
    [Reason] nvarchar(200) NULL,
    [CreatedAt] datetime2 NOT NULL,
    CONSTRAINT [PK_ServiceRenewals] PRIMARY KEY ([Id]),
    CONSTRAINT [FK_ServiceRenewals_ParkingLots_ParkingLotId] FOREIGN KEY ([ParkingLotId]) REFERENCES [ParkingLots] ([Id]) ON DELETE NO ACTION,
    CONSTRAINT [FK_ServiceRenewals_ServicePackages_PackageId] FOREIGN KEY ([PackageId]) REFERENCES [ServicePackages] ([PackageId]) ON DELETE SET NULL
);

CREATE INDEX [IX_ServiceRenewals_PackageId] ON [ServiceRenewals] ([PackageId]);

CREATE INDEX [IX_ServiceRenewals_ParkingLotId_CreatedAt] ON [ServiceRenewals] ([ParkingLotId], [CreatedAt]);

CREATE UNIQUE INDEX [IX_ServiceRenewals_RequestId] ON [ServiceRenewals] ([RequestId]);

INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
VALUES (N'20261215141638_PhaseThreePricingReconciliation', N'10.0.0');

COMMIT;
GO

BEGIN TRANSACTION;
CREATE TABLE [GateReadings] (
    [SessionId] bigint NOT NULL,
    [IsExit] bit NOT NULL,
    [RequestId] uniqueidentifier NOT NULL,
    [StaffId] int NULL,
    [RecordedUtc] datetime2 NOT NULL,
    [OcrPlate] nvarchar(12) NULL,
    [ConfirmedPlate] nvarchar(12) NOT NULL,
    [Confidence] int NULL,
    [Reason] nvarchar(140) NULL,
    CONSTRAINT [PK_GateReadings] PRIMARY KEY ([SessionId], [IsExit]),
    CONSTRAINT [FK_GateReadings_ParkingSessions_SessionId] FOREIGN KEY ([SessionId]) REFERENCES [ParkingSessions] ([Id]) ON DELETE CASCADE
);

CREATE INDEX [IX_GateReadings_RecordedUtc] ON [GateReadings] ([RecordedUtc]);

CREATE UNIQUE INDEX [IX_GateReadings_RequestId] ON [GateReadings] ([RequestId]);

INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
VALUES (N'20261220015813_GateReadings', N'10.0.0');

COMMIT;
GO

BEGIN TRANSACTION;
CREATE TABLE [AlertReads] (
    [UserId] int NOT NULL,
    [ParkingLotId] int NOT NULL,
    [Kind] nvarchar(16) NOT NULL,
    [Revision] nvarchar(64) NOT NULL,
    [ReadUtc] datetime2 NOT NULL,
    CONSTRAINT [PK_AlertReads] PRIMARY KEY ([UserId], [ParkingLotId], [Kind]),
    CONSTRAINT [FK_AlertReads_ParkingLots_ParkingLotId] FOREIGN KEY ([ParkingLotId]) REFERENCES [ParkingLots] ([Id]) ON DELETE NO ACTION,
    CONSTRAINT [FK_AlertReads_Users_UserId] FOREIGN KEY ([UserId]) REFERENCES [Users] ([Id]) ON DELETE CASCADE
);

CREATE INDEX [IX_AlertReads_ParkingLotId] ON [AlertReads] ([ParkingLotId]);

INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
VALUES (N'20261220093733_AlertReads', N'10.0.0');

COMMIT;
GO

BEGIN TRANSACTION;
CREATE TABLE [CapacityPoints] (
    [Id] bigint NOT NULL IDENTITY,
    [ParkingLotId] int NOT NULL,
    [EffectiveUtc] datetime2 NOT NULL,
    [Spaces] int NOT NULL,
    CONSTRAINT [PK_CapacityPoints] PRIMARY KEY ([Id]),
    CONSTRAINT [FK_CapacityPoints_ParkingLots_ParkingLotId] FOREIGN KEY ([ParkingLotId]) REFERENCES [ParkingLots] ([Id]) ON DELETE NO ACTION
);

CREATE INDEX [IX_CapacityPoints_ParkingLotId_EffectiveUtc] ON [CapacityPoints] ([ParkingLotId], [EffectiveUtc]);

INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
VALUES (N'20261220094655_CapacityPoints', N'10.0.0');

COMMIT;
GO

BEGIN TRANSACTION;
ALTER TABLE [ParkingLots] ADD [GateVerifiedUtc] datetime2 NULL;

CREATE TABLE [GateCameras] (
    [DeviceId] int NOT NULL,
    [GateCode] nvarchar(32) NOT NULL,
    [Direction] nvarchar(8) NOT NULL,
    CONSTRAINT [PK_GateCameras] PRIMARY KEY ([DeviceId]),
    CONSTRAINT [CK_GateCameras_Direction] CHECK ([Direction] IN ('IN','OUT')),
    CONSTRAINT [FK_GateCameras_ParkingDevices_DeviceId] FOREIGN KEY ([DeviceId]) REFERENCES [ParkingDevices] ([Id]) ON DELETE CASCADE
);

CREATE UNIQUE INDEX [IX_GateCameras_GateCode] ON [GateCameras] ([GateCode]);

INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
VALUES (N'20261223071524_GateCameraProfiles', N'10.0.0');

COMMIT;
GO

BEGIN TRANSACTION;
ALTER TABLE [ParkingSessions] ADD [SlotCameraId] int NULL;

ALTER TABLE [ParkingSessions] ADD [SlotConfidence] float NULL;

ALTER TABLE [ParkingSessions] ADD [SlotObservedUtc] datetime2 NULL;

ALTER TABLE [ParkingSessions] ADD [SlotSource] nvarchar(20) NULL;

ALTER TABLE [ParkingLots] ADD [AiSlotMonitoringEnabled] bit NOT NULL DEFAULT CAST(0 AS bit);

ALTER TABLE [ParkingLots] ADD [OutdoorSingleLevel] bit NOT NULL DEFAULT CAST(0 AS bit);

CREATE TABLE [SlotCameraRois] (
    [Id] int NOT NULL IDENTITY,
    [ParkingLotId] int NOT NULL,
    [DeviceId] int NOT NULL,
    [SlotId] bigint NOT NULL,
    [X] float NOT NULL,
    [Y] float NOT NULL,
    [Width] float NOT NULL,
    [Height] float NOT NULL,
    [IsActive] bit NOT NULL,
    CONSTRAINT [PK_SlotCameraRois] PRIMARY KEY ([Id]),
    CONSTRAINT [FK_SlotCameraRois_ParkingDevices_DeviceId] FOREIGN KEY ([DeviceId]) REFERENCES [ParkingDevices] ([Id]) ON DELETE NO ACTION,
    CONSTRAINT [FK_SlotCameraRois_ParkingLots_ParkingLotId] FOREIGN KEY ([ParkingLotId]) REFERENCES [ParkingLots] ([Id]) ON DELETE NO ACTION,
    CONSTRAINT [FK_SlotCameraRois_ParkingMapCells_SlotId] FOREIGN KEY ([SlotId]) REFERENCES [ParkingMapCells] ([Id]) ON DELETE NO ACTION
);

CREATE TABLE [SlotObservations] (
    [Id] bigint NOT NULL IDENTITY,
    [EventId] uniqueidentifier NOT NULL,
    [ParkingLotId] int NOT NULL,
    [DeviceId] int NOT NULL,
    [SlotId] bigint NOT NULL,
    [SessionId] bigint NULL,
    [PlateNormalized] nvarchar(20) NULL,
    [Confidence] float NOT NULL,
    [StableFrames] int NOT NULL,
    [ObservedUtc] datetime2 NOT NULL,
    [Status] nvarchar(30) NOT NULL,
    [Note] nvarchar(250) NULL,
    [CreatedUtc] datetime2 NOT NULL,
    CONSTRAINT [PK_SlotObservations] PRIMARY KEY ([Id]),
    CONSTRAINT [FK_SlotObservations_ParkingDevices_DeviceId] FOREIGN KEY ([DeviceId]) REFERENCES [ParkingDevices] ([Id]) ON DELETE NO ACTION,
    CONSTRAINT [FK_SlotObservations_ParkingLots_ParkingLotId] FOREIGN KEY ([ParkingLotId]) REFERENCES [ParkingLots] ([Id]) ON DELETE NO ACTION,
    CONSTRAINT [FK_SlotObservations_ParkingMapCells_SlotId] FOREIGN KEY ([SlotId]) REFERENCES [ParkingMapCells] ([Id]) ON DELETE NO ACTION,
    CONSTRAINT [FK_SlotObservations_ParkingSessions_SessionId] FOREIGN KEY ([SessionId]) REFERENCES [ParkingSessions] ([Id]) ON DELETE NO ACTION
);

CREATE UNIQUE INDEX [IX_SlotCameraRois_DeviceId_SlotId] ON [SlotCameraRois] ([DeviceId], [SlotId]);

CREATE INDEX [IX_SlotCameraRois_ParkingLotId] ON [SlotCameraRois] ([ParkingLotId]);

CREATE INDEX [IX_SlotCameraRois_SlotId] ON [SlotCameraRois] ([SlotId]);

CREATE INDEX [IX_SlotObservations_DeviceId] ON [SlotObservations] ([DeviceId]);

CREATE UNIQUE INDEX [IX_SlotObservations_EventId] ON [SlotObservations] ([EventId]);

CREATE INDEX [IX_SlotObservations_ParkingLotId_Status_ObservedUtc] ON [SlotObservations] ([ParkingLotId], [Status], [ObservedUtc]);

CREATE INDEX [IX_SlotObservations_SessionId] ON [SlotObservations] ([SessionId]);

CREATE INDEX [IX_SlotObservations_SlotId] ON [SlotObservations] ([SlotId]);

INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
VALUES (N'20261227140821_OutdoorLotSlotTracking', N'10.0.0');

COMMIT;
GO

BEGIN TRANSACTION;
ALTER TABLE [Reservations] ADD [DepositAmount] decimal(18,2) NOT NULL DEFAULT 0.0;

ALTER TABLE [Reservations] ADD [DepositCredit] decimal(18,2) NOT NULL DEFAULT 0.0;

ALTER TABLE [Reservations] ADD [DepositPaidUtc] datetime2 NULL;

ALTER TABLE [Reservations] ADD [DepositRefund] decimal(18,2) NOT NULL DEFAULT 0.0;

ALTER TABLE [Reservations] ADD [DepositResolvedUtc] datetime2 NULL;

ALTER TABLE [Reservations] ADD [DepositStatus] nvarchar(12) NULL;

INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
VALUES (N'20261228030759_D09ReservationDeposit', N'10.0.0');

COMMIT;
GO

BEGIN TRANSACTION;
DECLARE @var2 nvarchar(max);
SELECT @var2 = QUOTENAME([d].[name])
FROM [sys].[default_constraints] [d]
INNER JOIN [sys].[columns] [c] ON [d].[parent_column_id] = [c].[column_id] AND [d].[parent_object_id] = [c].[object_id]
WHERE ([d].[parent_object_id] = OBJECT_ID(N'[ParkingLots]') AND [c].[name] = N'UsesMap');
IF @var2 IS NOT NULL EXEC(N'ALTER TABLE [ParkingLots] DROP CONSTRAINT ' + @var2 + ';');
ALTER TABLE [ParkingLots] ADD DEFAULT CAST(0 AS bit) FOR [UsesMap];

ALTER TABLE [Reservations] ADD CONSTRAINT [CK_Reservations_DepositStatus] CHECK ([DepositStatus] IS NULL OR [DepositStatus] COLLATE Latin1_General_100_BIN2 IN ('HELD','APPLIED','REFUNDED','FORFEITED'));

ALTER TABLE [Reservations] ADD CONSTRAINT [CK_Reservations_Status] CHECK ([Status] COLLATE Latin1_General_100_BIN2 IN ('HELD','ARRIVED','USED','EXPIRED','CANCELLED'));

ALTER TABLE [PaymentTransactions] ADD CONSTRAINT [CK_PaymentTransactions_Status] CHECK ([Status] COLLATE Latin1_General_100_BIN2 IN ('PENDING','COMPLETED','FAILED'));

ALTER TABLE [ParkingSessions] ADD CONSTRAINT [CK_ParkingSessions_Status] CHECK ([Status] COLLATE Latin1_General_100_BIN2 IN ('PARKING','PAID','COMPLETED','EXPIRED','CANCELLED'));

ALTER TABLE [ParkingLots] ADD CONSTRAINT [CK_ParkingLots_Status] CHECK ([Status] COLLATE Latin1_General_100_BIN2 IN ('PENDING','APPROVED','REJECTED','SUSPENDED'));

ALTER TABLE [ParkingDevices] ADD CONSTRAINT [CK_ParkingDevices_Status] CHECK ([Status] COLLATE Latin1_General_100_BIN2 IN ('ONLINE','OFFLINE','MAINTENANCE'));

ALTER TABLE [Incidents] ADD CONSTRAINT [CK_Incidents_Status] CHECK ([Status] COLLATE Latin1_General_100_BIN2 IN ('OPEN','IN_PROGRESS','RESOLVED'));


UPDATE d SET [Status] = N'OFFLINE'
OUTPUT SYSUTCDATETIME(), NEWID(), NULL, N'SYSTEM', inserted.ParkingLotId,
       N'Device.Edit', N'ParkingDevice', inserted.Id, N'D24: Ngừng thiết bị vật lý chưa triển khai',
       N'Status: ONLINE -> OFFLINE', N'SUCCESS'
INTO dbo.AuditEvents (OccurredUtc, CorrelationId, ActorId, ActorRole, ParkingLotId, Action, TargetType, TargetId, Reason, Changes, Result)
FROM dbo.ParkingDevices AS d
JOIN dbo.ParkingLots AS l ON l.Id = d.ParkingLotId
WHERE l.UsesMap = 0 AND d.DeviceType IN (N'BARRIER', N'SENSOR') AND d.Status = N'ONLINE';

INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
VALUES (N'20261228155319_D24GateOnlyDefaultsAndStatuses', N'10.0.0');

COMMIT;
GO
