-- Private and shared items and permissions of folders (groups) for Windows accounts and AD groups.
-- OwnerSid is the security identifier of the account, which created the item. Private item is visible only to its owner.
-- GroupPermissions without GroupId apply to the whole database. Permission: 1 = read, 2 = edit, 3 = manage.
-- SQLite adds only one column by each statement.

ALTER TABLE [Favorites] ADD COLUMN [OwnerSid] TEXT NULL;
ALTER TABLE [Favorites] ADD COLUMN [IsPrivate] INTEGER NOT NULL DEFAULT 0;

ALTER TABLE [Groups] ADD COLUMN [OwnerSid] TEXT NULL;
ALTER TABLE [Groups] ADD COLUMN [IsPrivate] INTEGER NOT NULL DEFAULT 0;

ALTER TABLE [Credentials] ADD COLUMN [OwnerSid] TEXT NULL;
ALTER TABLE [Credentials] ADD COLUMN [IsPrivate] INTEGER NOT NULL DEFAULT 0;

CREATE TABLE [GroupPermissions] (
    [Id] INTEGER NOT NULL PRIMARY KEY AUTOINCREMENT,
    [GroupId] INTEGER NULL,
    [PrincipalSid] TEXT NOT NULL,
    [PrincipalName] TEXT NULL,
    [Permission] INTEGER NOT NULL,
    CONSTRAINT [FK_GroupPermissions_Groups] FOREIGN KEY ([GroupId])
        REFERENCES [Groups] ([Id]) ON DELETE CASCADE
);
