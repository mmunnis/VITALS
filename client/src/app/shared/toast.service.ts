import { Injectable, signal } from '@angular/core';

export interface Toast {
  readonly id: number;
  readonly text: string;
  readonly leaving: boolean;
}

/** How long a toast stays, and how long it takes to fade (the samples' timings). */
export const TOAST_MS = 3400;
export const TOAST_FADE_MS = 260;

/**
 * Short confirmations ("Copied hrapp-p01.corp.riverton.example.", "Marked reviewed."), shown at the top right and
 * announced politely by the shell's toast region. They never carry anything secret.
 */
@Injectable({ providedIn: 'root' })
export class ToastService {
  private next = 1;
  private readonly current = signal<readonly Toast[]>([]);

  readonly toasts = this.current.asReadonly();

  show(text: string): void {
    const id = this.next++;
    this.current.update((toasts) => [...toasts, { id, text, leaving: false }]);
    setTimeout(() => {
      this.current.update((toasts) => toasts.map((toast) => (toast.id === id ? { ...toast, leaving: true } : toast)));
      setTimeout(() => this.current.update((toasts) => toasts.filter((toast) => toast.id !== id)), TOAST_FADE_MS);
    }, TOAST_MS);
  }
}
