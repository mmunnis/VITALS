# VITALS Build Guide

Oct 3, 2026 · @Michael

## Purpose

VITALS (Vended and In-house Technology Asset Library System) is a documentation system for an IT department. Technicians use it to record what they know about each IT system, vended or developed, and to publish that knowledge in the format a reader needs.

The goal is one home for this knowledge. It must be fast to record, easy to find, easy to export, and hard to let go stale. When a system fails, a certificate expires, or a technician leaves, the answer must already be in VITALS.

## How to read this guide

This guide gives principles and goals. It does not lock the design. Where it names a feature, treat the feature as a requirement. Where it describes how a feature might work, treat that as one example and feel free to do better.

You are expected to make the design decisions: name the entities, shape the data model, and choose the user experience. When a choice is not obvious, pick the option that keeps the system simple and flexible. Record each decision in a short design log so the team can follow your reasoning.

## Who uses it

The users are IT technicians and developers in a small department. They know their systems well but have little time to write about them. Other people will read without writing: on-call staff, new hires, and managers.

Users need to:

- Create a record for a system in a few minutes, from a template.
- Add fields the template did not include, without help from an administrator.
- Record a problem and its solution while the memory is fresh.
- Find an answer fast when a system is down.
- Export documentation to share with people who do not use VITALS.
- See what is stale and what is about to expire.

## Guiding principles

1. Fast to record, easy to read. A technician must be able to add a note in seconds. A reader must find what they need without scrolling past empty fields.
2. Flexible by design. Do not hard-code the shape of a system record. Templates and user-added fields define the shape. Assume new field types and new templates will come later.
3. Structure where it pays, freedom where it does not. Dates, secrets, certificates, contacts, and servers are typed fields so the system can act on them. Narrative content is rich text.
4. One source, many outputs. The stored record is the truth. Every export format renders from the same data.
5. Nothing goes stale quietly. The system shows age and expiry, and it tells people about them.
6. Safe with sensitive data. Secrets and certificates are handled with care (see Security).
7. Simple over clever. Prefer plain patterns that a small team can maintain for years.

## Core concepts

These are the ideas the system must express. The names are suggestions. Choose better ones if you find them.

- **System**: one vended or developed IT system. It is the main record. A system has a type (Vended or Developed) and starts from a template.
- **Component**: a part of a system that needs its own documentation, such as an interface, a module, an integration feed, or a scheduled job. A component belongs to one system and can use its own template. Decide how deep components can nest; one or two levels is likely enough.
- **Template**: a reusable definition of sections and fields for a kind of system or component. Examples: Vended System, Developed System, Interface. Users create and edit templates. A record keeps working if its template changes later.
- **Section**: a group of fields under a heading. The same sections shape the edit form and the exported document.
- **Field**: one piece of information with a type (see Flexible fields). A field comes from the template or is added to one record by its author.
- **Knowledge entry**: one item in the indexed list of common problems and solutions for a system or component. Each entry has a title, symptoms, cause, solution, and date. Entries must be easy to add and easy to search.
- **Review**: a dated mark that a person confirmed the record is still accurate. Reviews drive the staleness view.
- **Document**: an export of a system, with or without its components, in a chosen format at a point in time.

Also consider links between systems (depends on, integrates with, replaced by). Keep this light.

## Baseline information

Every system record holds these fields, whatever its template. Users may leave some blank.

| Field | Notes |
| --- | --- |
| ServiceNow Configuration Item (CI) ID and name | Entered by hand. No live link to ServiceNow in this version. |
| Short description | One or two sentences. |
| Long description | Rich text. |
| Aliases | Other names people use for the system. Searchable. |
| System class | Rank A, B, C, or D. Make the values configurable. |
| Type | Vended or Developed. |
| Vendor | For vended systems: vendor name, support contact, support portal link, contract or renewal date. |
| Environments | Development, Integration, Production. Each environment lists its servers: host name, IP addresses, role, URL. Allow more environments if a team needs them. |
| Support contacts | People and teams, with role, phone, email, and a link to a directory page for full details. Mark each contact as internal or external. |
| Common problems and solutions | The knowledge entries described above. |
| Owner and last review date | Who is accountable and when the record was last confirmed. |

Developed systems will also want repository links, build and deploy notes, and dependency lists. Vended systems will want license, contract, and vendor escalation details. Templates supply these differences. The baseline above should not grow to cover every case.

## Flexible fields

Users add fields to a template, or to one record, without developer help. Each field has a type. The type decides how the field is edited, validated, displayed, exported, and watched by automation.

Provide at least these types:

| Type | What it must do |
| --- | --- |
| Text, rich text | Notes, procedures, descriptions. |
| Number, date, checkbox | Simple typed values. |
| URL | A clickable link with a label. |
| IP address, host name | Validated and searchable. |
| Contact | Name, role, phone, email, directory link, and an internal or external flag. |
| Server | Host, IP, role, environment, notes. |
| Secret | Name, where it is used, expiration date, and where the secret lives (for example a vault path). See Security for whether to store the value. |
| Certificate | Subject, issuer, thumbprint, expiration date, where it is installed, renewal notes. |
| Attachment | Files such as architecture diagrams, PDFs, and images. Images show inline in the record and in exports. |
| List and table | Repeating groups of the types above, for example a list of servers or a table of ports. |
| Link to a system or component | For dependencies and integrations. |

Design the field model so a new type can be added later with limited change. Each field carries a label, help text, a required flag, a display order, and a section. Secrets and certificates must expose their expiration dates to the dashboard and the reminder job, whatever template or record they live in.

## Output formats

A user picks a system, chooses what to include (components, knowledge entries, attachments, sensitive fields), and exports. Every export renders from the stored record. The same content order and headings appear in every format.

Required formats:

- Stand-alone HTML: one file, with styles and images embedded. Readable offline and printable.
- Markdown: clean and portable, ready for a wiki or a repository.
- Word (.docx) and PDF: for people who expect documents.
- JSON: the full record, for scripts and for import into another tool. Keep the format stable and versioned so a JSON import is possible later.

Also consider:

- A bulk export of all systems, for backup and for handing to a new team.
- A one-page summary for on-call use: contacts, environments, top problems.
- Export themes, so the department can set a house style. Match the look of the application.

## Dashboard, reminders, and automation

The dashboard answers three questions when a user signs in:

- What has not been reviewed or updated in some time? Show the age. Let the user set the threshold, and let a system class demand a shorter review cycle.
- What expires soon? Certificates and secrets, sorted by date, with the system and component they belong to and who to contact.
- What is incomplete? Records with required fields empty, or systems with no knowledge entries.

Reminder emails:

- Send a reminder for secrets and certificates that expire within a configurable window, for example 90, 30, and 7 days. Send it to the system owner and internal support contacts only. Do not email external or vendor contacts. Include a link to the record.
- Send a reminder when a record passes its review date.
- Keep a log of reminders sent. Let a user acknowledge a reminder and record what was done.

Run these checks in a background job. Make the schedule and the email settings configurable. Send email through SMTP; assume an internal relay. Nothing reads from servers, devices, or ServiceNow in this version. People enter all data.

## Search

Search is the fastest path to an answer during an incident, so it must be good. A user types a few words and gets a ranked list of matches across all systems, components, fields, knowledge entries, and attachments where practical.

Expectations:

- Rank matches so the best ones come first. A hit on a system name or alias outranks a hit in a long description. A hit in a knowledge entry title ranks high.
- Show where each hit came from (system, component, field, knowledge entry) and a short snippet.
- Offer filters: system type, system class, template, owner, environment.
- Return results fast for a few hundred systems and thousands of knowledge entries.
- Tolerate typos and partial words where the chosen engine allows it.

Choose the search technology. SQL full-text search is acceptable if it meets the ranking goals. A dedicated engine is acceptable if it does not add heavy operations work.

## Technology stack and conventions

- Backend: C# on .NET 10 with ASP.NET Core Web API and Entity Framework Core. Use a relational database. SQL Server is the likely production target, so keep the schema portable and avoid vendor-specific features without a reason.
- Project layout: one solution that holds the API and the Angular client together. The ASP.NET Core app serves the built Angular files, so one deployment and one start command bring up both. Keep the Angular source in a folder inside the same solution. During development, run the Angular dev server with a proxy to the API, or use the ASP.NET Core SPA integration. Either way, a new developer should clone, run one command, and see the app.
- Frontend: Angular, current major version, with a signals-first architecture. Use standalone components, signal inputs and outputs, computed state, and the resource APIs for data loading. Do not use NgModules. Keep RxJS at the edges where it is still the right tool. Note: "AngularJS" in the request means modern Angular, not the 1.x framework.
- User interface: design a new, clean, well-considered interface. Do not adopt an existing design system. Define colors, spacing, and type once as tokens so the look can change in one place. Support three theme modes: System, Light, and Dark. Remember the user's choice across sessions and browsers.
- User preferences: store per-user settings on the server, keyed to the account, so they follow the user. At minimum, remember the theme mode and the number of records shown in each table or list. Apply them the next time the user signs in.
- API: JSON over HTTPS with a clear, versioned contract. Publish an OpenAPI document. Consider generating the Angular client from it.
- Flexible fields: store user-defined fields in a way that stays queryable. A typed field catalog with values stored by type, or a JSON column with a field index, are both reasonable. Explain the choice.
- Exports: render on the server so all formats share one renderer and one content model.
- Testing: unit tests for the field model, validation, rendering, and ranking. A few end-to-end tests for the main flows.
- Development: Windows, VS Code, Git. Keep setup to a few commands. Provide seed data with two or three sample systems and a local administrator account so the app is useful on first run.

## Security, access, and sensitive data

- Authentication: support local accounts and single sign-on, and make the mode configurable: local only, SSO only, or hybrid with both. Local accounts live in the application database with hashed passwords and must work with no external dependency, so the app can be built and tested on a developer machine. SSO uses Microsoft Entra ID with OpenID Connect and is the long-term goal. Plan for a role claim from SSO that maps to a directory group, and for roles assigned in the app for local accounts.
- Roles: at least Reader, Editor, and Administrator. Administrators manage templates, field types, and settings. Editors create and change records. Readers read and export. Keep the role design simple and refine it later.
- Secrets: secret values may be stored in the database. Encrypt them at rest, hide them by default, show a value only when a user asks for it, and log who viewed it and when. Store the name, purpose, location (for example a vault path), owner, and expiration date with each secret, so the record is useful even when no value is stored.
- Audit: record who changed what and when, for every system, component, and template. A history view per record is valuable. A full diff is a bonus.
- Exports that include sensitive fields must say so. The user must be able to leave those fields out.
- Secure defaults: HTTPS only, input validation, safe file handling for attachments, and no secrets in source control.

## Out of scope

- No live integration with servers, network devices, or endpoints. VITALS does not discover or poll anything.
- No live integration with ServiceNow in this version. CI IDs and names are entered by hand. Leave room for an import later.
- No ticketing, change management, or monitoring.
- No mobile app. A responsive web UI is enough.

## What you are free to decide

You own these decisions. Make them, explain them briefly, and move on:

- Entity names, the database schema, and the storage pattern for flexible fields.
- The template editor and how a record departs from its template.
- How components nest and how deep.
- The search engine and the ranking method.
- The export rendering pipeline.
- The visual layout of the record page and the dashboard.
- Anything this guide does not mention.

If you see a better idea than one described here, propose it. The goal is a system technicians enjoy using, not a literal reading of this guide.

Suggested order of work:

1. Data model and API for systems, templates, fields, components, and knowledge entries.
2. The record editor and viewer in Angular.
3. Markdown and JSON export, then HTML, Word, and PDF.
4. Search.
5. Dashboard and reminder jobs.
6. Authentication, roles, and audit.

Deliver a working slice early and often. Keep a short design log of the decisions you made and why.
