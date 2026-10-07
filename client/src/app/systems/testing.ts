import type { BulkExport } from './bulk-export.service';

/** A bulk export as the API sends it: every system, running, unless the overrides say otherwise. */
export function bulkJob(overrides: Partial<BulkExport> = {}): BulkExport {
  return {
    id: 'job-1',
    state: 'running',
    format: 'html',
    includeArchived: false,
    chosenCount: null,
    startedAt: '2026-10-03T14:32:00Z',
    startedBy: 'Marcus Lee',
    placeInLine: null,
    total: 12,
    done: 7,
    current: 'Keystone Access',
    failedBecause: null,
    finishedAt: null,
    expiresAt: null,
    fileName: null,
    sizeBytes: null,
    systemFiles: 0,
    jsonBytes: 0,
    readmeBytes: 0,
    notExported: [],
    removedAt: null,
    removedBecause: null,
    ...overrides,
  };
}

/** A finished bulk export of every system, its file waiting. */
export const READY: Partial<BulkExport> = {
  state: 'ready',
  done: 12,
  current: null,
  finishedAt: '2026-10-03T14:35:00Z',
  expiresAt: '2026-10-04T14:35:00Z',
  fileName: 'vitals-export-2026-10-03.zip',
  sizeBytes: 19_293_798,
  systemFiles: 12,
  jsonBytes: 2_202_009,
  readmeBytes: 1024,
};

/** A bulk export of three chosen systems, waiting third in line. */
export const WAITING: Partial<BulkExport> = {
  state: 'waiting',
  format: 'docx',
  chosenCount: 3,
  placeInLine: 3,
  total: 0,
  done: 0,
  current: null,
};
