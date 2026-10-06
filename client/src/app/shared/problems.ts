import { HttpErrorResponse } from '@angular/common/http';
import type { ConflictProblem, ProblemDetails } from '../api/types';

/**
 * What to tell people when a read fails (sub-project 2 spec 6), in the place that failed: the page around it keeps
 * working, and a "Try again" button sits next to the message. A 404 has its own screen on the record pages.
 */
export function loadFailure(error: unknown): string {
  const status = error instanceof HttpErrorResponse ? error.status : -1;
  if (status === 0) {
    return 'VITALS couldn’t reach the server (network error). Check your connection, then try again.';
  }

  if (status === 403) {
    return 'Your role can’t see this. Ask a VITALS administrator if you need it.';
  }

  if (status >= 500) {
    return `The server had a problem (error ${status}). Try again in a moment.`;
  }

  return titleOf(error) ?? (status > 0 ? `Something went wrong (error ${status}).` : 'Something went wrong.');
}

/**
 * What to tell people when an action fails: a 403 says the role can't do it (`can` is what the action is, "mark
 * records reviewed"), a refusal with a reason (400, 409) gives the API's reason, and the rest is said as for reads.
 */
export function actionFailure(error: unknown, can: string): string {
  const status = error instanceof HttpErrorResponse ? error.status : -1;
  if (status === 403) {
    return `Your role can’t ${can}. Ask a VITALS administrator if you need to.`;
  }

  return loadFailure(error);
}

/** True for a 404. */
export function isNotFound(error: unknown): boolean {
  return error instanceof HttpErrorResponse && error.status === 404;
}

function titleOf(error: unknown): string | null {
  if (error instanceof HttpErrorResponse && error.error && typeof error.error === 'object') {
    const title = (error.error as ProblemDetails).title;
    return typeof title === 'string' && title.length > 0 ? title : null;
  }

  return null;
}

/** A refused save's problems by path (a 400 with `errors`), or null for any other failure. */
export function validationErrors(error: unknown): Readonly<Record<string, readonly string[]>> | null {
  if (!(error instanceof HttpErrorResponse) || error.status !== 400 || !error.error || typeof error.error !== 'object') {
    return null;
  }

  const errors = (error.error as { errors?: unknown }).errors;
  return errors && typeof errors === 'object' && Object.keys(errors).length > 0 ? (errors as Record<string, readonly string[]>) : null;
}

/**
 * A 409: someone else saved first when it carries the record's current stamp (spec 2, section 3, "Conflicts"), or a
 * refusal to show as it is (archived meanwhile, a name taken). Null for any other failure.
 */
export function conflictOf(error: unknown): { readonly stamp: string | null; readonly title: string } | null {
  if (!(error instanceof HttpErrorResponse) || error.status !== 409) {
    return null;
  }

  const problem = (error.error && typeof error.error === 'object' ? error.error : {}) as ConflictProblem;
  return {
    stamp: typeof problem.currentConcurrencyStamp === 'string' ? problem.currentConcurrencyStamp : null,
    title: titleOf(error) ?? 'Someone else changed this record.',
  };
}
