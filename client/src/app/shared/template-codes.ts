/** The fixed ids of the seeded templates (spec 1, section 11; sub-project 2 spec 3a for the database ones). */
export const SEEDED_TEMPLATES = {
  vendedSystem: '5eed0000-0000-7000-8000-000000000001',
  developedSystem: '5eed0000-0000-7000-8000-000000000002',
  interface: '5eed0000-0000-7000-8000-000000000003',
  integration: '5eed0000-0000-7000-8000-000000000004',
  scheduledJob: '5eed0000-0000-7000-8000-000000000005',
  databaseServer: '5eed0000-0000-7000-8000-000000000006',
  database: '5eed0000-0000-7000-8000-000000000007',
} as const;

/** The short codes of the seeded templates, as the samples print them on template cards and record plates. */
const SEEDED_CODES: Readonly<Record<string, string>> = {
  [SEEDED_TEMPLATES.vendedSystem]: 'VND',
  [SEEDED_TEMPLATES.developedSystem]: 'DEV',
  [SEEDED_TEMPLATES.interface]: 'IFC',
  [SEEDED_TEMPLATES.integration]: 'INT',
  [SEEDED_TEMPLATES.scheduledJob]: 'JOB',
  [SEEDED_TEMPLATES.databaseServer]: 'DBS',
  [SEEDED_TEMPLATES.database]: 'DB',
};

/** "VND": a seeded template's code, or the first three letters of another template's name. */
export function templateCode(id: string, name: string): string {
  return SEEDED_CODES[id.toLowerCase()] ?? (name.replace(/[^A-Za-z]/g, '').slice(0, 3).toUpperCase() || '—');
}
