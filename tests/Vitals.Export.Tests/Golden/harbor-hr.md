# Harbor HR

*System record · Vended System template v1 · Exported Oct 3, 2026 at 14:32 UTC*

Cloud HR and payroll platform used by all 1,900 county employees for time entry, pay, and benefits.

- **Also known as:** HRIS, Harbor, the HR system
- **Class:** A, 90-day review
- **ServiceNow CI:** `CI0004127` · Harbor HR Production
- **Type:** Vended
- **Owner:** Dana Whitfield · dana.whitfield@riverton.example
- **Template:** Vended System (v1)
- **Last reviewed:** Aug 23, 2026 by Dana Whitfield, 41 days before this export
- **Next review due:** Nov 21, 2026 · Class A: every 90 days
- **In this file:** Components, knowledge entries, attachments, sensitive fields (metadata only)

> **Contains sensitive fields: secrets and certificates (metadata only)**\
> Their names, where they’re used, vault locations, owners and expiry dates are included. Secret values never leave VITALS: each secret says “Value stored in VITALS” or “No value stored”. Keep this file where only the people who need it can read it.

**Contents:** Overview · Environments · Support contacts · Vendor · License and contract · Certificates and secrets · Operations · Components · Common problems and solutions · Links · Attachments

## Overview

Northwind hosts the application. Riverton runs the SAML sign-in connector, the nightly roster sync from the ERP, and the payroll export feed to the bank.

Most outages that are “ours” involve one of these three components. Vendor-side outages are posted at status.northwind.example.

## Environments

*5 servers*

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

## Support contacts

| Name | Role | Phone | Email or portal |
| --- | --- | --- | --- |
| **Dana Whitfield**<br>Internal | System owner | `x4412` | [dana.whitfield@riverton.example](mailto:dana.whitfield@riverton.example) |
| **HRIS Team**<br>Internal | Primary support (team) | `x4400` | [hris@riverton.example](mailto:hris@riverton.example) |
| **Priya Raman**<br>Internal | Payroll lead (business) | `x4471` | [priya.raman@riverton.example](mailto:priya.raman@riverton.example) |
| **Northwind Support Desk**<br>External | Vendor support | `1-800-555-0142` | [support.northwind.example](https://support.northwind.example/) |

## Vendor

**Vendor name:** Northwind Cloud Systems

**Support portal:** [support.northwind.example](https://support.northwind.example/)

**Contract number:** NW-22-0193

**Renewal date:** Jun 30, 2027

**Escalation notes:** Tier 2 through the support portal, then the account manager, Chris Delgado.

## License and contract

**License count:** 2,100

**License model:** Named users, annual subscription

## Certificates and secrets

*Metadata only*

### Certificate: harbor.riverton.example

**Expires in 12 d**

**Issuer:** Sectigo RSA OV

**Thumbprint:** `9F:3A:61:0B:7E:44:D2:19:8C:5A:E3:27:B0:6F:91:D4:3E:88:2A:C1`

**Installed on:** `vip-harbor-443`

**Expires:** Oct 15, 2026 · *12 days after this export*

**Renewal:** Request through the PKI form. The F5 team installs it on the virtual server vip-harbor-443.

### Secret: Northwind API client secret

**Used by:** Nightly roster sync

**Location:** `kv/apps/harbor/northwind-api`

**Owner:** Dana Whitfield

**Expires:** Feb 14, 2027

**Value:** No value stored

## Operations

*Added to this record*

**Maintenance window:** Sundays 02:00–04:00 Central (vendor-managed)

## Components

*3 components*

### Nightly roster sync

*Component of Harbor HR · Scheduled Job template v1 · Scheduled Job · Developed*

Copies new hires, transfers and leavers from the ERP into Harbor HR every night.

#### Overview

Reads employee records from Riverton ERP and sends the changes to Harbor HR through the Northwind API.

#### Job

**Schedule:** Nightly at 23:00

**Host:** `hrapp-p02.corp.riverton.example`

**Run account:** svc\_harbor\_roster

**Failure handling:** The job emails the HRIS Team when it fails. Re-run it from the job console once the ERP is reachable; it picks up every change since the last good run.

### Payroll export feed

*Component of Harbor HR · Interface template v1 · Interface · Developed*

Sends the payroll file from Harbor HR to the bank every night.

#### Overview

Exports the closed payroll from the staging database and sends it to the bank over SFTP. The bank expects the file by 03:00.

#### Environments

| Host | IP | Role |
| --- | --- | --- |
| **Production** · 1 server |   |   |
| `hrsql-p01.corp.riverton.example` | `10.20.6.30` | Export staging |

#### Interface

**Direction:** Outbound

**Protocol:** SFTP

**Endpoint host:** `sftp.northwind.example`

**Schedule:** Nightly at 01:30

**Transfer settings:**

Transfer method: SFTP to sftp.northwind.example, 30 s timeout.

The outbound firewall rule RIV-HR-SFTP on fw-edge-02 allows port 22.

#### Certificates and secrets

##### Secret: svc\_harbor\_sftp

**Expires in 28 d**

**Used by:** Payroll export feed

**Location:** `kv/apps/harbor/sftp`

**Owner:** Dana Whitfield

**Expires:** Oct 31, 2026 · *28 days after this export*

**Value:** Value stored in VITALS

#### Links

| Link | Record | Note |
| --- | --- | --- |
| Depends on | **Payroll database**<br>Database on SQLCLUS01 | Reads the closed payroll every night at 01:30. |

### SAML sign-in connector

*Component of Harbor HR · Integration template v1 · Integration · Vended*

Signs county staff in to Harbor HR with their network accounts.

#### Overview

Northwind's SAML connector, installed on hrapp-p01. It trusts the county's sign-in service and passes the user on to Harbor HR.

#### Integration

**Integrated product:** Riverton sign-in (Active Directory)

**Protocol:** SAML

**Endpoint URL:** Assertion consumer service\
[`https://harbor.riverton.example/saml/acs`](https://harbor.riverton.example/saml/acs)

**Configuration notes:** The connector rejects sign-ins when the server clock is more than 2 seconds off. See KB-0027.

## Common problems and solutions

*6 entries, newest first*

### KB-0031 Payroll export fails with SFTP timeout

*Payroll export feed · Sep 12, 2026 · Marcus Lee · Tags: sftp, firewall*

**Symptoms:** The nightly export job logs “Connection timed out (port 22)” and the bank reports a missing file.

**Cause:** A firmware update on fw-edge-02 reset the outbound rule RIV-HR-SFTP.

**Solution:** Re-apply rule RIV-HR-SFTP, then run `Test-NetConnection sftp.northwind.example -Port 22` and re-run the export from the job console.

### KB-0027 Users stuck in a “Session expired” loop after sign-in

*SAML sign-in connector · Aug 2, 2026 · Dana Whitfield · Tags: saml, sign-in*

**Symptoms:** Users sign in, see Harbor HR for a moment, and land back on the sign-in page with “Session expired”.

**Cause:** Clock drift on hrapp-p01.

**Solution:** Run `w32tm /resync` on hrapp-p01 and confirm the offset is under 2 seconds.

### KB-0024 Timecards missing for new hires

*Nightly roster sync · Jun 20, 2026 · Dana Whitfield · Tags: roster, payroll*

**Symptoms:** A new hire can sign in but has no timecard.

**Cause:** The ERP record has a blank cost center, so the sync skips it.

**Solution:** Ask Payroll to fill the cost center; the next sync picks it up.

### KB-0019 Benefits page loads blank in Edge

*Apr 8, 2026 · Marcus Lee · Tags: browser*

**Symptoms:** The Benefits page shows an empty frame in Microsoft Edge.

**Cause:** Stale site data after a vendor release.

**Solution:** Clear site data for harbor.riverton.example.

### KB-0012 Pay stubs show the prior period

*Jan 15, 2026 · Dana Whitfield · Tags: vendor*

**Cause:** A vendor cache.

**Solution:** Open a Northwind ticket and reference “cache flush”.

### KB-0008 Open enrollment cutover checklist

*Nov 3, 2025 · Dana Whitfield · Tags: checklist*

**Solution:**

1. Confirm the new plan year with Benefits.
2. Freeze benefit changes in Harbor HR at 17:00 on the last day.
3. Ask Northwind to run the cutover job.
4. Check five employees' elections the next morning.

## Links

| Link | Record | Note |
| --- | --- | --- |
| Depends on | **Payroll database**<br>Database on SQLCLUS01 | Pay runs, pay history and deductions live here. |
| Depends on | **Riverton ERP**<br>System · Vended · class C | The nightly roster sync reads employee records from the ERP. |
| Integrates with | **Active Directory**<br>System · Vended · class C | Staff sign in through the SAML sign-in connector. |
| Replaces | **PeopleTrack**<br>System · archived | Retired 2022. |

## Attachments

*1 file in attachments/*

![harbor-architecture.png](attachments/harbor-architecture.png)

`harbor-architecture.png` · PNG image · 2 KB · Added Oct 3, 2026 by Marcus Lee

---

**Export record** · vitals.export/v1

- **Exported:** Oct 3, 2026 at 14:32 UTC
- **By:** Marcus Lee
- **Format:** Markdown, in a .zip with its attachments
- **Included:** Components, knowledge entries, attachments, sensitive fields (metadata only)
- **Record last changed:** Oct 3, 2026 by Marcus Lee

A copy of Harbor HR as it was when it was exported. The record in VITALS is the one to trust; it may have changed since.
