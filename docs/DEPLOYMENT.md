---
title: ZEN36 - Deployment and operation
subtitle: From an empty server to a client at work, and what to do every week
prepared_for: Whoever installs and runs ZEN36
classification: Internal
version: 1.0
date: 29 December 2026
output_name: ZEN36_Deployment
---

# 1. What runs where

| Part | Port | Reachable from |
|---|---|---|
| Web server with HTTPS (IIS, Nginx or Caddy) | 443 | everybody |
| Screens (Next.js on Node 22 or later) | 3000 | the web server only |
| Server: .NET **or** Java, never both for one client | 5080 or 5081 | the screens only |
| PostgreSQL 18 or later | 5432 | the server only |

One installation per client: own database, own settings, own keys. To begin with, one machine with 4 cores, 16 GB memory and an SSD is a fair start for about fifty people. That is an estimate: **no load test was made yet**.

> **Tried on 2026-12-29** with .NET on an empty database and a login without special rights: publish, `migrate` (10 seconds), start in Production, first administrator, sign-in, backup and trial restore. **Not tried yet:** a clean server, Windows service or systemd, HTTPS with a web server, the screens in production, and the Java server. Note what differs when you do it.

> **Start in our own office**: enter the client under **Clients** (module `clients`). It writes the settings file for section 3 and lists what is left to do by hand.

# 2. Database

1. Install PostgreSQL. Make a login for ZEN36 that is not a superuser, and a database that it owns:

```sql
CREATE ROLE zen36 LOGIN PASSWORD 'a long random password';
CREATE DATABASE zen36 OWNER zen36 ENCODING 'UTF8';
```

2. Let PostgreSQL listen on the server's own network only.
3. Only if a report tool will read the database directly: a superuser runs `db/postgres/000_bootstrap.sql` once; it makes a role that can only read.

# 3. Keys and settings

Everything secret comes from the environment or a file that is not in git.

```powershell
openssl genrsa -out C:\zen36\keys\signing.pem 3072
```

Only the service account may read that file. If it is lost, everybody signs in again; if it is stolen, make a new one at once.

| .NET (environment) | Java (`application-local.yml`) | What |
|---|---|---|
| `ConnectionStrings__Zen36` | `spring.datasource.url`, `username`, `password` | Database |
| `Auth__SigningKeyPath` | `zen36.auth.signing-key-path` | The key above |
| `Iam__BootstrapToken` | `zen36.iam.bootstrap-token` | One random text for the first administrator; remove it afterwards |
| `Licensing__EnabledModules__0`, `__1` ... | `zen36.licensing.enabled-modules` | What the client bought |
| `Edms__StoragePath`, `Desk__StoragePath`, `Hr__StoragePath` | `zen36.edms.storage-path`, `zen36.desk.storage-path`, `zen36.hr.storage-path` | Folders for files, outside the program |
| `Mail__Host`, `Mail__From`, `Mail__User`, `Mail__Password` | - (**Java writes mail to a folder only**: `zen36.mail.pickup-folder`) | Mail, port 587 |
| `ASPNETCORE_ENVIRONMENT=Production` | `zen36.auth.dev-mode` absent or false | **Never Development on a client's server** |

**Check it:** in Development, and with `dev-mode`, a request may name any user in a header and has every right. On a real server this request must answer 401:

```powershell
curl.exe -i -H "X-Dev-User: anybody" http://localhost:5080/api/v1/iam/me
```

The screens need `ZEN36_API_URL` (for example `http://localhost:5080`), and `ZEN36_DEMO_ACCOUNTS=false`.

# 4. Build and start

Run the tests before each release (section 7), then:

```powershell
dotnet publish backends/dotnet/src/Zen36.Host -c Release -o C:\zen36\api
```

```powershell
C:\zen36\api\Zen36.Host.exe migrate
```

`migrate` applies the new SQL files and stops. Then start `Zen36.Host.exe` as a Windows service or a systemd unit with `ASPNETCORE_URLS=http://localhost:5080`.

For Java: `mvnw verify`, then `java -jar zen36-backend.jar migrate`, then the same without `migrate`.

Screens, in `frontend`: `npm ci`, `npm run build`, `npm run start`.

The web server passes everything to port 3000 and must send `X-Forwarded-Proto: https`; without it the sign-in cookie is not marked as secure.

The application sends the browser rules itself (what a page may run, no showing inside another site). One is left to the web server, because only it knows that HTTPS works: `Strict-Transport-Security: max-age=31536000`. Add it once HTTPS has worked for a week; browsers then refuse plain HTTP for a year.

# 5. The first administrator

`POST /api/v1/iam/bootstrap` with `setupToken` (section 3), `userName`, `email`, `displayName` and `password` works only while there are no users. Then: sign in, enter the organisation, make a **second** administrator, and remove the token. From then on two people are needed for each approval.

Before the client starts: accounts, periods, taxes and opening balances, as the chapters of the [user guide](USER_GUIDE.md) say.

# 6. Backup and restore

```powershell
.\tools\backup.ps1 -Database zen36 -User zen36 -To D:\zen36-backups -Files C:\zen36\files\documents, C:\zen36\files\tickets, C:\zen36\files\staff -Keep 30
```

- Every night with Task Scheduler, and a copy to **another place** every day. A backup on the same disk is not a backup.
- Keep the signing key and the settings in the company's password store: they are not in the backup.
- **Every quarter**, on another machine if you can:

```powershell
.\tools\restore.ps1 -From D:\zen36-backups\zen36_20270115_010000 -Database zen36_trial -Trial
```

It checks the checksums, restores into a new database, checks that every journal balances, and drops the trial again. It never touches an existing database.

| Goal | Value to begin with |
|---|---|
| Work that may be lost at most | one day (with PostgreSQL's log archiving: minutes) |
| Time until people can work again | four hours |

**After a disaster:** install as above, restore without `-Trial` and with `-FilesTo`, point the settings at the new database and folders, start, and let the accountant compare the trial balance with the last printed one.

# 7. A new version

1. Tests pass: `.\tools\zen.ps1 test-all`, Java `mvnw verify`, frontend `npm test`.
2. Backup.
3. Stop the server; replace the programs; run `migrate`; start.
4. Look at `/health`, sign in, open one invoice and one report.
5. **Going back:** the database only goes forward. If the new version changed it, restore the backup from step 2.

# 8. What to watch

| What | How | Worry when |
|---|---|---|
| Is it alive | `GET /health` every minute from outside | two failures in a row |
| Errors | The server's log | any `[ERR]`, or many refused sign-ins |
| Disk | database, files, backups | more than 80% full |
| Backup | the newest folder | older than 26 hours |
| Mail and tax queues | Sent emails; eTIMS | anything failed for a day |
| Certificate | expiry date | less than 21 days |

A tool that sends these alerts is not chosen yet.

# 9. Every week, month and year

- **Week**: read errors, look at failed mail, check the backup folder.
- **Month**: security updates of the system, PostgreSQL, .NET or Java, Node; users who left.
- **Quarter**: trial restore; review who has which role.
- **Year**: new signing key; new rates (January, February, July); a security test by somebody else.

# 10. If data may have leaked

1. Lock the users concerned, change the signing key (everybody is signed out), keep the logs.
2. Find out what and whose: security events and the audit log. **Reading is not logged yet**, only changes and sign-ins.
3. The data protection commissioner is told within **72 hours**; the client decides and signs, we help. Confirm the rule with a lawyer.
4. Write down what happened and what was changed.

# 11. Before the first real client

- [ ] Demo users do not exist and `X-Dev-User` is refused
- [ ] Two administrators; bootstrap token removed
- [ ] HTTPS only; `Strict-Transport-Security` sent by the web server; database not reachable from outside
- [ ] Backup ran by itself, and a trial restore worked
- [ ] Alert on `/health` reached a phone
- [ ] Opening balances agreed by the accountant
- [ ] A signed agreement on processing personal data
