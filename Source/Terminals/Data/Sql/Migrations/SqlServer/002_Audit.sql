-- Audit of changes: who changed the favorite last time, when and from which workstation.
-- History records also the readable user name and the workstation of each connection.

ALTER TABLE [Favorites] ADD [ModifiedAt] datetime NULL, [ModifiedBy] nvarchar(255) NULL, [ModifiedFrom] nvarchar(255) NULL;

ALTER TABLE [History] ADD [UserName] nvarchar(255) NULL, [MachineName] nvarchar(255) NULL;
