# SQLCLUS01

*System record · Database server template v1 · Exported Oct 3, 2026 at 14:32 UTC*

Two-node SQL Server cluster that holds the county’s application databases: payroll, permits and grants.

- **Also known as:** Production SQL cluster
- **Class:** A, 90-day review
- **Clustered:** Yes
- **Generic host name:** `sqlclus01.corp.riverton.example`
- **Type:** Infrastructure
- **Owner:** Nadia Kerr · nadia.kerr@riverton.example
- **Template:** Database server (v1)
- **Last reviewed:** Sep 8, 2026 by Nadia Kerr, 25 days before this export
- **Next review due:** Dec 7, 2026 · Class A: every 90 days
- **In this file:** Components, knowledge entries, attachments. Sensitive fields left out.

**Contents:** Overview · Database server · Environments · Support contacts · Components · Common problems and solutions · Links · *Certificates and secrets left out*

## Overview

Applications connect to the generic host name `sqlclus01.corp.riverton.example` or one of its DNS aliases, never to a node, so a failover doesn’t change their connection strings.

Patching: one node at a time on the second Sunday of the month, after failing the databases over to the other node.

## Database server

**DNS aliases:** `sqlprod.corp.riverton.example`\
`payroll-db.corp.riverton.example`

**Engine and version:** SQL Server 2022 Enterprise, CU 14

**Instances:**

| Instance | Port |
| --- | --- |
| MSSQLSERVER | 1433 |
| REPORTING | 14333 |

## Environments

*2 servers*

| Host | DNS aliases | Platform |
| --- | --- | --- |
| **Production** · 2 servers |   |   |
| `sqlclus01-n1.corp.riverton.example` | `hrsql-p02.corp.riverton.example` | Virtual |
| `sqlclus01-n2.corp.riverton.example` |   | Virtual |

## Support contacts

| Name | Role | Phone | Email or portal |
| --- | --- | --- | --- |
| **DBA Team**<br>Internal | Primary support (team) | `x4700` | [dba@riverton.example](mailto:dba@riverton.example) |
| **Nadia Kerr**<br>Internal | Database administrator | `x4721` | [nadia.kerr@riverton.example](mailto:nadia.kerr@riverton.example) |
| **Server Team**<br>Internal | Virtual hosts and storage | `x4650` | [servers@riverton.example](mailto:servers@riverton.example) |

> **Certificates and secrets were left out of this export.** Their details are in VITALS, on SQLCLUS01’s page.

## Components

*1 component*

### Payroll database

*Component of SQLCLUS01 · Database template v1 · Database · Infrastructure*

Pay runs, pay history and deductions for Harbor HR.

#### Database

**Database name:** HarborPayroll

**Instance:** MSSQLSERVER

**Data owner:** **Priya Raman** · Payroll lead\
`x4471` · [priya.raman@riverton.example](mailto:priya.raman@riverton.example)

**Purpose:** Pay runs, pay history and deductions for Harbor HR. The Payroll export feed reads the closed payroll from it every night.

**Backup schedule:** Full nightly at 01:00; log every 15 minutes

**Retention:** Full backups 35 days, log backups 7 days. Year-end copies 7 years.

**Maintenance window:** Second Sunday of the month, 02:00–04:00 Central, with SQLCLUS01’s patching

#### Restore procedure

1. Tell Payroll (Priya Raman, x4471), then pause the Payroll export feed in the job console.
2. Restore the last full backup from `\\bkp01\sql\HarborPayroll` with `NORECOVERY`.
3. Apply the log backups up to the chosen time; the last one `WITH RECOVERY`.
4. Run `DBCC CHECKDB (HarborPayroll)`, and check last night’s pay run totals with Payroll.
5. Resume the export feed.

#### Links

| Link | Record | Note |
| --- | --- | --- |
| Required by | **Harbor HR**<br>System · Vended · class A | Pay runs, pay history and deductions live here. |
| Required by | **Payroll export feed**<br>Interface on Harbor HR | Reads the closed payroll every night at 01:30. |

## Common problems and solutions

*3 entries, newest first*

### KB-0045 Applications lose their connection after a failover

*Sep 21, 2026 · Nadia Kerr · Tags: failover*

**Symptoms:** Right after the cluster fails over, some applications report “A network-related error occurred” for about a minute.

**Cause:** They connect to a node’s own name instead of the generic host name, so they follow the old node.

**Solution:** Change the connection string to `sqlclus01.corp.riverton.example` or one of its DNS aliases, then restart the application.

### KB-0041 Year-end pay run fills the log drive

*Payroll database · Sep 17, 2026 · Nadia Kerr · Tags: year-end, disk*

**Symptoms:** The year-end pay run stops with “The transaction log for database HarborPayroll is full”.

**Cause:** The year-end run writes far more than a normal night, and the log backups can’t keep up.

**Solution:** Take a log backup at once, then grow the log drive by 20 GB before the next year-end run.

### KB-0039 Backups fail on the node that just became active

*Sep 15, 2026 · Nadia Kerr · Tags: backup*

**Symptoms:** The first nightly backup after a failover fails with “Cannot open backup device”.

**Cause:** The backup share’s permissions name each node, and only the old one was added.

**Solution:** Give both nodes’ computer accounts write access to `\\bkp01\sql`, then run the backup job again.

## Links

| Link | Record | Note |
| --- | --- | --- |
| Depends on | **Active Directory**<br>System · Vended · class C | Service accounts and the failover cluster’s sign-in. |

---

**Export record** · vitals.export/v1

- **Exported:** Oct 3, 2026 at 14:32 UTC
- **By:** Marcus Lee
- **Format:** Markdown
- **Included:** Components, knowledge entries, attachments. Sensitive fields left out.
- **Record last changed:** Oct 3, 2026 by Marcus Lee

A copy of SQLCLUS01 as it was when it was exported. The record in VITALS is the one to trust; it may have changed since.
