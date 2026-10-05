import { Injectable, inject } from '@angular/core';
import { Title } from '@angular/platform-browser';
import { type RouterStateSnapshot, TitleStrategy } from '@angular/router';

/**
 * A route's title is the screen's name ("Systems"), which the sign-in page also uses to say where the user goes back
 * to; the browser's title adds the app's ("Systems · VITALS").
 */
@Injectable({ providedIn: 'root' })
export class VitalsTitleStrategy extends TitleStrategy {
  private readonly title = inject(Title);

  override updateTitle(snapshot: RouterStateSnapshot): void {
    const screen = this.buildTitle(snapshot);
    this.title.setTitle(screen ? `${screen} · VITALS` : 'VITALS');
  }
}
