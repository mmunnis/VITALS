import { HttpErrorResponse } from '@angular/common/http';
import type { ProblemDetails } from '../api/types';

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
