-- Audit of changes: who changed the favorite last time, when and from which workstation.
-- History records also the readable user name and the workstation of each connection.
-- SQLite adds only one column by each statement.

ALTER TABLE [Favorites] ADD COLUMN [ModifiedAt] TEXT NULL;
ALTER TABLE [Favorites] ADD COLUMN [ModifiedBy] TEXT NULL;
ALTER TABLE [Favorites] ADD COLUMN [ModifiedFrom] TEXT NULL;

ALTER TABLE [History] ADD COLUMN [UserName] TEXT NULL;
ALTER TABLE [History] ADD COLUMN [MachineName] TEXT NULL;
