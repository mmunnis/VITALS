import type { components } from './schema';

/** The API's schemas, generated from its OpenAPI document (npm run generate:api). */
export type Schemas = components['schemas'];

export type MeResponse = Schemas['MeResponse'];
export type LoginRequest = Schemas['LoginRequest'];
export type ProblemDetails = Schemas['ProblemDetails'];

/** Every 409: reload when it carries currentConcurrencyStamp or currentVersion, otherwise keep the user's edits. */
export type ConflictProblem = Schemas['ConflictProblem'];

/** The API's base path. Requests use it relatively, so the browser stays on one origin (and Angular adds the XSRF header). */
export const apiBase = '/api/v1';
