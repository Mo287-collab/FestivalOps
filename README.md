# FestivalOps

FestivalOps is a .NET console application for managing festival performers, crew, and vendors. It uses a three-tier design to keep the console interface, business rules, and MySQL persistence separate.

> **Source-code note:** This repository currently contains festival-management types such as `Person`, `Performer`, `Crew`, and `Vendor`. It does not contain the library-domain classes `LibraryItem`, `Book`, `EBook`, `LibraryRepository`, `LibraryManager`, or `LibraryUI`; this README documents the classes that are actually implemented.

## Architecture

| Tier | Main classes | Responsibility |
| --- | --- | --- |
| Presentation | `MenuController`, `IFestivalView`, `ConsoleView` | `MenuController` coordinates menu actions and prompts through `IFestivalView`. `ConsoleView` handles console input and output only. |
| Business | `IPersonService`, `PersonService`, `OperationResult`, `CostSummaryLine` | Validates and coordinates create, read, update, delete, search, and cost-summary operations. It depends on the repository interface rather than a database implementation. |
| Data access | `IPersonRepository`, `MySqlPersonRepository`, `DbConfig`, `DataAccessException` | Defines persistence operations, configures the MySQL connection, and implements storage using MySqlConnector. |

The domain model is shared across the tiers. Abstract `Person` contains common identity and contact fields and defines role-specific behavior. `Performer`, `Crew`, and `Vendor` inherit from it and provide their own validated fields, display details, and cost calculations. `FieldRules` centralizes field validation. `Program` is the composition root: it wires the MySQL repository, service, console view, and controller together using their interfaces.

The database stores shared fields in `person` and role-specific data in `performer`, `crew`, and `vendor`. Related tables (`genre`, `performer_genre`, `product_category`, and `vendor_category`) represent performers' genres and vendors' categories. Foreign keys maintain the relationships, while the repository uses MySQL transactions for multi-table writes.

## Requirements

- .NET SDK 7.0 or a newer SDK/runtime compatible with the project's roll-forward setting.
- MySQL server and a database account with access to create/use the `festival_ops` schema.
- MAMP users can use the default TCP port `8889`; other MySQL installations may use a different host or port.

## Configure MySQL

1. Create the local schema by running `Database/databasescheme.sql` with a MySQL client. **This script drops and recreates the `festival_ops` database**, so use it only in a local or disposable environment where existing data can be removed.

   ```sh
   mysql -h 127.0.0.1 -P 8889 -u YOUR_MYSQL_USERNAME -p < Database/databasescheme.sql
   ```

   The `-p` option prompts for the password; do not put a real password in a command, source file, or commit.

2. Set `FESTIVAL_DB_CONNECTION` in the environment where the application will run. Replace the placeholder username and password with the credentials for your local database account:

   ```sh
   export FESTIVAL_DB_CONNECTION='Server=127.0.0.1;Port=8889;Database=festival_ops;User Id=YOUR_MYSQL_USERNAME;Password=YOUR_MYSQL_PASSWORD;'
   ```

   In PowerShell, use:

   ```powershell
   $env:FESTIVAL_DB_CONNECTION = "Server=127.0.0.1;Port=8889;Database=festival_ops;User Id=YOUR_MYSQL_USERNAME;Password=YOUR_MYSQL_PASSWORD;"
   ```

   `DbConfig` reads this environment variable at runtime. If it is unset, the checked-in fallback also contains explicit placeholders and will not authenticate until configured. Keep real credentials in your local environment or an approved secret manager, never in the repository.

3. Optionally load the example records from `Database/sampledata.sql` after creating the schema.

## Build and run

From the repository root:

```sh
dotnet restore
dotnet run --project FestivalOps.csproj
```

The console menu supports adding records, listing all records or filtering by role, editing and deleting records, searching by name or email, and viewing a cost estimate report. The report totals performer fees and crew weekly wages; vendors do not add direct costs in the current model.

## Configuration and dependencies

- Target framework: `net7.0` (`FestivalOps.csproj`).
- MySQL driver: `MySqlConnector` 2.6.2.
- Connection configuration: `FESTIVAL_DB_CONNECTION`, with a placeholder-only local default in `Data/DbConfig.cs`.
- Database setup and sample records: `Database/databasescheme.sql` and `Database/sampledata.sql`.
