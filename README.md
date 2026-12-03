# Azure Cross-Region Migration PoC (Southeast Asia → Indonesia Central)

A lightweight Proof of Concept (PoC) repository for simulating cross-region Azure migration and replication (App Service + Azure Database for MySQL + Azure Blob Storage).

## Repository Structure

- `/webapp` — ASP.NET Core (.NET 8) Minimal API (`GET /api/status`, `POST /api/upload`) and `schema.sql`
- `/monitor` — Single-file HTML + Vanilla JS dashboard (`index.html`) polling the API every 2 seconds
- `azcopy-commands.txt` — PowerShell command templates for `azcopy copy` (bulk) and `azcopy sync` (delta)

## 1. Initialize MySQL Database

Run `webapp/schema.sql` against the source MySQL instance (Southeast Asia):

```bash
mysql -h <mysql-sea-host> -u <user> -p <database> < webapp/schema.sql
```

## 2. Run the WebApp (.NET 8)

Configure the following environment variables (locally or in Azure App Service Configuration):

| Variable | Example | Description |
|---|---|---|
| `APP_REGION` | `Southeast Asia` / `Indonesia Central` | Active Azure region label |
| `ALLOW_WRITE` | `true` / `false` | When `true`, `GET /api/status` inserts 1 new row into `heartbeats` |
| `MYSQL_CONNECTION_STRING` | `Server=...;Database=...;User=...;Password=...;SslMode=Required;` | MySQL connection string |
| `AZURE_STORAGE_CONNECTION_STRING` | `DefaultEndpointsProtocol=https;AccountName=...;` | Azure Storage Account connection string |

Run locally:

```bash
cd webapp
dotnet run
```

## 3. Open the Monitor Dashboard

Open `monitor/index.html` directly in a local browser, enter the target URL (SEA), and click **Start**. During cutover to Indonesia Central, swap the target URL to the IDC endpoint.

## 4. Replicate Blobs with AzCopy

Use the PowerShell templates in `azcopy-commands.txt` to run `azcopy copy` for the initial bulk transfer and `azcopy sync` for delta synchronization prior to cutover.
