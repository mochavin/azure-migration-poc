# Azure Cross-Region Migration PoC (Southeast Asia → Indonesia Central)

Repository PoC sederhana untuk simulasi migrasi/replikasi lintas region Azure (App Service + Azure Database for MySQL + Azure Blob Storage).

## Struktur Folder

- `/webapp` — ASP.NET Core (.NET 8) Minimal API (`GET /api/status`, `POST /api/upload`) + `schema.sql`
- `/monitor` — Dashboard single-file (`index.html`) untuk polling live setiap 2 detik
- `azcopy-commands.txt` — Template perintah PowerShell `azcopy copy` & `azcopy sync`

## 1. Setup Database MySQL

Jalankan `webapp/schema.sql` pada MySQL source (Southeast Asia):

```bash
mysql -h <mysql-sea-host> -u <user> -p <database> < webapp/schema.sql
```

## 2. Jalankan WebApp (.NET 8)

Set environment variables berikut (di lokal atau Azure App Service Configuration):

| Variable | Contoh | Keterangan |
|---|---|---|
| `APP_REGION` | `Southeast Asia` / `Indonesia Central` | Nama region aktif |
| `ALLOW_WRITE` | `true` / `false` | Jika `true`, `GET /api/status` insert 1 baris baru ke `heartbeats` |
| `MYSQL_CONNECTION_STRING` | `Server=...;Database=...;User=...;Password=...;SslMode=Required;` | Connection string MySQL |
| `AZURE_STORAGE_CONNECTION_STRING` | `DefaultEndpointsProtocol=https;AccountName=...;` | Connection string Storage Account |

Jalankan di lokal:

```bash
cd webapp
dotnet run
```

## 3. Buka Dashboard Monitor

Buka `monitor/index.html` langsung di browser lokal, masukkan URL target (SEA), lalu klik **Start**. Saat cutover ke Indonesia Central, cukup ganti URL target ke URL IDC.

## 4. Replikasi Blob dengan AzCopy

Gunakan template di `azcopy-commands.txt` (PowerShell) untuk `azcopy copy` (initial bulk) dan `azcopy sync` (delta sebelum cutover).
