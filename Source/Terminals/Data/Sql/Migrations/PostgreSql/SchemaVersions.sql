-- Registry of applied schema migrations, created before any other migration.
CREATE TABLE [SchemaVersions] (
    [Version] integer NOT NULL,
    [Description] varchar(255) NOT NULL,
    [AppliedOn] timestamp NOT NULL,
    CONSTRAINT [PK_SchemaVersions] PRIMARY KEY ([Version])
);
