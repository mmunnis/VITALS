import { Injectable, inject } from '@angular/core';
import { Title } from '@angular/platform-browser';
import { type RouterStateSnapshot, TitleStrategy } from '@angular/router';

/**
 * A route's title is the screen's name ("Systems"), which the sign-in page also uses to say where the user goes back
 * to; the browser's title adds the app's ("Systems · VITALS"). A screen whose data names a query parameter
 * (`titleQuery`, the Search page's `q`) puts what it holds first: "payroll · Search · VITALS".
 */
@Injectable({ providedIn: 'root' })
export class VitalsTitleStrategy extends TitleStrategy {
  private readonly title = inject(Title);

  override updateTitle(snapshot: RouterStateSnapshot): void {
    const screen = this.buildTitle(snapshot);
    let route = snapshot.root;
    while (route.firstChild) {
      route = route.firstChild;
    }

    const key = route.data['titleQuery'] as string | undefined;
    const query = key ? (route.queryParamMap.get(key) ?? '').trim().replace(/\s+/g, ' ').slice(0, 60) : '';
    this.title.setTitle([query, screen, 'VITALS'].filter((part) => part).join(' · '));
  }
}
