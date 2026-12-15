-- Private and shared items and permissions of folders (groups) for Windows accounts and AD groups.
-- OwnerSid is the security identifier of the account, which created the item. Private item is visible only to its owner.
-- GroupPermissions without GroupId apply to the whole database. Permission: 1 = read, 2 = edit, 3 = manage.

ALTER TABLE [Favorites]
    ADD COLUMN [OwnerSid] varchar(184) NULL,
    ADD COLUMN [IsPrivate] tinyint(1) NOT NULL DEFAULT 0;

ALTER TABLE [Groups]
    ADD COLUMN [OwnerSid] varchar(184) NULL,
    ADD COLUMN [IsPrivate] tinyint(1) NOT NULL DEFAULT 0;

ALTER TABLE [Credentials]
    ADD COLUMN [OwnerSid] varchar(184) NULL,
    ADD COLUMN [IsPrivate] tinyint(1) NOT NULL DEFAULT 0;

CREATE TABLE [GroupPermissions] (
    [Id] int NOT NULL AUTO_INCREMENT,
    [GroupId] int NULL,
    [PrincipalSid] varchar(184) NOT NULL,
    [PrincipalName] varchar(255) NULL,
    [Permission] int NOT NULL,
    CONSTRAINT [PK_GroupPermissions] PRIMARY KEY ([Id]),
    CONSTRAINT [FK_GroupPermissions_Groups] FOREIGN KEY ([GroupId])
        REFERENCES [Groups] ([Id]) ON DELETE CASCADE
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;
