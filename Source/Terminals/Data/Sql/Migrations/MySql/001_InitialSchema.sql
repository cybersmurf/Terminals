-- Schema of Terminals database version 1 for MySQL 8 and MariaDB 10.5 or newer,
-- equivalent to the SQL Server schema.
-- Version replaces SQL Server timestamp, the server updates it with each change of the row.
-- MySQL commits DDL statements immediately, so this migration is not atomic.
-- Comments must not contain apostrophes, because the identifiers are translated from brackets.

CREATE TABLE [CredentialBase] (
    [Id] int NOT NULL AUTO_INCREMENT,
    [EncryptedUserName] longtext NULL,
    [EncryptedDomain] longtext NULL,
    [EncryptedPassword] longtext NULL,
    CONSTRAINT [PK_CredentialBase] PRIMARY KEY ([Id])
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;

CREATE TABLE [Credentials] (
    [Id] int NOT NULL,
    [Name] varchar(255) NOT NULL,
    CONSTRAINT [PK_Credentials] PRIMARY KEY ([Id]),
    CONSTRAINT [FK_Credentials_CredentialBase] FOREIGN KEY ([Id])
        REFERENCES [CredentialBase] ([Id]) ON DELETE CASCADE ON UPDATE CASCADE
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;

CREATE TABLE [Favorites] (
    [Id] int NOT NULL AUTO_INCREMENT,
    [Name] varchar(255) NOT NULL,
    [Protocol] varchar(10) NOT NULL,
    [Port] int NOT NULL,
    [ServerName] varchar(255) NOT NULL,
    [NewWindow] tinyint(1) NOT NULL,
    [DesktopShare] varchar(255) NULL,
    [Notes] varchar(500) NULL,
    [ProtocolProperties] longtext NULL,
    [IconData] longblob NULL,
    [Version] datetime(6) NOT NULL DEFAULT CURRENT_TIMESTAMP(6) ON UPDATE CURRENT_TIMESTAMP(6),
    CONSTRAINT [PK_Favorites] PRIMARY KEY ([Id])
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;

CREATE TABLE [Groups] (
    [Id] int NOT NULL AUTO_INCREMENT,
    [ParentId] int NULL,
    [Name] varchar(255) NOT NULL,
    [Version] datetime(6) NOT NULL DEFAULT CURRENT_TIMESTAMP(6) ON UPDATE CURRENT_TIMESTAMP(6),
    CONSTRAINT [PK_Groups] PRIMARY KEY ([Id]),
    CONSTRAINT [FK_Groups_Groups] FOREIGN KEY ([ParentId]) REFERENCES [Groups] ([Id])
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;

CREATE TABLE [FavoritesInGroup] (
    [FavoriteId] int NOT NULL,
    [GroupId] int NOT NULL,
    CONSTRAINT [PK_FavoritesInGroup] PRIMARY KEY ([FavoriteId], [GroupId]),
    CONSTRAINT [FK_FavoritesInGroup_Favorites] FOREIGN KEY ([FavoriteId])
        REFERENCES [Favorites] ([Id]) ON DELETE CASCADE ON UPDATE CASCADE,
    CONSTRAINT [FK_FavoritesInGroup_Groups] FOREIGN KEY ([GroupId])
        REFERENCES [Groups] ([Id]) ON DELETE CASCADE ON UPDATE CASCADE
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;

CREATE TABLE [BeforeConnectExecute] (
    [FavoriteId] int NOT NULL,
    [Enabled] tinyint(1) NOT NULL,
    [Command] varchar(255) NULL,
    [CommandArguments] varchar(255) NULL,
    [InitialDirectory] varchar(255) NULL,
    [WaitForExit] tinyint(1) NOT NULL,
    CONSTRAINT [PK_BeforeConnectExecute] PRIMARY KEY ([FavoriteId]),
    CONSTRAINT [FK_BeforeConnectExecute_Favorites] FOREIGN KEY ([FavoriteId])
        REFERENCES [Favorites] ([Id]) ON DELETE CASCADE ON UPDATE CASCADE
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;

CREATE TABLE [DisplayOptions] (
    [FavoriteId] int NOT NULL,
    [Height] int NULL,
    [Width] int NULL,
    [Size] tinyint unsigned NULL,
    [Colors] tinyint unsigned NULL,
    CONSTRAINT [PK_DisplayOptions] PRIMARY KEY ([FavoriteId]),
    CONSTRAINT [FK_DisplayOptions_Favorites] FOREIGN KEY ([FavoriteId])
        REFERENCES [Favorites] ([Id]) ON DELETE CASCADE ON UPDATE CASCADE
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;

CREATE TABLE [Security] (
    [FavoriteId] int NOT NULL,
    [CredentialId] int NULL,
    [CredentialBaseId] int NULL,
    CONSTRAINT [PK_Security] PRIMARY KEY ([FavoriteId]),
    CONSTRAINT [FK_Security_Favorites] FOREIGN KEY ([FavoriteId])
        REFERENCES [Favorites] ([Id]) ON DELETE CASCADE ON UPDATE CASCADE,
    CONSTRAINT [FK_Security_CredentialBase] FOREIGN KEY ([CredentialBaseId]) REFERENCES [CredentialBase] ([Id])
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;

CREATE TABLE [History] (
    [FavoriteId] int NOT NULL,
    [Date] datetime(3) NOT NULL,
    [UserSid] varchar(255) NOT NULL,
    CONSTRAINT [PK_History] PRIMARY KEY ([FavoriteId], [Date], [UserSid]),
    CONSTRAINT [FK_History_Favorites] FOREIGN KEY ([FavoriteId])
        REFERENCES [Favorites] ([Id]) ON DELETE CASCADE ON UPDATE CASCADE
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;

CREATE TABLE [Options] (
    [PropertyName] varchar(20) NOT NULL,
    [Value] longtext NULL,
    CONSTRAINT [PK_Options] PRIMARY KEY ([PropertyName])
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;

INSERT INTO [Options] ([PropertyName], [Value]) VALUES ('MasterPasswordKey', NULL);
