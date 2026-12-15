# Terminals – analýza, vize a plán rozvoje

*Stav k 15. 12. 2026. Analýza vychází z `master` (7c4b2ba) a z větve `origin/46-putty` (a0eddf1).*

## 1. Shrnutí

- **Co to je:** WinForms klient pro správu mnoha vzdálených připojení v záložkách (RDP, VNC, VMRC, SSH, Telnet, ICA, HTTP/S). Asi 127 tis. řádků C#, z toho 49 tis. v hlavním projektu `Terminals`. Poslední vydání 4.0.1 (2017), projekt hledá správce.
- **Skutečný vývoj neprobíhá v `master`, ale ve větvi `46-putty`:** má o 87 commitů víc (poslední z 22. 3. 2026). Projekty jsou v SDK formátu, cílí na .NET Framework 4.8, NuGet balíčky se spravují centrálně, testy běží na MSTest v4 a CI na GitHub Actions. `master` je stále na .NET 4.0 a starých `packages.config`. **Každý další rozvoj by měl vycházet z `46-putty`.**
- **Úložiště připojení:** XML soubory (výchozí) nebo **jen MS SQL Server**. SQL vrstva je na SQL Server navázaná na několika místech: model EDMX (Entity Framework 5) je vygenerovaný z databáze, zápisy jdou přes 34 uložených procedur v T-SQL, používají se typy `xml` a `IDENTITY`, dotazy na `sys.databases`, třída `SqlDataSourceEnumerator` a nastavení postavené na `SqlConnectionStringBuilder`. Přidat další databázi tak, že se jen vymění provider, nepůjde. Datovou vrstvu je nutné přepsat (~4,3 tis. řádků v `Data/DB`).
- **Doporučení:** napsat novou, na databázi nezávislou SQL vrstvu nad ADO.NET a Dappern, se schématem verzovaným migracemi pro každý dialekt. První várka: **SQLite** (lokální, náhrada XML), **PostgreSQL**, **MariaDB/MySQL** a dál **SQL Server** (zpětně kompatibilní se stávajícími databázemi). Tato vrstva poběží beze změny na .NET 4.8 i na budoucím .NET 8/10.

## 2. Analýza současného stavu

### 2.1 Architektura

| Oblast | Stav |
|---|---|
| UI | WinForms, vlastní TabControl, ActiveX `MSTSCLib` pro RDP |
| Protokoly | Pluginy `Terminals.Plugins.*` (Rdp, Vnc, Vmrc, Ica, Web, Putty), společné rozhraní v `Terminals.Common` |
| Persistence | Rozhraní `IPersistence` (Favorites, Groups, Credentials, ConnectionHistory, Factory, Security), dvě implementace: `FilePersistence` (TYPE_ID 0) a `SqlPersistence` (TYPE_ID 1) |
| Výběr úložiště | `PersistenceFactory.CreateNewInstance()` – jednoduchý `if`; při chybě SQL se nabídne návrat k souborům |
| Konfigurace | `TerminalsConfigurationSection`: `PersistenceType` (byte), `EncryptedConnectionString`, `DatabaseMasterPasswordHash` |
| Bezpečnost | Hesla šifrovaná klíčem z hlavního hesla (`PasswordFunctions2`, PBKDF2, 2121 iterací); v DB vlastní „databázové hlavní heslo“ |
| Import/export | Terminals XML, .rdp, vRD, muRD, RDCMan, registry RDP; export do Terminals, .rdp, Android RD |
| Testy | ~320 testovacích metod, z toho sada `SqlPersisted` proti LocalDB (`Terminals.mdf`) |

Abstrakce `IPersistence` je dobrý základ. Zbytek aplikace s úložištěm pracuje přes rozhraní, takže nové úložiště jde přidat bez zásahu do UI pro práci s oblíbenými položkami.

### 2.2 Kde je SQL vrstva svázaná s MS SQL Serverem

| # | Místo | Problém pro jiné databáze |
|---|---|---|
| 1 | `Data/DB/SQLPersistence.edmx` | Model EF5 vygenerovaný z databáze; SSDL má natvrdo `Provider="System.Data.SqlClient"`, `ProviderManifestToken="2008"` |
| 2 | 34 uložených procedur (`Resources/Database/Migrations/1.0.0`) | Mapování INSERT/UPDATE/DELETE a importy funkcí; SQLite procedury nemá a jinde by se musely přepsat do jiného dialektu |
| 3 | Schéma (11 tabulek) | `xml` (ProtocolProperties), `varbinary(max)`, `IDENTITY`, `bit`, `datetime`, rozšířené vlastnosti `sp_addextendedproperty` |
| 4 | `DatabaseConnections.cs` | Konstanta `PROVIDER = "System.Data.SqlClient"`, dotaz `SELECT name FROM sys.databases` |
| 5 | `ServerInstancesSearcher.cs` | `SqlDataSourceEnumerator` (SQL Browser) |
| 6 | `PersistenceOptionPanel`, `SqlConnectionForm` | UI postavené na `SqlConnectionStringBuilder`, Windows/SQL autentizace |
| 7 | Vznik a verze schématu | Ruční skript nebo kopie `.mdf`; tabulka `Versions` existuje, ale verzování schématu není dodělané (`// todo enable database versioning`) |
| 8 | Testy | LocalDB + přiložený `.mdf` |

Míru provázanosti s EF ukazuje i to, že `DatabaseConnections.CreateInstance()` se volá na 27 místech ve 13 souborech. Logika počítá s chováním `ObjectContext` (`Attach`, `ObjectStateManager`, `EntityException`).

### 2.3 Další zjištění

- **Mrtvý kód:** `Data/DB/DataBase.cs` není v `.csproj` (starší verze kontextu).
- **Souběžné úpravy:** synchronizace mezi klienty znamená, že každých 30 s se znovu načtou všechna data z cache. Kontrola konfliktů (rowversion nebo časová značka) chybí a dokumentace sama přiznává, že požadavek „může selhat, pak restartujte aplikaci“.
- **Žádné soukromé položky ani práva:** všichni uživatelé databáze vidí všechno.
- **Přechod mezi úložišti** jde jen přes export a import, i pro hesla.
- **Zastaralé závislosti:** EF 5 (2012), AWSSDK 1.3 (S3 pro snímky obrazovky), FlickrNet, SharpPcap a další knihovny pro .NET 2.0 (VncSharp, zlib.net, Metro, Socks, HexEditor).
- **KDF:** 2121 iterací PBKDF2 je na dnešní poměry málo.

## 3. Vize

> **Terminals jako spolehlivý týmový správce připojení:** jedno místo pro připojení a přihlašovací údaje, uložené tam, kde to tým potřebuje (lokálně, v SQLite, nebo sdíleně v SQL Serveru, PostgreSQL či MariaDB), s bezpečným sdílením a s moderní platformou, na které se dá dál rozvíjet.

Pilíře:

1. **Úložiště podle volby uživatele:** soubor, SQLite, SQL Server, PostgreSQL, MariaDB/MySQL. Schéma se v prázdné databázi založí a při upgradu aktualizuje samo.
2. **Týmová práce:** soukromé a sdílené položky, inkrementální synchronizace, řešení konfliktů, audit připojení.
3. **Bezpečnost:** externí trezory hesel (Windows Credential Manager, KeePass, Bitwarden, HashiCorp Vault, Azure Key Vault), silnější KDF.
4. **Moderní platforma:** .NET 8/10 (WinForms), High-DPI, tmavý režim, WebView2 místo IE, distribuce přes winget/MSIX.

## 4. Rozšíření databází – návrh řešení

### 4.1 Varianty

| Varianta | Pro | Proti | Verdikt |
|---|---|---|---|
| A. Zůstat na EF5 + EDMX a přidat providery | Nejmenší zásah na první pohled | SSDL je pro každý provider jiný, providery pro EF5 v podstatě neexistují, slepá cesta | ✗ |
| B. EF6 Code First (bez EDMX a procedur) | ORM zůstane, providery pro SQL Server, PostgreSQL i MySQL existují | Migrace EF6 neumí rozumně víc providerů najednou; SQLite provider pro EF6 je slabý (bez migrací); stejně je nutné přepsat logiku závislou na `ObjectContext` | ~ |
| C. EF Core | Nejlepší podpora providerů | Na .NET Framework jen EF Core 3.1 (bez podpory); smysl dává až po přechodu na .NET 8+ | později |
| **D. ADO.NET + Dapper + SQL pro jednotlivé dialekty + vlastní migrace** | Malé a průhledné, jde na net48 (net461+) i net8; funguje s Microsoft.Data.SqlClient, Microsoft.Data.Sqlite, Npgsql, MySqlConnector; žádný návrhář | Ruční SQL (11 tabulek, jednoduché dotazy), vlastní mapování | **✓ doporučeno** |

Varianta D se navíc dobře hodí k pozdějšímu přechodu na .NET 8+: datová vrstva se nebude psát podruhé.

### 4.2 Cílová architektura

```
IPersistence
 ├─ FilePersistence            (beze změny)
 └─ DbPersistence              (nová, nahradí SqlPersistence)
      ├─ IDbDialect            (pro každou databázi zvlášť)
      │    ├─ SqlServerDialect   (Microsoft.Data.SqlClient)
      │    ├─ SqliteDialect      (Microsoft.Data.Sqlite)
      │    ├─ PostgreSqlDialect  (Npgsql)
      │    └─ MySqlDialect       (MySqlConnector, MariaDB i MySQL)
      ├─ Repositories          (Favorites, Groups, Credentials, History, Options – Dapper)
      ├─ SchemaMigrator        (verzované skripty /Migrations/<dialekt>/NNN_*.sql, tabulka Versions)
      └─ ChangeTracker         (inkrementální refresh podle LastModified/RowVersion)
```

`IDbDialect` zapouzdří:
- vytvoření připojení (`DbProviderFactory`) a builder připojovacího řetězce,
- test připojení, výpis databází nebo schémat, případně nalezení serverů,
- rozdíly v SQL (vrácení vygenerovaného ID, stránkování, `UPSERT`, typy pro bool, datum a bloby),
- sadu migračních skriptů.

### 4.3 Přenositelné schéma (verze 2)

| Dnes (MS SQL) | Nově |
|---|---|
| `xml` ProtocolProperties | text (`nvarchar(max)` / `TEXT`), obsah zůstává XML a později může být JSON |
| `varbinary(max)` | BLOB / `bytea` / `longblob` |
| `IDENTITY` | autoincrement / `GENERATED ALWAYS AS IDENTITY` / `AUTO_INCREMENT` |
| `bit` | bool / `INTEGER 0/1` |
| `datetime` | UTC, typ podle dialektu |
| uložené procedury | SQL v aplikaci (Dapper) |
| – | nově `LastModified` (UTC) a `RowVersion` (int) u hlavních tabulek |

**Zpětná kompatibilita se SQL Serverem:** dialekt SQL Serveru rozpozná databázi verze 1.0.0 a migrace 2.0 přidá jen nové sloupce. Typ `xml` může zůstat, protože se dá číst i zapisovat jako text. Uložené procedury se mohou nechat v databázi, nová vrstva je jen nebude volat. Starší klienti 4.x tak budou moct po přechodnou dobu dál fungovat.

### 4.4 Konfigurace a UI

- Nové nastavení `DatabaseProvider` (řetězec: `SqlServer|Sqlite|PostgreSql|MySql`). Hodnota `PersistenceType = 1` bez provideru znamená SQL Server, takže stávající instalace se nerozbijí.
- Panel „Úložiště dat“: volba Soubor / Databáze, pod ní výběr provideru a editor připojení pro daný provider (pro SQL Server zůstane stávající formulář, pro ostatní obecný `DbConnectionStringBuilder` nebo jednoduchý formulář server/port/databáze/uživatel/heslo; pro SQLite výběr souboru).
- Tlačítka **Otestovat připojení**, **Vytvořit / aktualizovat schéma** a **Nastavit heslo databáze** (to existuje už dnes).
- **Průvodce kopírováním dat** mezi úložišti (Soubor ↔ DB, DB ↔ DB) postavený nad `IPersistence`, takže bude fungovat pro jakoukoliv dvojici. Hesla se přitom přešifrují.

### 4.5 Rizika

- **SQLite na síťovém disku** není vhodné pro souběžný týmový přístup (zamykání přes SMB). SQLite bude určené pro lokálního uživatele a pro týmy se doporučí server.
- **Rozsah přepisu:** logika v `Data/DB` je navázaná na stav `ObjectContext`. Proto se nejdřív napíšou charakterizační testy nad `IPersistence` a ty pak musí projít beze změny.
- **Přechodná doba:** dvě implementace SQL Serveru (stará EF a nová Dapper) by měly existovat jen dočasně, za přepínačem, a pak se stará odstraní.

## 5. Plán

Odhady jsou hrubé, pro jednoho vývojáře na plný úvazek.

### Fáze 0 – Základ (1–2 týdny)
- [x] Rozhodnout základ: pracuje se nad `46-putty` ve větvi `feature/db-providers`, technologie Dapper (rozhodnuto 15. 12. 2026).
- [x] Zelené CI ve forku `cybersmurf/Terminals` (15. 12. 2026): windows-2025-vs2026, build Release, testy přes vstest s LocalDB. Workflow se dřív vůbec nespouštěl, protože filtr větví `*` nepasuje na větve s lomítkem (opraveno na `**`). Testy SQL už nepřipojují binární `Terminals.mdf`, kterou LocalDB na runneru odmítl upgradovat; používají databázi vytvořenou migrátorem.
- [x] Smazat mrtvý `Data/DB/DataBase.cs`.
- [x] **Sdílená sada testů nad `IPersistence`** v `Source/Tests/Persistence`: 21 testů (oblíbené položky, skupiny, přihlašovací údaje, historie), které běží proti `FilePersistence` i `SqlPersistence` (42 běhů). Data zapisuje jedna instance a ověřuje je nová instance nad stejným úložištěm, bez znalosti EF. Nová úložiště přidají jen vlastní `IPersistenceTestStore`. Testy pro SQL Server mají kategorii `SqlServer`.
- [x] Opravy chyb SQL vrstvy, které sada odhalila:
  - nová položka přidaná přes `Add` ztratila vazbu na uložené přihlašovací údaje (týká se importu);
  - skupina založená přes `UpdateFavorite` chyběla v mezipaměti, takže další změna skupin položku z ní neodebrala.

### Fáze 1 – Abstrakce databáze (2 týdny)
- [x] `IDbDialect` a registr `DbDialects` v `Source/Terminals/Data/Sql`, nové nastavení `databaseProvider`. Prázdná hodnota znamená SQL Server, takže stávající konfigurace fungují beze změny.
- [x] Hledání serverů a databází a výchozí připojovací řetězec přesunuty do `SqlServerDialect`. Seznam databází se načítá přes ADO.NET místo EF. Panel nastavení je používá a při uložení zapisuje provider. V `DatabaseConnections` zůstal jen kód pro EF, ten zmizí ve fázi 2.
- [x] `PersistenceFactory` vybírá úložiště podle typu a provideru. Neznámý provider (např. z konfigurace novější verze) znamená návrat k souborovému úložišti a zápis do logu.
- [x] Testy: registr dialektů, `SqlServerDialect` nad LocalDB, výběr úložiště (16 nových testů).

### Fáze 2 – Nová datová vrstva (hotovo 15. 12. 2026)
- [x] **Datová vrstva přepsaná z EF5 na Dapper** (místo samostatné `DbPersistence` se přepsala přímo `SqlPersistence`, rozhraní `IPersistence` beze změny). Infrastruktura v `Data/Sql`: `DbSession` (spojení a transakce), `SqlDatabase`, SQL s identifikátory v hranatých závorkách (`SqlIdentifiers.Requote` pro další dialekty). Zápis, který ovlivní 0 řádků, znamená, že položku mezitím smazal jiný uživatel; aplikace to hlásí stejně jako dřív.
- [x] Hesla a databázové hlavní heslo: `DatabasePasswordUpdate` přešifruje přihlašovací údaje i vlastnosti RDP v jedné transakci.
- [x] Sdílená sada testů prochází proti SQL Serveru přes novou vrstvu. Všechny testy SQL běží nad databází vytvořenou migrátorem; celkem 390 testů, 3 přeskočené, lokálně i v CI.
- [x] Odstraněn EF5, EDMX a šablony T4, také z instalátoru a `PackageFiles.ps1`. Opravený konflikt verzí `System.Threading.Tasks.Extensions` (odstraněn trik s netstandard2.0).
- [x] `SchemaMigrator` s očíslovanými skripty v prostředcích sestavení a tabulkou `SchemaVersions`. `001_InitialSchema.sql` přesně odpovídá schématu 1.0.0 (ověřeno porovnáním sloupců a klíčů s původní mdf), bez uložených procedur. Stávající databáze (tabulka `Favorites` bez `SchemaVersions`) se označí jako verze 1, databáze novější než aplikace se odmítne. Migrátor se nespouští při startu, protože týmový uživatel databáze nemusí mít práva na DDL; spustí ho tlačítko v UI z fáze 3.
- [x] Opravená chyba: úprava oblíbené položky bez načtených vlastností protokolu přepsala nastavení RDP výchozími hodnotami. Vlastnosti se teď zapisují jen po načtení nebo změně.
- Otevřené: sloupec `Version` (SQL Server `timestamp`) se čte po zápisu kvůli porovnání změn; pro další databáze ho nahradí přenositelné řešení (fáze 3, souvisí s optimistickým zamykáním ve fázi 4).

### Fáze 3 – Nové databáze (hotovo 15. 12. 2026)
- [x] **SQLite** (Microsoft.Data.Sqlite 10.0.16, poslední verze pro netstandard2.0): lokální soubor, schéma se vytvoří samo při startu. Výchozí soubor `Terminals.db` v datové složce aplikace. Nevhodné pro sdílení souboru přes síť.
- [x] **PostgreSQL** (Npgsql 8.0.9, poslední verze pro netstandard2.0; Npgsql 8 už nemá podporu; verze pro .NET 10 používá Npgsql 10). Verze řádku je systémový sloupec `xmin`, seznamy v SQL se překládají na `= ANY(@x)`.
- [x] **MariaDB / MySQL** (MySqlConnector 3.0.0). Verze řádku je `DATETIME(6) ... ON UPDATE CURRENT_TIMESTAMP(6)`, takže nejsou potřeba práva na triggery.
- [x] Společné změny: `SqlDatabase.OpenUnitOfWork` nahradil `TransactionScope` (jedno spojení, žádná distribuovaná transakce), `Version` je 64bitové číslo (SQL Server přes `CAST`), `DatabaseConnections` a `SqlPersistence` používají nastavený dialekt.
- [x] UI: v panelu úložiště volba typu databáze; SQL Server má dál svůj editor, ostatní připojovací řetězec (SQLite i výběr souboru). Tlačítko **Create schema** vytvoří nebo aktualizuje tabulky; test připojení a změna hesla databáze pracují s vybraným typem.
- [x] Testy: sdílená sada běží proti SQL Serveru, SQLite (vždy, bez serveru), PostgreSQL, MySQL a MariaDB (servery podle proměnných `TERMINALS_TEST_POSTGRESQL`, `TERMINALS_TEST_MYSQL`, `TERMINALS_TEST_MARIADB`, jinak se přeskočí). Lokálně 492 testů, 3 přeskočené (všechny servery v Dockeru).
- [x] CI: PostgreSQL (služba v obrazu) a MySQL (binárky v obrazu, dočasná datová složka). MariaDB v obrazu GitHubu není, testuje se jen lokálně.
- [x] Instalátor a zip balíček obsahují nové knihovny včetně nativních `e_sqlite3.dll` (x64 i x86) a dříve chybějících `System.Memory` apod. Instalátor (WiX 3) se lokálně ani v CI nesestavuje, ověřena jen konzistence souborů WiX.
- [x] Dokumentace: `Store-data-in-SQL-database.md` přepsána (podporované databáze, vytvoření schématu, připojovací řetězce, testy).
- Otevřené: kopírování dat mezi úložišti (fáze 4); migrace stávající SQL Server databáze na nové sloupce zatím není potřeba (schéma verze 1 je pro všechny databáze stejné).

### Fáze 4 – Migrace dat a týmová práce (hotovo 15. 12. 2026)
- [x] **Kopírování dat mezi úložišti:** menu *File > Copy data between stores...* v obou směrech mezi aktuálním úložištěm a souborem nebo libovolnou databází. Kopírují se spojení se všemi vlastnostmi, skupiny včetně hierarchie, uložené přihlašovací údaje a vlastní ikony; hesla (i hesla RD Gateway) se dešifrují zdrojem a znovu šifrují klíčem cíle. Duplicitní název: přeskočit, přepsat, nebo přidat s novým názvem. Prázdná cílová databáze dostane schéma. Historie se nekopíruje.
- [x] **Inkrementální obnova:** každých 30 s se načtou jen identifikátory a verze řádků, celé záznamy jen u nových a změněných spojení; nezměněná spojení si nechávají načtené detaily (dříve se zahazovaly všechny). Místo `LastModified` se používá verze řádku, protože správně zachytí i smazání a nezávisí na hodinách klientů.
- [x] **Optimistické zamykání:** `UPDATE ... WHERE Id = @Id AND <verze> = @Version`. Při konfliktu se transakce vrátí a dialog ukáže, kdo, kdy a odkud spojení změnil a které hodnoty se liší; uživatel zvolí přepsání, nebo zahození svých změn. Změny jen detailů (hromadné akce) mění verzi řádku také; MySQL ji nastavuje explicitně. Skupiny a uložené přihlašovací údaje zůstávají „poslední zápis vyhrává“.
- [x] **Audit (schéma verze 2):** `Favorites.ModifiedAt/ModifiedBy/ModifiedFrom`, `History.UserName/MachineName` ve všech čtyřech dialektech. Aplikace pozná verzi schématu a se starším schématem pracuje dál bez auditu (serverové databáze se aktualizují jen tlačítkem *Create schema*).
- [x] Testy: sdílená sada souběhu a auditu (12 testů) pro SQL Server, SQLite, PostgreSQL, MySQL a MariaDB, kopírování soubor ↔ SQLite s heslem databáze, staré schéma bez auditu, text dialogu. Lokálně 566 testů, 3 přeskočené.
- Otevřené: konflikty u skupin a uložených přihlašovacích údajů, zobrazení auditu v UI (např. ve vlastnostech spojení), kopírování historie.

### Fáze 5a – Přechod na .NET 10 (rozpracováno, 15. 12. 2026)
Cílem je .NET 10 (LTS do listopadu 2028), protože podpora .NET 8 skončila v listopadu 2026.
- [x] Všechny projekty jsou v SDK formátu.
- [x] Knihovny, pluginy, aplikace i testy se překládají pro `net4.8` i `net10.0-windows` (vlastnost `TerminalsTargetFrameworks` v `Source/Directory.Build.props`). Vydává se dál verze pro .NET 4.8, instalátor se nemění.
- [x] Náhrady za API, která v .NET nejsou:
  - předání příkazové řádky běžící instanci: WCF `net.pipe` → named pipe přístupná jen aktuálnímu uživateli;
  - sdílení spojení po síti: `BinaryFormatter` → XML. Není kompatibilní se staršími verzemi Terminals; zároveň je opravené oříznutí přijatých dat nad 4 KB;
  - popis pluginu: `ReflectionOnlyLoadFrom` → verze souboru (Comments);
  - staré `ContextMenu`/`MainMenu` odstraněny (nikde se nepoužívaly a na .NET by při vytvoření spadly);
  - SQL Server: `System.Data.SqlClient` → `Microsoft.Data.SqlClient` (jen v .NET verzi); PostgreSQL: Npgsql 10 (v .NET verzi).
- [x] XML vlastností protokolu se do databáze ukládá bez deklarace kódování. SQL Server ji v .NET verzi odmítal („unable to switch the encoding“).
- [x] Vlastnosti ovládacích prvků mají `DesignerSerializationVisibility` (analyzátor WFO1000): `Visible` u vlastností, které nastavuje designer, jinak `Hidden`.
- [x] Testy běží na obou platformách, v CI i lokálně: 573 testů, 570 úspěšných, 3 přeskočené (s databázovými servery). Testy UI běží ve vlákně STA, testy upgradu hesel pracují s vlastní kopií souborů.
- [x] Zastaralá API nahrazena: kontrola aktualizací přes `HttpClient`, šifrování a hashe přes `Aes.Create()`, `SHA512.Create()` atd. (stejné algoritmy, uložená hesla zůstávají čitelná), PBKDF2 přes statické `Rfc2898DeriveBytes.Pbkdf2` (dál SHA1), `TimeZoneInfo` místo `TimeZone`.
- [x] Odstraněny nefunkční funkce **Flickr** (nahrávání snímků obrazovky; přihlašování „frob“ Flickr vypnul v roce 2012) a **záloha na Amazon S3** (AWSSDK 1.3 z roku 2011) včetně knihoven, záložek v Možnostech a instalátoru. Atributy v konfiguraci zůstávají, aby se staré soubory načetly; klíče S3 se při změně hlavního hesla smažou.
- [x] Náhrady za odstraněné funkce (bez účtů a klíčů API u třetích stran):
  - **Capture Manager:** „Copy to clipboard“ dává vybrané snímky do schránky jako soubory (vložení do Průzkumníka, pošty, chatu) a jeden snímek i jako obrázek; „Copy path to clipboard“ zvládá víc snímků; nová položka „Copy to folder…“ zkopíruje vybrané snímky do zvolené složky (třeba synchronizované s OneDrive nebo SharePointem), existující soubory nepřepisuje a poslední složku si pamatuje.
  - **Záloha do složky** (Možnosti → Data store → Backup): zip s konfigurací, oblíbenými, přihlašovacími údaji, historií, rozložením lišt, ikonami a při úložišti SQLite i konzistentní kopií databáze (SQLite backup API, databáze může být otevřená). Automaticky jednou denně při startu na pozadí, ručně tlačítkem „Back up now“, uchovává se nastavený počet nejnovějších záloh (výchozí 10). Hesla zůstávají v archivu šifrovaná; serverové databáze zálohuje jejich správce. Obnova je rozbalení archivu do datové složky.
  - Opraveno při tom: názvy snímků používaly 12hodinový čas (dopolední a odpolední snímek dostal stejný název) a Možnosti nezobrazovaly uloženou volbu „Auto switch to manager on capture“.
  - Testy: 11 nových (záloha a kopírování snímků), celkem 584.
- [x] Staré binární knihovny:
  - **RAS** (vytáčené připojení) byl v kódu vypnutý jako nefunkční (nebyl mezi protokoly), odstraněn i s ovládacím prvkem v editoru a knihovnou **TransPort2006**. Konstanta protokolu `RAS` zůstává kvůli starým datům.
  - **ZedGraph** (grafy v Ping a TraceRoute): binárka 5.1.5 z roku 2008 nahrazena balíčkem ZedGraph 5.2.1 (2025, LGPL jako dřív; pro .NET 4.8 sestavení net35-Client, pro .NET 10 net8.0). Test vykreslí oba grafy do bitmapy na obou platformách.
- [x] **Balíček .NET 10:** `Build\PackNet10.ps1` publikuje aplikaci a pluginy (framework dependent, potřebuje .NET 10 Desktop Runtime x64) do `Terminals_v<verze>_net10.zip`; bez složek Data, Thumbs a Resources, bez .pdb a s nativními knihovnami jen pro Windows. CI zip nahrává jako artefakt `terminals-net10`, `Build.ps1` ho vytváří vedle balíčku pro .NET 4.8. Instalátor (WiX 3) zůstává jen pro .NET 4.8.
- [x] Opraveno při tom:
  - testovací projekt kopíroval do společné výstupní složky vlastní zastaralý `Terminals.exe.config` přes konfiguraci aplikace; zip a instalátor pro .NET 4.8 tak dostaly konfiguraci bez binding redirectu pro System.Threading.Tasks.Extensions a aplikace po zobrazení hlavního okna spadla (FluentValidation). Testovací kopie odstraněna, test instalátoru čte skutečnou konfiguraci;
  - testy UI spuštěné samostatně (ne v celé sadě) četly konfiguraci dřív, než měla nastavenou cestu, a nouzový import ukázal modální okno, které zablokovalo běh. Cesty teď nastaví `[AssemblyInitialize]`.
- [x] Testy: 586 na obou platformách (475 úspěšných, 111 přeskočených bez databázových serverů).
- Ověření bez okna na ploše (na skrytém desktopu Windows): publikovaná .NET 10 verze nastartuje do uvítacího průvodce bez chyb; verze 4.8 otevře hlavní okno. Hlavní okno .NET 10 se takto ověřit nedá: WinForms na .NET 10 na skrytém desktopu padá v `SplitContainer` (chyba GDI+) i v prázdné zkušební aplikaci, tedy nejde o chybu Terminals.
- Otevřené:
  - ruční vyzkoušení .NET 10 verze ze zipu (hlavní okno, spojení RDP, VNC, ICA, VMRC a SSH přes ActiveX, WMI, síťové nástroje včetně grafů, nové funkce snímků a zálohy);
  - podle výsledku rozhodnout, kdy se výchozí verzí stane .NET 10, a pak instalátor (WiX 3 se dnes nesestavuje, přechod na WiX 5/6 nebo MSIX).

Možná rozšíření náhrad: systémový dialog Sdílet ve Windows 10/11 pro snímky (jen ve verzi pro .NET 10); cíl zálohy „S3“ nebo kompatibilní úložiště (MinIO, Wasabi, Cloudflare R2) přes současné AWSSDK.S3, které podporuje .NET Framework 4.7.2+ i .NET 8+; obnova ze zálohy přímo v aplikaci.

### Fáze 5 – Další rozvoj (podle priorit)
Postup od 15. 12. 2026: import mRemoteNG → bezpečnost hesel → distribuce a aktualizace → platforma a vzhled.

Hotovo:
- **Import mRemoteNG** (15. 12. 2026): soubor `confCons.xml` verze 2.x se importuje stejnou volbou jako ostatní formáty. Má stejnou příponu `.xml` jako export Terminals, proto se rozpozná podle kořenového prvku `Connections`. Hesla se dešifrují výchozím heslem mRemoteNG, nebo heslem, které zadá uživatel (tři pokusy). Podporované šifrování: AES-GCM s PBKDF2 (verze 2.6 a novější, i šifrování celého souboru) a starší AES-CBC (do verze 2.5). Vlastní dekodér GCM (`GcmDecryptor`) je nutný, protože mRemoteNG používá 128bitový nonce a .NET Framework AES-GCM nemá. Složky se převedou na štítek podle nejbližší složky a hodnoty s příznakem `Inherit*` se převezmou ze složky. Protokoly RDP, VNC, SSH1/SSH2, Telnet, HTTP(S) a ICA se importují; Rlogin, RAW, PowerShell a další se přeskočí a zapíšou do logu. Nepodporuje se soubor chráněný účtem Windows (DPAPI) a jiná šifra než AES/GCM. Testovací soubory generuje vlastní skript s nezávislou implementací šifrování; ověřeno i na referenčních souborech mRemoteNG (nejsou v repozitáři kvůli licenci GPL).
- **Bezpečnost hesel** (15. 12. 2026): klíč z hlavního hesla se nově odvozuje přes PBKDF2-HMAC-SHA256 s 600 000 iteracemi (doporučení OWASP) místo PBKDF2-HMAC-SHA1 s 2121 iteracemi. Uložené hlavní heslo nese parametry v předponě `$pbkdf2-sha256$600000$`, starý formát bez předpony se dál čte. Po přihlášení a načtení dat se starý formát automaticky převede: všechna hesla se přešifrují stejnou cestou jako při změně hlavního hesla. Na .NET Framework se PBKDF2 počítá nativně přes Windows CNG (`BCryptDeriveKeyPBKDF2`), protože spravovaná implementace je asi 15× pomalejší (600 000 iterací: 2,8 s místo 0,19 s). Hlavní heslo si lze volitelně zapamatovat ve Správci pověření Windows (Možnosti → Hlavní heslo), pak se při startu neptá; položka je pro každý konfigurační soubor zvlášť a neplatné zapamatované heslo se smaže. Omezení: konfiguraci převedenou na nový formát už starší verze Terminals neotevřou. Heslo databáze se převede až při jeho příští změně, protože databázi mohou sdílet starší klienti. Šifra uložených hesel (AES-CBC bez autentizace) zůstává; přechod na autentizované šifrování je další možný krok.
- **Distribuce a aktualizace** (15. 12. 2026): kontrola aktualizací (GitHub Releases API, adresa `ReleasesUrl` v `Terminals.exe.config`) přeskakuje koncepty, předběžné verze a tagy, které nejsou verzí, a přijímá tagy `v5.0.0` i `5.0.0`; dřív jeden takový tag shodil celou kontrolu. Z vydání vybere balíček pro běžící verzi (`Terminals_v<verze>.zip` pro .NET Framework 4.8, `Terminals_v<verze>_net10.zip` pro .NET 10). Na dotaz uživatele ho stáhne do složky Stažené soubory, ověří velikost a SHA256 (pole `digest`, které GitHub u příloh zveřejňuje) a ukáže soubor v Průzkumníku. Rozbalení a náhradu přenosné instalace dělá uživatel. Workflow `.github/workflows/release.yml` se spustí tagem `v<verze>` (musí odpovídat verzi v `Common.AssemblyInfo.cs`). Sestaví a otestuje obě verze, zabalí zipy (`Build/PackNet48.ps1` bez instalátoru, `Build/PackNet10.ps1`), vytvoří `SHA256SUMS.txt` a **koncept** vydání; zveřejnění je ruční. Jako artefakt přiloží winget manifest. `Build/New-WingetManifest.ps1` generuje manifest 1.10 pro přenosný zip (`winget validate` prošel); odeslání do microsoft/winget-pkgs je ruční pull request. Podepisování a MSIX čekají na certifikát. Podpis musí proběhnout před balením, tedy v `PackNet48.ps1` a `PackNet10.ps1` (signtool, certifikát jako tajemství repozitáře).
- **WebView2 místo Internet Exploreru** (15. 12. 2026): webová připojení (HTTP/HTTPS) zobrazuje Chromium (Microsoft Edge WebView2). Když WebView2 Runtime chybí (starší Windows 10 bez Edge), plugin se vrátí k ovládacímu prvku Internet Exploreru a zapíše varování do logu. Ve Windows 11 je runtime vždy. Nativní `WebView2Loader.dll` je ve složce pluginu `Plugins\Web\runtimes\win-<architektura>\native` a plugin si cestu k němu nastaví sám. Data prohlížeče (cookies, cache) jsou v `%LOCALAPPDATA%\Terminals\WebView2`, protože složka aplikace může být jen pro čtení. Uložené jméno a heslo se posílá jako HTTP Basic jen na stejné schéma, server a port jako adresa oblíbené položky, a to jednou; při chybném hesle se zeptá prohlížeč. Opravena stará chyba: hlavička Authorization se skládala jako `jméno: heslo` s mezerou, takže přihlášení nefungovalo. Ověřeno testem na skryté ploše s místním serverem vyžadujícím Basic autentizaci. Balíčky (zip, MSI) obsahují knihovny WebView2 a loader pro x86, x64 i ARM64.
- **High-DPI** (15. 12. 2026): Terminals už nejsou „DPI unaware“, tedy Windows je při zvětšení zobrazení neroztahují jako rozmazaný obrázek. Režim je System (podle DPI hlavního monitoru při startu), což je doporučený režim pro WinForms. Pro .NET Framework ho určuje klíč `DpiAwareness` v sekci `System.Windows.Forms.ApplicationConfigurationSection` souboru `Terminals.exe.config`; .NET Framework zná hodnoty `System`, `PerMonitorV2` a `false`, hodnotu `SystemAware` ignoruje. Sekci přidává build jen do konfigurace pro .NET Framework (vlastnost `TerminalsDpiAwareness` v `Terminals.csproj`), protože .NET 10 sekci nezná a s ní nenačte celý konfigurační soubor. Verze pro .NET 10 volá `Application.SetHighDpiMode(SystemAware)`. Nový manifest `Properties\Terminals.manifest` deklaruje kompatibilitu s Windows 10/11, kterou WinForms pro High-DPI vyžadují. RDP relace dostane měřítko místního zobrazení (`DesktopScaleFactor`, `DeviceScaleFactor` přes `IMsRdpExtendedSettings`, Windows 8.1+), jinak by vzdálená plocha byla na zvětšeném displeji drobná. Ověřeno: obě verze se hlásí jako SystemAware (`GetProcessDpiAwareness`). Vzhled formulářů při 125–200 % je potřeba zkontrolovat ručně; vývojový stroj má 100 %. Pokud se některý formulář rozpadne, lze ve verzi pro .NET Framework dočasně nastavit `DpiAwareness` v `Terminals.exe.config` na `false`.
- **Tmavý režim** (15. 12. 2026, jen verze pro .NET 10): Možnosti → Rozhraní → Motiv → Barevný režim (Classic, System podle nastavení Windows, Dark). Projeví se po restartu, protože `Application.SetColorMode` se musí volat před vytvořením prvního okna; volá se hned po načtení nastavení. Ve WinForms .NET 10 je to stále experimentální funkce (WFO5001), proto je výchozí Classic. V tmavém režimu se nástrojové lišty a menu kreslí systémovými barvami (`ProfessionalColorTable.UseSystemColors`), protože motivy Office mají pevné světlé barvy. Verze pro .NET Framework tmavý režim neumí, volba je tam zakázaná. Ověřeno vykreslením menu, lišty, stromu a panelu Možností; hlavní okno .NET 10 na skryté ploše vyfotit nejde (SplitContainer tam padá v GDI+), takže celkový vzhled a ovládací prvky s pevnými barvami je potřeba zkontrolovat ručně.
- **Zachytávání paketů přes Npcap** (15. 12. 2026): vlastní kopie SharpPcap 1.x (Tamir.IPLib, .NET 2.0) a přibalený 32bitový `wpcap.dll` z WinPcap jsou pryč. 64bitové Terminals ten soubor nenačetly (BadImageFormatException), takže nástroj dosud vůbec nefungoval. Nově se používají balíčky SharpPcap 6.3.1 (MIT) a PacketDotNet 1.4.8 (MPL-2.0) s ovladačem Npcap, který si uživatel nainstaluje sám: licence Npcap nedovoluje ho přibalit. Když Npcap chybí, nástroj nabídne stránku ke stažení. Knihovny se načítají z `System32\Npcap` (`NpcapLibrary`), režim kompatibility s WinPcap tedy není potřeba. Seznam paketů ukazuje čas, délku a popis (např. `TCP adresa:port > adresa:port`), detail ukazuje všechny vrstvy protokolu. Seznam se obnovuje dávkově a zachytávání neblokuje. Soubor zachycených dat je teď skutečný `.pcap` (otevře ho Wireshark) ve složce Dokumenty místo `c:\Terminals.dump` (pro běžného uživatele nezapisovatelného) a po zastavení se ukáže v Průzkumníku. Ověřeno: testy popisu paketů, zápis a zpětné čtení pcap souboru přes Npcap (na CI bez Npcap se přeskočí) a živé zachytávání na skryté ploše.
- **PuTTY (#46)** (15. 12. 2026): přibalená PuTTY aktualizována z 0.78 na 0.85 (oficiální 64bitové binárky ověřené SHA256 i podpisem Authenticode). Verze 0.68–0.80 mají zranitelnost CVE-2024-31497, kdy lze z podpisů klíčem NIST P-521 odvodit privátní klíč. Heslo se už nepředává jako `-pw heslo`, které bylo vidět v seznamu procesů. Předává se přes `-pwfile` v dočasném souboru ve složce Temp uživatele, který se smaže hned po startu PuTTY. Nová volba SSH Private key (`-i`, soubor .ppk). Hodnoty argumentů (relace, uživatel, server, cesty) se správně uvozují; dřív se mezera v názvu rozpadla na více argumentů. Testy argumentů SSH se dosud vůbec nespouštěly (chyběl `[TestClass]`), teď běží.
- **RDP na více monitorech a RD Gateway** (15. 12. 2026): nová volba RDP → Zobrazení → „Use all monitors (full screen only)“. Platí jen pro připojení na celou obrazovku. Zapíná vlastnost `UseMultimon` rozhraní `IMsRdpClientNonScriptable5`, kterou ovládací prvek RDP nabízí jen přes COM, ne přes vygenerované obálky. Import a export souboru `.rdp` přenáší hodnotu `use multimon:i:`. Ověřeno na skutečném ovládacím prvku `mstscax.dll` (vlastnost se přepne z False na True); vzhled na více monitorech je potřeba zkontrolovat ručně. RD Gateway je podporována: připojení přes bránu (způsob použití, zdroj pověření, samostatné přihlášení) a import a export `gatewayhostname`, `gatewayusagemethod` a `gatewaycredentialssource`. Odstraněno jen zbytečné dvojí nastavení domény brány.
- **Import RDCMan 2.7+** (15. 12. 2026): import souborů `.rdg` z aktuálního Remote Desktop Connection Manageru (Sysinternals 2.7 až 2.9x, `schemaVersion="3"`); dosud šel jen formát 2.2. Schéma 3 má jméno serveru v elementu `properties`, nastavení skupin přímo ve skupině a výčtové hodnoty zapisuje jménem (`NoSound`, `Remote`, `Any`). Importér čte obě schémata stejným kódem. Nově se importuje: skupina jako štítek (nejbližší skupina, stejně jako u mRemoteNG), profily pověření uložené v souboru (`credentialsProfiles`), LoadBalanceInfo, přesměrované jednotky a brána RD Gateway (způsob použití včetně obejití pro místní adresy, přihlašovací metoda, vlastní pověření brány; při sdílení pověření se pověření brány použijí i pro server, pokud server žádné nemá). Hesla chráněná DPAPI se dešifrují, když soubor uložil stejný uživatel Windows; jinak zůstanou prázdná. Chybějící nebo prázdné hodnoty už import neshodí. Chytré skupiny (`smartGroup`) se přeskočí, protože jen filtrují existující servery. Profily pověření uložené v nastavení RDCMan (ne v souboru) importovat nejde.
- **Import Royal TS** (15. 12. 2026): importuje dokument RoyalJSON (`.rjson`). Je to jediný formát Royal TS s veřejně popsanou strukturou: používají ho dynamické složky a Royal TS ho otevírá jako dokument. Nativní formát `.rtsz` dokumentovaný není a export do CSV nemá popsané sloupce, proto se nepodporují. Importují se připojení RDP, SSH a Telnet (`TerminalConnection`), VNC a web; ostatní typy (TeamViewer, sériový port, PowerShell a další) se přeskočí a zapíšou do logu. Nejbližší složka se převede na štítek, vlastnost `Path` má přednost před vnořením. Pověření se dohledají podle `CredentialID` nebo `CredentialName`, případně se převezmou ze složky (`CredentialsFromParent`); jméno ve tvaru `DOMÉNA\uživatel` se rozdělí. Názvy vlastností nerozlišují velikost písmen, chybějící port doplní výchozí port protokolu. Hesla jsou v rJSON jako prostý text, uloží se zašifrovaná stejně jako ostatní hesla Terminals.
- **Autentizované šifrování hesel** (15. 12. 2026): hesla šifrovaná klíčem z hlavního hesla se ukládají ve formátu `$aes256-cbc-hmac$` + Base64(IV + šifrový text AES-256-CBC + HMAC-SHA256). Klíč pro šifrování a klíč pro autentizaci se odvozují z klíče hlavního hesla přes HMAC-SHA256. Značka pokrývá předponu formátu, IV a šifrový text (encrypt-then-MAC), takže pozměněné nebo podvržené heslo se odmítne. AES-GCM není možné použít, protože ho .NET Framework 4.8 nemá. Hesla bez předpony (dosavadní AES-CBC) se dál čtou. Konfigurace a datový soubor se převedou při prvním přihlášení stejnou cestou jako dřívější převod PBKDF2; stav převodu ukládá atribut `passwordFormat` v `Terminals.exe.config` (1 = starý, 2 = autentizovaný). Hesla v databázi zůstávají ve starém formátu, protože databázi mohou sdílet starší verze Terminals, které nový formát nepřečtou. Hesla bez hlavního hesla chrání DPAPI, které autentizuje samo. Opravena stará chyba: výchozí doména a uživatelské jméno z nastavení se při změně hlavního hesla nepřešifrovaly a ztratily se.
- **Externí trezory hesel** (15. 12. 2026): místo hesla lze do pověření oblíbené položky, uloženého pověření nebo výchozího hesla zadat odkaz `vault:<poskytovatel>:<odkaz>`. Heslo se z trezoru načte až při připojení a Terminals ho neukládají; v oblíbené položce zůstává jen odkaz. Poskytovatelé: `vault:wincred:<cíl>` (obecné pověření ve Správci pověření Windows), `vault:bitwarden:<id nebo název položky>` (Bitwarden CLI `bw`, trezor musí být odemčený a klíč relace v proměnné `BW_SESSION`; spouští se s `--nointeraction`, takže se nikdy nečeká na vstup), `vault:hashicorp:<cesta>#<pole>` (HTTP API, proměnné `VAULT_ADDR`, `VAULT_TOKEN`, volitelně `VAULT_NAMESPACE`; KV verze 1 i 2, výchozí pole `password`) a `vault:azurekeyvault:<trezor>/<tajemství>[/<verze>]` (REST API, token z Azure CLI `az account get-access-token`). Nástroje příkazové řádky běží bez okna s časovým limitem 30 s a odkaz nesmí obsahovat znaky se zvláštním významem pro `cmd.exe`. Když heslo získat nejde, připojení dostane prázdné heslo (RDP se zeptá) a důvod se zapíše do logu; tajemství se do logu nikdy nedostane. Nápovědu ukazuje tooltip u pole hesla. Zatím se nepoužívá pro heslo brány RD Gateway. KeePass zatím podporovaný není: formát KDBX 4 vyžaduje Argon2 a ChaCha20 a KeePassXC CLI se ptá na heslo databáze interaktivně.
- **Automatická náhrada přenosné instalace** (15. 12. 2026): po stažení a ověření balíčku (velikost, SHA256) Terminals nabídnou okamžitou instalaci, pokud běží z přenosné instalace (složka mimo Program Files, do které lze zapisovat). Balíček se rozbalí do pracovní složky `%TEMP%\Terminals\Update\staging`; položky mířící mimo tuto složku (ZipSlip) se odmítnou a balíček musí obsahovat `Terminals.exe`. Skript `Update-Terminals.ps1` (Windows PowerShell 5.1, skryté okno) počká na ukončení Terminals (nejdéle 2 minuty, jinak aktualizaci zruší a nic nezmění), zazálohuje soubory, které nahradí, do `backup-<datum>`, zkopíruje nové soubory s opakováním při zamčení a Terminals znovu spustí. Když kopírování selže, vrátí nahrazené soubory ze zálohy a spustí původní verzi. Průběh zapisuje do `update.log`. Uživatelská data (složka `Data`) balíček neobsahuje, zůstávají beze změny; soubory, které v balíčku nejsou, se nemažou. Instalace z MSI v Program Files se nenahrazuje, pro ni zůstává stažený balíček nebo instalátor.
- **Instalátor WiX 5** (15. 12. 2026): instalátor přešel z WiX 3 (lokálně ani v CI nešel sestavit) na WiX 5.0.2. Projekt `Source/TerminalsSetup/TerminalsSetup.wixproj` používá SDK `WixToolset.Sdk` a sestaví se příkazem `dotnet build Source\TerminalsSetup\TerminalsSetup.wixproj -c Release` po sestavení řešení, nebo konfigurací řešení DistributionRelease (`Build/Build.ps1`). Zdroje `.wxs` převedl `wix convert`; obsah balíčku se nezměnil a odpovídá seznamu `Build/PackageFiles.ps1` pro zip. Soubory bere z výstupu `Build\Output\<konfigurace>\net4.8`, verzi balíčku ze `Common.AssemblyInfo.cs`, takže se už nemusí ručně měnit v `Product.wxs`. Vlastní akce `CustomSetupAction` (volba instalace do profilu nebo přenosné) používá `WixToolset.Dtf.CustomAction` a překládá se do vlastní složky, aby se nemíchala s aplikací. CI sestaví MSI a nahraje ho jako artefakt `terminals-msi`; workflow vydání ho přiloží jako `Terminals_v<verze>.msi` včetně SHA256. Ověřeno sestavením bez varování a administrativní instalací (`msiexec /a`) do pracovní složky: 67 souborů ve správné struktuře, vlastní akce exportuje `UpgradeConfigFiles`. Skutečná instalace, odinstalace a upgrade ze starší verze zatím ověřené nejsou.
- **Skener portů bez knihovny Metro** (15. 12. 2026): knihovna Metro (asi 14 500 řádků z doby .NET 2.0) skenovala porty přes raw sockety (SYN scan). Windows od XP SP2 neposílá TCP přes raw sockety a bez práv správce raw socket vůbec nevytvoří, takže nástroj Port Scan i hledání RDP serverů v průvodci prvním spuštěním nefungovaly. Nový `TcpPortScanner` zkouší porty běžným připojením TCP: asynchronně, nejvýš 128 současných spojení, časový limit 1 s na port, lze ho zastavit a nepotřebuje práva správce. Výsledky přicházejí do okna průběžně bez `Application.DoEvents`. Seznam síťových rozhraní a místních spojení TCP teď čte `System.Net.NetworkInformation` (u rozhraní navíc popis, typ, rychlost a MAC adresa, u spojení i naslouchající porty). Průvodce i skener volí adresu aktivního adaptéru s výchozí bránou a přeskočí loopback a adresy 169.254.x.x. Projekt Metro je odstraněný z řešení, instalátoru i zip balíčku. Ověřeno testy skeneru proti místnímu `TcpListener` (otevřený, zavřený a nedostupný port, omezení souběhu, zrušení) a testem ovládacího prvku na skryté ploše.
- **VNC bez knihovny zlib.net** (15. 12. 2026): VncSharp používal zlib.net (port jzlib z roku 2006) jen k dekompresi kódování ZRLE. Nahradil ho vestavěný `DeflateStream`. ZRLE posílá po celé spojení jeden proud zlib, každý obdélník končí synchronizačním flushem a další obdélníky odkazují na data předchozích. Proto jeden dekompresor čte všechny obdélníky z fronty přijatých dat (`ZlibChunkStream`); hlavička zlib se ověří a odřízne. Dekomprimovaná data teď vrací každá metoda čtečky; dřív jen `ReadByte` a `ReadBytes` a ostatní metody četly nekomprimovaná data ze sítě. Komprimovaná data se ze sítě čtou po blocích místo po bajtech a neúplná nebo poškozená data skončí výjimkou místo čtení mimo obdélník. Projekt zlib.net je odstraněný z řešení, instalátoru i zip balíčku. Ověřeno testy s daty komprimovanými knihovnou zlib (dva obdélníky s odkazem do předchozího, pomalé spojení po jednom bajtu, neúplná data, chybná velikost a hlavička). Spojení se skutečným serverem VNC zatím ověřené není.

- **Týmové funkce** (15. 12. 2026): schéma verze 3 ve všech čtyřech dialektech přidává k tabulkám `Favorites`, `Groups` a `Credentials` sloupce `OwnerSid` (SID účtu Windows, který položku vytvořil) a `IsPrivate` a novou tabulku `GroupPermissions` (složka, SID účtu nebo skupiny, zobrazované jméno, úroveň Read/Edit/Manage; řádky bez složky platí pro celou databázi). Identitu a členství ve skupinách včetně AD zjistí `AccessPrincipal` z tokenu přihlášení Windows bez dotazu na LDAP. Pravidla vyhodnocuje `AccessRules` bez databáze: bez záznamů pro celou databázi je databáze otevřená jako dřív; Manage na celou databázi znamená správce všech sdílených složek; složka bez vlastních záznamů dědí od rodiče, vlastní záznamy zděděná práva nahradí; spojení má nejvyšší právo ze svých složek a autor si ponechá právo ke spojení, dokud není v žádné složce; soukromou položku a celý podstrom soukromé složky vidí jen vlastník, ani správce ne. `AccessControl` načte vlastníky, složky, práva a členství jedním dotazem na tabulku, drží je nejvýš 10 s a před každou změnou ověří právo podle uloženého stavu; zamítnutí změnu neuloží, uživateli ukáže důvod (událost `AccessDenied`, ne chybové okno s ukončením aplikace) a načte uložený stav. Složky skryté pro uživatele se nezobrazí, viditelné podsložky se ukážou pod nejbližším viditelným rodičem a při uložení si ponechají skutečného rodiče. „Rebuild groups“ nesmaže složku se skrytými spojeními nebo podsložkami ani složku s vlastními právy. Uživatel si nemůže odebrat vlastní právo Manage. Uživatelské jméno, doména a heslo soukromého spojení a soukromého uloženého pověření se ukládají šifrované DPAPI účtu vlastníka (předpona `$dpapi-user$`), takže je ostatní nepřečtou ani přímo z databáze; změna hesla databáze je přeskočí. UI: „Database permissions...“ a „Permissions...“ v kontextové nabídce stromu spojení (dialog s účty, úrovněmi a vyhledáním účtu `DOMÉNA\jméno` nebo SID), zaškrtávátko „Private (only me)“ ve vlastnostech spojení a v editoru pověření. Starší schéma funguje beze změny bez těchto funkcí. Omezení: práva vynucuje aplikace, kdo zná přihlášení k databázi, může řádky měnit jinými nástroji; DPAPI bez cestovního profilu nefunguje na jiném počítači. Testy: pravidla bez databáze (17), sdílená sada přístupu (17 testů) pro SQLite, SQL Server, PostgreSQL, MySQL a MariaDB, dialog práv na skryté ploše (4).
- **Heslo brány RD Gateway** (15. 12. 2026): odkaz `vault:...` funguje i v hesle brány, načte se až při připojení. Brána se sdíleným přihlášením teď dostane stejné pověření jako server, tedy včetně uloženého pověření a výchozích hodnot; dřív brala jen hodnoty zapsané přímo ve spojení. Pověření brány soukromého spojení se v databázi šifrují účtem vlastníka (DPAPI) stejně jako jeho ostatní hesla a změna hesla databáze je přeskočí. Testy: odkaz na trezor u brány, šifrování pověření brány vlastníkem, změna hesla databáze se soukromými hesly.
- **Vyhledání v AD při přidávání práv** (15. 12. 2026): v dialogu práv stačí zadat část jména; když text není přesný účet ani SID, Terminals hledají uživatele a skupiny v AD domény přihlášeného uživatele (`DirectorySearcher`, filtr `anr`, nejvýš 50 výsledků, časový limit 15 s, zvláštní znaky filtru escapované podle RFC 4515). Jeden výsledek se přidá rovnou, z více si uživatel vybere v seznamu. Nedostupná doména skončí hláškou. Ověřeno testy dialogu s náhradním vyhledáváním a chybovou cestou proti skutečné doméně (řadič odmítl přihlášení); úspěšné vyhledání ve skutečném AD zatím ověřené není.
- **Výběr monitorů a přihlášení přes Microsoft Entra ID** (15. 12. 2026): RDP → Zobrazení má pole „Only monitors“ pro čísla monitorů (jako vypisuje `mstsc /l`), první je hlavní monitor vzdálené relace; platí spolu s volbou všech monitorů. RDP → Zabezpečení má volbu „Sign in with Microsoft Entra ID“; uložené heslo se pak nepředává, účet si vyžádá klient RDP. Obojí jde přes `IMsRdpExtendedSettings` (vlastnosti `SelectedMonitors` a `EnableRdsAadAuth`); starší klient volbu ignoruje a zapíše to do logu. Import a export `.rdp` přenáší `selectedmonitors:s:` a `enablerdsaadauth:i:`. Opraveno i kopírování konfigurace oblíbené položky (`Clone`): šifrování se kopírovalo z komprese a chyběly volby více monitorů a vyrovnávání zátěže. Ověřeno testy s náhradou rozhraní ovládacího prvku; skutečné přihlášení přes Entra ID a zobrazení na vybraných monitorech je potřeba ověřit ručně.
- **Autentizovaný formát hesel v databázi** (15. 12. 2026): Možnosti → Úložiště → „Set password“ má novou položku „Use authenticated password format“. Převede všechna hesla chráněná heslem databáze (pověření a heslo brány RD Gateway) do formátu `$aes256-cbc-hmac$` v jedné transakci a zapíše do tabulky `Options` řádek `PasswordFormat` = 2. Klient po připojení čte tuto hodnotu a nová hesla pak píše autentizovaně; i další změna hesla databáze formát zachová. Převod nemění klíč databáze, takže běžící klienti verze 5 dál fungují. Starší verze Terminals převedená hesla nepřečtou, proto je převod volba a dialog na to upozorní. Bez převodu zůstává databáze ve formátu čitelném všemi verzemi. Soukromé hodnoty šifrované účtem vlastníka se nepřevádějí. Ověřeno kontraktovými testy (převod, zachování klíče, změna hesla po převodu, špatné heslo).
- **Instalátor verze .NET 10** (15. 12. 2026): projekt `TerminalsSetup.wixproj` s parametrem `-p:TerminalsFramework=net10.0-windows` sestaví `TerminalsSetup_net10.msi` (x64, `Program Files`). Soubory sbírá prvek `Files` z WiX 5 z výstupu `Build\PackNet10.ps1`, takže seznam není potřeba udržovat ručně. Rozšíření `WixToolset.Netfx.wixext` kontroluje .NET 10 Desktop Runtime x64 (`DotNetCompatibilityCheck`, roll-forward jako aplikace); bez něj instalace skončí se zprávou a odkazem. Oba balíčky mají stejný kód upgradu a povolený upgrade ve stejné verzi, takže jeden nahradí druhý. Sdílené části (vlastní akce, zástupce, vlastnosti UI) jsou v `Common.wxs`. Vlastní akce instalace do profilu upravuje u .NET 10 soubor `Terminals.dll.config` (dosud jen `Terminals.exe.config`, instalace by selhala). CI sestavuje oba instalátory, vydání přidává `Terminals_v<verze>_net10.msi` i do `SHA256SUMS.txt`. Ověřeno: administrativní rozbalení (`msiexec /a`) dává soubory shodné s publikací (120 souborů včetně podsložek), tabulky balíčku obsahují kontrolu runtime, podmínku spuštění a vlastní akce. Skutečná instalace, upgrade z verze .NET Framework a odinstalace je potřeba ověřit ručně.

Zbývá:
- **Platforma:** dokončit přechod na .NET 10 (fáze 5a); odstranit nebo nahradit zbývající knihovny z doby .NET 2.0 (VncSharp, HexEditor, TabControl); ověřit VNC se skutečným serverem; doladit tmavý režim podle ruční kontroly; případně režim PerMonitorV2 (přepočet při přesunu okna mezi monitory s různým DPI).
- **Bezpečnost:** trezor KeePass. Tajné údaje v konfiguraci (výchozí pověření, připojovací řetězec a heslo databáze) už jsou šifrované: bez hlavního hesla přes DPAPI, s ním autentizovaným formátem. Jediný údaj v prostém textu, token zrušeného nahrávání na Flickr, se při převodu hesel smaže.
- **Týmové funkce:** případně vynucení práv v databázi (row-level security v SQL Serveru a PostgreSQL); ověřit v doméně se skutečnými skupinami AD.
- **Protokoly:** případně přihlášení k bráně RD Gateway přes Microsoft Entra ID (ovládací prvek RDP pro ně nemá zdokumentovanou volbu) a další volby souboru `.rdp`.
- **Import:** nativní dokumenty Royal TS (`.rtsz`) a CSV, pokud Royal Apps zveřejní formát.
- **Distribuce:** podepsané buildy a MSIX (potřebují certifikát); ověřit oba instalátory skutečnou instalací a upgradem.

### Rozhodnutí: týmové funkce (15. 12. 2026)

Zvolena varianta 1: vlastník a viditelnost v aplikaci, soukromá hesla šifrovaná účtem Windows vlastníka. Identita je účet Windows (SID) a skupiny AD, práva se přidělují po složkách. Vynucení v databázi (row-level security, varianta 2) je možné doplnit později pro SQL Server a PostgreSQL.

## 6. Otevřená rozhodnutí

1. **Základní větev:** sloučit `46-putty` do `master`, nebo pracovat přímo nad `46-putty`?
2. **Které databáze jako první:** navrženo SQLite + PostgreSQL + MariaDB/MySQL (plus zachovaný SQL Server). Je potřeba i Oracle nebo Firebird?
3. **Technologie:** Dapper (doporučeno) nebo EF6?
4. **Pořadí:** rozšíření databází na .NET 4.8 a potom přechod na .NET 8+ (doporučeno, Dapper vrstva se nemusí přepisovat), nebo nejdřív platforma?
5. **Upstream:** posílat změny jako PR do `Terminals-Origin/Terminals`, nebo vyvíjet ve vlastním forku?
