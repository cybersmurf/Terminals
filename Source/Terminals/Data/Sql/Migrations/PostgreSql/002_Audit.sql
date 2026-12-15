-- Audit of changes: who changed the favorite last time, when and from which workstation.
-- History records also the readable user name and the workstation of each connection.

ALTER TABLE [Favorites]
    ADD COLUMN [ModifiedAt] timestamp(3) NULL,
    ADD COLUMN [ModifiedBy] varchar(255) NULL,
    ADD COLUMN [ModifiedFrom] varchar(255) NULL;

ALTER TABLE [History]
    ADD COLUMN [UserName] varchar(255) NULL,
    ADD COLUMN [MachineName] varchar(255) NULL;
