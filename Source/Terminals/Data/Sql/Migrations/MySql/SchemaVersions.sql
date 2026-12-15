-- Registry of applied schema migrations, created before any other migration.
CREATE TABLE [SchemaVersions] (
    [Version] int NOT NULL,
    [Description] varchar(255) NOT NULL,
    [AppliedOn] datetime(3) NOT NULL,
    CONSTRAINT [PK_SchemaVersions] PRIMARY KEY ([Version])
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;
