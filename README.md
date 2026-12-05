# Tuition Management System (.NET MAUI + MySQL)

A complete, production-structured **Tuition Management System** for a coaching/tuition academy, built with **.NET MAUI (C#/XAML)**, **MVVM**, **Entity Framework Core**, **MySQL**, dependency injection, and a repository/service layer.

> **Targets: Windows desktop, Android and iOS.** Windows talks to MySQL directly; Android and iOS reach the same database through a small ASP.NET Core Web API (`TuitionManagement.Api`) over HTTP, so every device shares one database.

---

## 1. Solution layout

```
TuitionManagement.sln
Database/
  TuitionManagementDB.mysql.sql  # Complete MySQL schema + seed (runnable as-is)
src/TuitionManagement.Shared/    # Cross-platform contracts shared by client and API
  Models/                        # EF entities, enums, DTO/read-models
  Abstractions/                  # Service interfaces (ISessionService, IStudentService, ...)
  Helpers/                       # PasswordHasher (PBKDF2), Validators
src/TuitionManagement.Data/      # Desktop-only EF Core layer (MySQL)
  AppDbContext, DbInitializer, Repositories, Services (EF implementations)
src/TuitionManagement.Api/       # ASP.NET Core Web API for the mobile clients
  Endpoints/                     # Minimal-API endpoint groups (auth, students, fees, ...)
  Security/                      # Password verification, JWT issuing
  appsettings.json               # <-- API CONNECTION STRING + JWT KEY LIVE HERE
src/TuitionManagement/           # The MAUI app (Windows + Android + iOS)
  App.xaml / App.xaml.cs          # App root, merged resources + converters
  MauiProgram.cs                  # DI container, config, Local/Remote data-access switch
  appsettings.json                # <-- DESKTOP CONNECTION STRING + MODE LIVE HERE
  appsettings.Development.json
  Services/                       # UI-facing services + Services/Api (HTTP implementations)
  Converters/                     # XAML value converters + ViewLocator
  ViewModels/                     # MVVM view models (CommunityToolkit.Mvvm)
  Views/                          # XAML pages + feature ContentViews
  Resources/Styles/               # Colors.xaml, Styles.xaml
  Platforms/                      # AndroidManifest.xml, Info.plist (cleartext HTTP / ATS dev toggles)
```

Both the desktop EF layer and the mobile HTTP layer implement the **same service contracts**
(`TuitionManagement.Shared/Abstractions/DataServiceContracts.cs`), so view models are identical
on every platform and the DI registration in `MauiProgram.cs` decides which one is used.

---

## 2. Prerequisites

- **Windows 10/11** for the Windows desktop target and for building the API
- **Visual Studio 2022 17.12+** with the **.NET Multi-platform App UI development** workload
- **.NET 10 SDK**
- **MySQL 8.0.13+** (Community/Server or Azure Database for MySQL) — MariaDB 10.6+ also works
- EF Core CLI tools (for the migrations path): `dotnet tool install --global dotnet-ef`

For the Android target add:

- **JDK 21** (Microsoft OpenJDK) and the **Android SDK** (API 35 platform + build-tools) —
  both are installed by the VS workload; `dotnet build` picks them up from
  `C:\Program Files (x86)\Android\android-sdk` / `JAVA_HOME` automatically
- An emulator (AVD) or a USB-debugging device

For the iOS target:

- A **Mac with Xcode 16+** — network-paired to this PC (`dotnet build -f net10.0-ios`) or
  used directly. iOS cannot be built on Windows alone.

---

## 3. Configure the connection string

The connection string is **never hard-coded in source**. It is loaded at runtime from
`appsettings.json` (plus environment variables, which override file values) in **two** places:

| File | Used by |
|------|---------|
| `src/TuitionManagement/appsettings.json` | the Windows desktop app (direct MySQL access) |
| `src/TuitionManagement.Api/appsettings.json` | the API (mobile clients) |

Edit `ConnectionStrings:DefaultConnection` in the one(s) you use:

```jsonc
// MySQL on localhost (default port 3306)
"Server=localhost;Port=3306;Database=TuitionManagementDB;User Id=root;Password=YOUR_PASSWORD;"

// Remote / managed MySQL host
"Server=mydb.example.com;Port=3306;Database=TuitionManagementDB;User Id=appuser;Password=YOUR_PASSWORD;SslMode=Required;"
```

Override without editing files: `ConnectionStrings__DefaultConnection` (works for both the app
and the API). On Windows `appsettings.json` is copied next to the binary, so it remains
**editable after publishing**; on Android/iOS it is packaged inside the app bundle, which is
why the mobile-specific settings below are exposed in the app UI instead.

---

## 4. Create the database — choose ONE path

### Path A — Run the SQL script (recommended, includes rich seed data)

1. Run `Database/TuitionManagementDB.mysql.sql` against your server, e.g. `mysql -u root -p < Database/TuitionManagementDB.mysql.sql` (or open it in MySQL Workbench).
2. It creates the database, all tables/constraints/indexes/stored procedures, a receipt-sequence helper table, and seed data.
3. Done. The app detects existing tables and skips schema creation.

### Path B — EF Core migrations

The EF model in `src/TuitionManagement.Data/AppDbContext.cs` is fully configured (with a design-time factory that reads the same configuration). Generate the initial migration and apply it:

```bash
cd src/TuitionManagement.Data
dotnet ef migrations add InitialCreate
dotnet ef database update
```

Or from Visual Studio's **Package Manager Console** (set the default project to `TuitionManagement.Data`):

```powershell
Add-Migration InitialCreate
Update-Database
```

On next launch the app applies any pending migrations automatically (see `DbInitializer`).

### Path C — No script, no migrations

If neither tables nor migrations exist, `DbInitializer` falls back to `Database.EnsureCreated()` and builds the schema directly from the model, then seeds the admin user.

> **Do not mix paths against the same database.** Pick one. Path A gives you the full demo dataset; Paths B/C create the schema and a single admin user.

---

## 5. Seed login

| Username | Password   |
|----------|------------|
| `admin`  | `Admin@123` |

The password is stored as a **PBKDF2-HMAC-SHA256** hash (`100000` iterations, 16-byte salt, 32-byte key), format `{iterations}.{saltBase64}.{keyBase64}`. **Change it after first login** via *Settings → Change Password*.

Path A also seeds sample students, subjects, syllabus, fees, payments, and progress so you can explore immediately.

---

## 6. Build & run — Windows desktop

1. Open `TuitionManagement.sln` in Visual Studio.
2. Set the debug target to **Windows Machine** (`net10.0-windows10.0.19041.0`).
3. Confirm the connection string (Section 3) and create the DB (Section 4).
4. Press **F5**.

At startup the app connects to MySQL, ensures the schema/admin exist, then shows the **Login** screen. After sign-in you land on the **Admin Console** with left navigation.

CLI alternative:

```bash
dotnet build src/TuitionManagement/TuitionManagement.csproj -f net10.0-windows10.0.19041.0
```

---

## 7. Run the API (required for Android/iOS)

The API is a thin ASP.NET Core project that hosts the same EF Core model and exposes every
service operation as a REST endpoint under `/api` (JWT bearer auth).

```bash
# Development — listens on http://0.0.0.0:5180 (see Urls in its appsettings.json)
dotnet run --project src/TuitionManagement.Api

# Stable signing key across restarts (recommended once you stop testing)
setx Jwt__Key "a-long-random-string-of-at-least-32-characters"
```

- **`Jwt:Key`** (`src/TuitionManagement.Api/appsettings.json`) must not be hard-coded in source.
  It is blank by default: the API then generates a random key once and saves it to
  `jwt-signing.key` next to the executable (readable only by SYSTEM, Administrators and the
  account that created it), so sign-ins survive restarts and updates. Supplying a key shorter
  than 32 characters is rejected at startup. To use your own, set the environment variable `Jwt__Key`.
- Verify it is alive: `curl http://localhost:5180/api/health` →
  `{"success":true,"detail":"Database connection successful."}`
- The API never returns `User.PasswordHash`.
- The Swagger-free default is intentional; add `Microsoft.AspNetCore.OpenApi` if you want a UI.

### 7a. Install the API on a server as a Windows service (setup wizard)

`installer/Api/` builds `VeersAcademyApi-Setup-<version>.exe`, an Inno Setup wizard that installs the
API as the **`VeersAcademyApi`** Windows service (delayed auto-start, restarts itself on failure).

1. Install [Inno Setup 6](https://jrsoftware.org/isinfo.php) once on the build machine
   (`winget install JRSoftware.InnoSetup`).
2. Run `.\installer\Api\build-installer.ps1`. Output: `installer\Api\Output\VeersAcademyApi-Setup-<version>.exe`.
   The API is published self-contained, so the server needs no .NET runtime.
3. Run the setup on the server. The wizard asks for the **MySQL server, database, user and
   password**, then the ports (MySQL 3306, API 5180). It writes them to
   `C:\Program Files\Veers Academy\API\appsettings.Production.json` (SYSTEM/Administrators only)
   and can add a Windows Firewall rule so phones can reach the API.

**Updating:** bump `<Version>` in `TuitionManagement.Api.csproj`, rebuild the setup and run it on
the server, or silently with `VeersAcademyApi-Setup-x.y.z.exe /VERYSILENT /SUPPRESSMSGBOXES`.
The wizard shows the database and port pages filled in with the current settings, so you can confirm
or change them (a silent update leaves them as they are). The setup stops the service, replaces the
program files and starts the service again. It keeps the
folder, `appsettings.Production.json`, `jwt-signing.key` and `Backups`. Running an older setup over
a newer install asks before it downgrades.

**Migrating a manual install:** if a `VeersAcademyApi` service already runs from another folder
(e.g. `C:\VeersAcademyApi`), the setup copies that folder's `appsettings.json` to
`appsettings.Production.json` and points the service at the new folder. After that you can delete
the old folder. To change database settings later, run the setup again, or edit
`appsettings.Production.json` as Administrator and restart the service.

**Antivirus/SmartScreen:** the setup is a standard Inno Setup package with full version info, no
packers and no downloads. It calls only `sc`, `net`, `netsh` and `icacls` from System32. For a
warning-free install, sign it with a code-signing certificate:
`.\installer\Api\build-installer.ps1 -CertificateThumbprint <thumbprint>` (needs the Windows SDK's
`signtool`). An unsigned build is safe but may show "Unknown publisher".

---

## 8. Build & run — Android

1. Start the API (Section 7) — the emulator reaches the host machine's loopback as `10.0.2.2`.
2. Set the Android target:
   ```bash
   dotnet build src/TuitionManagement/TuitionManagement.csproj -f net10.0-android
   # or, with an emulator/device attached:
   dotnet build src/TuitionManagement/TuitionManagement.csproj -t:Run -f net10.0-android
   ```
3. Sign in with `admin` / `Admin@123`.

**How the client finds the API.** `Api:BaseUrl` in `src/TuitionManagement/appsettings.json`
defaults to blank, which means:

| Platform | Default API address |
|----------|--------------------|
| Android emulator | `http://10.0.2.2:5180` |
| Windows / iOS simulator | `http://localhost:5180` |

On a real phone or tablet, open **Settings → API address** in the app and enter
`http://<your-pc-lan-ip>:5180` (e.g. `http://192.168.1.20:5180`); the value is stored in
device preferences and survives restarts. The PC's firewall must allow inbound TCP 5180.

> **Cleartext HTTP is development-only.** Android is built with
> `android:usesCleartextTraffic="true"` (`Platforms/Android/AndroidManifest.xml`) and iOS with
> `NSAllowsLocalNetworking` (`Platforms/iOS/Info.plist`) so plain-HTTP LAN testing works.
> For anything beyond a dev LAN, host the API on HTTPS and remove both toggles.

---

## 9. Build & run — iOS / Mac Catalyst

iOS builds require a Mac with Xcode:

```bash
# Mac paired to this PC (see `dotnet workload` / VS "Pair to Mac")
dotnet build src/TuitionManagement/TuitionManagement.csproj -f net10.0-ios

# Mac Catalyst (desktop-class iPad app on macOS)
dotnet build src/TuitionManagement/TuitionManagement.csproj -f net10.0-maccatalyst
```

The iOS TFMs are only added to `TargetFrameworks` when building on macOS
(`TuitionManagement.csproj`), so Windows/Linux builds stay green. On the iOS simulator the API
default `http://localhost:5180` works as-is when the API runs on the same Mac.

### Using the Windows app as a mobile-rehearsal client

`DataAccess:Mode` in `src/TuitionManagement/appsettings.json` selects the data path on Windows:

```jsonc
"DataAccess": { "Mode": "Remote" }   // Windows talks to the API over HTTP — exactly what Android/iOS do
"DataAccess": { "Mode": "Local"  }   // Windows talks to MySQL directly (default)
```

Run the Windows app in `Remote` mode to exercise the whole mobile HTTP stack without an
emulator. `Local` remains the default so the desktop keeps working when the API is not running.

---

## 10. Feature map (what's implemented)

- **Login / Auth** — hashed passwords, session, Remember Me, logout, JWT for the API, roles ready for future expansion.
- **Dashboard** — student, current-month fee, and syllabus statistics loaded live from the database, plus an active-ratio visualization.
- **Student Management** — add/edit/view/deactivate (soft delete), search, filter by status/class, subject assignment, student profile with fees + syllabus progress.
- **Subject Master** — CRUD, duplicate prevention, activate/deactivate, search.
- **Fee Management** — monthly fee generation, collection grid, transactional payment entry with receipt numbering and over-payment guard (advance toggle), fee history, pending/outstanding with days-pending.
- **Syllabus Management** — syllabus → chapters → topics tree CRUD.
- **Student Syllabus Status** — per-subject progress, per-topic status editing, auto-computed subject and overall progress.
- **Reports** — Student, Fee, Outstanding, Syllabus Progress, with CSV export.
- **Settings** — preferences, connection test, change password, API address (mobile).

Business rules enforced: unique admission number, unique student-subject mapping, one fee record per student/month/year, automatic balance and status recalculation, soft deletes for students, audit timestamps/user on create/update/payment, and transactional financial writes.

---

## 11. Build & run checklist

Desktop (Windows):

- [ ] Windows + Visual Studio 2022 with MAUI workload + .NET 10 SDK
- [ ] MySQL reachable
- [ ] `appsettings.json` connection string points at your server
- [ ] Database created via **one** of Path A / B / C
- [ ] (Path B) `dotnet ef migrations add InitialCreate` + `database update`
- [ ] Solution builds with 0 errors
- [ ] App launches → Login screen
- [ ] Sign in with `admin` / `Admin@123`
- [ ] Dashboard shows live counts
- [ ] Add a student, assign subjects, generate monthly fees, record a payment, verify receipt + status
- [ ] Change the admin password

Mobile (Android / iOS):

- [ ] JDK 21 + Android SDK installed (Android) or a paired Mac (iOS)
- [ ] `dotnet run --project src/TuitionManagement.Api` and `/api/health` returns success
- [ ] `Jwt__Key` set if you want sessions to survive an API restart
- [ ] Device/emulator can reach the PC on port 5180 (Settings → API address on real devices)
- [ ] `dotnet build -f net10.0-android` (or `-f net10.0-ios`) succeeds
- [ ] Sign in on the device and confirm the dashboard matches the desktop

---

## 12. Security notes

- Passwords are never stored in plain text (PBKDF2-SHA256, per-user salt) and never leave the API (`User.PasswordHash` is not serialized).
- All data access goes through EF Core (parameterized) — no string-concatenated SQL, no SQL in the UI layer.
- The connection string lives in configuration, not source. The JWT signing key likewise (`Jwt:Key` / `Jwt__Key`).
- Mobile clients hold only a short-lived JWT (default 12 h) in memory — no database credentials are shipped to devices.
- Financial writes use database transactions; fee/payment rows are never hard-deleted.
- Cleartext HTTP (`usesCleartextTraffic`, `NSAllowsLocalNetworking`) is enabled for LAN development only — turn it off and use HTTPS for production.
- Extend roles via the `UserRole` enum and `Users.Role` column; the auth layer already separates authentication from session/authorization.
