# SQLCLUS01

**On call · Database server** · Class A

Two-node SQL Server cluster that holds the county’s application databases: payroll, permits and grants. · **Infrastructure** · owner **Nadia Kerr**

*VITALS · On-call summary · Oct 3, 2026 at 14:32 UTC*

## Connect to

`sqlclus01.corp.riverton.example`  
Generic host name. Instance MSSQLSERVER on port 1433.

## Systems that need it

- **Harbor HR** · Class A · through the Payroll database

## Expired or expiring within 30 days

Nothing.  
Next: the sqlclus01.corp.riverton.example certificate, Nov 20, 2026.

## Who to call

*In this order*

1. **DBA Team** · Primary support (team) · Internal · `x4700` · [dba@riverton.example](mailto:dba@riverton.example)
2. **Nadia Kerr** · Database administrator · Internal · `x4721` · [nadia.kerr@riverton.example](mailto:nadia.kerr@riverton.example)
3. **Server Team** · Virtual hosts and storage · Internal · `x4650` · [servers@riverton.example](mailto:servers@riverton.example)

## Servers

| Host | DNS aliases | Platform |
| --- | --- | --- |
| **Production** · 2 servers |   |   |
| `sqlclus01-n1.corp.riverton.example` | `hrsql-p02.corp.riverton.example` | Virtual |
| `sqlclus01-n2.corp.riverton.example` |   | Virtual |

## Top problems

*The three newest knowledge entries*

- **KB-0045 Applications lose their connection after a failover** · SQLCLUS01 · Sep 21, 2026  
  Fix: Change the connection string to `sqlclus01.corp.riverton.example` or one of its DNS aliases, then restart the application.
- **KB-0041 Year-end pay run fills the log drive** · Payroll database · Sep 17, 2026  
  Fix: Take a log backup at once, then grow the log drive by 20 GB before the next year-end run.
- **KB-0039 Backups fail on the node that just became active** · SQLCLUS01 · Sep 15, 2026  
  Fix: Give both nodes’ computer accounts write access to `\\bkp01\sql`, then run the backup job again.

---

Exported Oct 3, 2026 by Marcus Lee · Check VITALS for anything newer.
