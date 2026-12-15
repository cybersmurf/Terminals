-- Private and shared items and permissions of folders (groups) for Windows accounts and AD groups.
-- OwnerSid is the security identifier of the account, which created the item. Private item is visible only to its owner.
-- GroupPermissions without GroupId apply to the whole database. Permission: 1 = read, 2 = edit, 3 = manage.

ALTER TABLE [Favorites] ADD [OwnerSid] nvarchar(184) NULL, [IsPrivate] bit NOT NULL CONSTRAINT [DF_Favorites_IsPrivate] DEFAULT (0);

ALTER TABLE [Groups] ADD [OwnerSid] nvarchar(184) NULL, [IsPrivate] bit NOT NULL CONSTRAINT [DF_Groups_IsPrivate] DEFAULT (0);

ALTER TABLE [Credentials] ADD [OwnerSid] nvarchar(184) NULL, [IsPrivate] bit NOT NULL CONSTRAINT [DF_Credentials_IsPrivate] DEFAULT (0);

CREATE TABLE [GroupPermissions] (
    [Id] int IDENTITY(1,1) NOT NULL,
    [GroupId] int NULL,
    [PrincipalSid] nvarchar(184) NOT NULL,
    [PrincipalName] nvarchar(255) NULL,
    [Permission] int NOT NULL,
    CONSTRAINT [PK_GroupPermissions] PRIMARY KEY ([Id]),
    CONSTRAINT [FK_GroupPermissions_Groups] FOREIGN KEY ([GroupId])
        REFERENCES [Groups] ([Id]) ON DELETE CASCADE
);
