# helpdesk-portal

A polished IT helpdesk portal built with ASP.NET Core and PostgreSQL. This public version is sanitized for portfolio use and includes demo-friendly workflows for ticketing, knowledge base management, attachments, automation hooks, and reporting.

## What it does

- Create, edit, assign, and resolve support tickets
- Manage a searchable knowledge base
- Upload and download ticket attachments
- Receive live ticket updates with SignalR-powered toast notifications
- View dashboard analytics for ticket volume, priorities, statuses, and KB coverage
- Import tickets from email using a simple secure intake endpoint
- Seed safe demo tickets and articles for portfolio screenshots

## Tech stack

- ASP.NET Core 8
- Razor Pages + MVC
- Entity Framework Core
- PostgreSQL
- SignalR
- Bootstrap
- Chart.js

## Portfolio-ready features added

### 1. Email-to-ticket intake
Send a POST request to `/api/intake/email` with header `X-Helpdesk-Key`.

Example payload:

```json
{
  "subject": "Unable to access VPN from home",
  "from": "employee@example.com",
  "body": "User receives an authentication error while signing in.",
  "priority": "High",
  "projectId": 1
}
```

Enable it in `appsettings.json`:

```json
"EmailIntake": {
  "Enabled": true,
  "ApiKey": "replace-with-a-long-random-secret",
  "DefaultProjectId": 1,
  "AllowedSenderDomain": ""
}
```

This works nicely with Power Automate, Zapier, Make, or an email-forwarding webhook.

### 2. Ticket status automation
- Assigned work automatically moves into **In Progress**
- Save & Resolve keeps the workflow fast for technicians
- Comment and attachment activity updates the ticket timestamp for better reporting

### 3. File attachments
Users can upload supporting files directly from the ticket details page. Great for screenshots, logs, PDFs, exports, and troubleshooting evidence.

### 4. Real-time notifications
SignalR keeps the UI fresh and surfaces live toast alerts when tickets are updated, assigned, or commented on.

### 5. Dashboard analytics
The Reports page includes:
- 30-day ticket trend
- created vs resolved view
- tickets by priority
- status distribution
- knowledge base category coverage
- average resolution time

## Demo data
This project seeds public-safe sample tickets and articles on startup when:

```json
"DemoData": {
  "SeedOnStartup": true
}
```

Turn it off if you want a blank environment.

## Local setup

1. Clone the repo
2. Update `ConnectionStrings:DefaultConnection` in `appsettings.json`
3. Run the database
4. Start the app with Visual Studio or `dotnet run`

## Recommended GitHub topics

`helpdesk` `ticketing-system` `it-support` `aspnet-core` `postgresql` `signalr` `knowledge-base`

## Resume / portfolio description

Built a full-stack IT helpdesk portal with ticket management, knowledge base tooling, file attachments, live notifications, analytics dashboards, and email-to-ticket automation.

## Disclaimer

This repository is a sanitized public portfolio version. It does not include proprietary company branding, private user data, or internal business records.


## Local development defaults

This public demo now defaults to **SQLite** for local development, so you can run it without installing PostgreSQL.

- Default local DB file: `App_Data/helpdesk-portal.db`
- Switch to PostgreSQL by setting `DatabaseProvider` to `Postgres` and updating `ConnectionStrings:DefaultConnection`.

## Multi-tenant branding demo

The app now supports lightweight tenant-aware branding.

- Edit tenants at `/Admin/Branding`
- Switch tenants with a query string like `?tenant=acme`
- Optionally map tenants to hostnames in the branding settings


## Run modes

### Fastest local demo (SQLite)
This repo defaults to **SQLite** in `appsettings.json`, so you can clone it and run without installing PostgreSQL.

```bash
dotnet restore
dotnet run
```

### PostgreSQL on your LAN
Production config is pre-wired for PostgreSQL at `192.168.1.205:5432`.

1. Open `appsettings.Production.json`
2. Replace `Password=CHANGE_ME` with the real password
3. Make sure PostgreSQL on `192.168.1.205` allows remote connections
4. Run with:

```bash
dotnet run --environment Production
```

### Tenant demo
Try tenant-specific branding locally with:

- `https://localhost:5001/?tenant=default`
- `https://localhost:5001/?tenant=acme`

## SaaS-style upgrades included

- Multi-tenant organization branding
- SQLite for friction-free local demos
- PostgreSQL config for shared or production databases
- SignalR live ticket notifications
- Demo-safe seeded users, tickets, and articles
- Attachment uploads and analytics dashboards
