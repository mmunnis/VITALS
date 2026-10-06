import { Injectable, inject } from '@angular/core';
import type { CanDeactivateFn } from '@angular/router';

/** A screen holding work that isn't saved (the edit page): whether it has any, and asking the person before it goes. */
export interface UnsavedWork {
  hasUnsavedChanges(): boolean;

  /** Asks whether to leave and throw the changes away (the leave dialog); true to leave. */
  confirmLeave(): Promise<boolean>;
}

/**
 * Protecting unsaved edits (spec 2, sections 2 and 3): leaving the page, closing the tab and signing out ask first.
 * The screen with unsaved work registers here; the route guard, the shell's Sign out and the screen's own
 * `beforeunload` ask it. Once someone chose to sign out, the navigation that follows (to the sign-in page) doesn't ask
 * again; if signing out fails, the next one does. Nothing is kept in the browser: leaving throws the changes away.
 */
@Injectable({ providedIn: 'root' })
export class UnsavedChanges {
  private work: UnsavedWork | null = null;
  private released: UnsavedWork | null = null;

  /** Registers the screen's work; the returned function unregisters it (when the screen goes). */
  register(work: UnsavedWork): () => void {
    this.work = work;
    this.released = null;
    return () => {
      if (this.work === work) {
        this.work = null;
        this.released = null;
      }
    };
  }

  /** True when there is nothing unsaved, or the person chose to leave it (now, or just before, with `release`). */
  async canLeave(): Promise<boolean> {
    const work = this.work;
    if (work && work === this.released) {
      this.released = null;
      return true;
    }

    return !work || !work.hasUnsavedChanges() || work.confirmLeave();
  }

  /** Asks as `canLeave` does; when the person chose to leave, the next navigation doesn't ask again (Sign out). */
  async release(): Promise<boolean> {
    const leave = await this.canLeave();
    this.released = leave ? this.work : null;
    return leave;
  }

  /** The leaving `release` allowed didn't happen (signing out failed): the next navigation asks again. */
  keep(): void {
    this.released = null;
  }
}

/** The route guard of the edit pages: a navigation away asks first when there are unsaved changes. */
export const unsavedChangesGuard: CanDeactivateFn<unknown> = () => inject(UnsavedChanges).canLeave();
