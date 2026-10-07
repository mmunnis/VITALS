# Harbor HR

**On call · System** · Class A

Cloud HR and payroll platform used by all 1,900 county employees for time entry, pay, and benefits. · **Vended** · owner **Dana Whitfield**

*Riverton County IT · On-call summary · Oct 3, 2026 at 14:32 UTC*

## Production URL

[https://harbor.riverton.example](https://harbor.riverton.example/)

## Expired or expiring within 30 days

- **Cert 12 d** `harbor.riverton.example` · Oct 15
- **Secret 28 d** `svc_harbor_sftp` · Oct 31 · Payroll export feed

## Who to call

*In this order*

1. **Dana Whitfield** · System owner · Internal · `x4412` · [dana.whitfield@riverton.example](mailto:dana.whitfield@riverton.example)
2. **HRIS Team** · Primary support (team) · Internal · `x4400` · [hris@riverton.example](mailto:hris@riverton.example)
3. **Priya Raman** · Payroll lead (business) · Internal · `x4471` · [priya.raman@riverton.example](mailto:priya.raman@riverton.example)
4. **Northwind Support Desk** · Vendor support · External · `1-800-555-0142` · [support.northwind.example](https://support.northwind.example/)

## Environments

| Host | IP | Role | URL |
| --- | --- | --- | --- |
| **Production** · 3 servers |   |   |   |
| `hrapp-p01.corp.riverton.example` | `10.20.4.11` | App / SAML connector | [harbor.riverton.example](https://harbor.riverton.example/) |
| `hrapp-p02.corp.riverton.example` | `10.20.4.12` | App / roster sync | None |
| `hrsql-p01.corp.riverton.example` | `10.20.6.30` | Database (export staging) | None |
| **Integration** · 1 server |   |   |   |
| `hrapp-i01.corp.riverton.example` | `10.30.4.11` | All roles | [harbor-int.riverton.example](https://harbor-int.riverton.example/) |
| **Development** · 1 server |   |   |   |
| `hrapp-d01.corp.riverton.example` | `10.40.4.11` | All roles | None |

## Top problems

*The three newest knowledge entries*

- **KB-0031 Payroll export fails with SFTP timeout** · Payroll export feed · Sep 12, 2026  
  Fix: Re-apply rule RIV-HR-SFTP, then run `Test-NetConnection sftp.northwind.example -Port 22` and re-run the export from the job console.
- **KB-0027 Users stuck in a “Session expired” loop after sign-in** · SAML sign-in connector · Aug 2, 2026  
  Fix: Run `w32tm /resync` on hrapp-p01 and confirm the offset is under 2 seconds.
- **KB-0024 Timecards missing for new hires** · Nightly roster sync · Jun 20, 2026  
  Fix: Ask Payroll to fill the cost center; the next sync picks it up.

---

Exported Oct 3, 2026 by Marcus Lee · Riverton County IT · Internal use · Check VITALS for anything newer.
