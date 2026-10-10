import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, type TestRequest, provideHttpClientTesting } from '@angular/common/http/testing';
import { ChangeDetectionStrategy, Component } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { Router, provideRouter } from '@angular/router';
import { RouterTestingHarness } from '@angular/router/testing';
import type { RecordHistory as History } from '../api/types';
import { HARBOR, NOW, at, event, history, save } from '../audit/testing';
import { record } from '../records/testing';
import { CLOCK } from '../shared/dates';
import { LookupsService } from '../shared/lookups.service';
import { ToastService } from '../shared/toast.service';
import { words } from '../testing';
import { RecordHistory } from './record-history';

/** The record page's place for the History view: the routed screen, with the record. */
@Component({
  selector: 'app-history-host',
  imports: [RecordHistory],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `<app-record-history [record]="harbor" />`,
})
class HistoryHost {
  protected readonly harbor = record({ id: HARBOR, name: 'Harbor HR', classCode: 'A' });
}

describe('the History view', () => {
  let http: HttpTestingController;
  const show = vi.fn();

  beforeEach(() => {
    show.mockClear();
    TestBed.configureTestingModule({
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        provideRouter([{ path: 'systems/:id/history', component: HistoryHost }]),
        { provide: CLOCK, useValue: () => NOW },
        { provide: LookupsService, useValue: { label: (_: string, code: string) => ({ PRD: 'Production', DEV: 'Development' })[code] ?? code } },
        { provide: ToastService, useValue: { show } },
      ],
    });
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => http.verify());

  async function step(): Promise<void> {
    await new Promise((resolve) => setTimeout(resolve));
    TestBed.tick();
  }

  function request(check: (r: TestRequest['request']) => boolean = () => true): TestRequest {
    return http.expectOne((r) => r.url === `/api/v1/records/${HARBOR}/history` && check(r));
  }

  async function open(query = '', answer: History = history()) {
    const harness = await RouterTestingHarness.create();
    await harness.navigateByUrl(`/systems/${HARBOR}/history${query}`);
    await step();
    request().flush(answer);
    await step();
    return { harness, page: harness.fixture.nativeElement as HTMLElement };
  }

  const entries = (page: HTMLElement) => [...page.querySelectorAll('app-save-entry')].map((e) => words(e.querySelector('.hent__sum')));

  it('lists the record’s saves by day, newest first and the newest open, beside the kinds and their counts', async () => {
    const { page } = await open();

    expect(words(page.querySelector('.rview'))).toBe('Record History 214 Harbor HR and everything under it, newest first');
    expect(words(page.querySelector('.reg__strip'))).toBe('VITALS · History Harbor HR and everything under it 214 saves since Mar 14, 2023');
    expect(words(page.querySelector('.tlog__pos'))).toBe('Showing 3 of 214 saves');
    expect([...page.querySelectorAll('.krow')].map((k) => words(k))).toEqual([
      'A This system , 96 saves',
      'Components 4, and 1 archived , 61 saves',
      'Knowledge entries , 23 saves',
      'Attachments , 9 saves',
      'Links From it and to it , 7 saves',
      'Reviews , 11 saves',
      'Secrets Set, cleared and viewed , 5 saves',
      'Exports , 2 saves',
    ]);
    expect([...page.querySelectorAll('.tday')].map((d) => words(d))).toEqual(['Today Saturday, October 10 · 2 saves', 'Yesterday Friday, October 9 · 1 save']);
    expect(entries(page)).toEqual(['Replaced the value of svc_harbor_sftp', 'Changed Long description, Servers and 4 more', 'Exported the on-call summary as a PDF']);
    const first = page.querySelector('app-save-entry')!;
    expect(first.querySelector('.hent__sum')?.getAttribute('aria-expanded')).toBe('true');
    expect(words(first.querySelector('.hdet__head'))).toBe('Saved at 14:07:22 · Secret value');
    expect(words(page.querySelector('.reg__foot'))).toBe('Older saves go back to Mar 14, 2023. Show more');
  });

  it('opens and closes a save from its sentence', async () => {
    const { page } = await open();
    const second = page.querySelectorAll('app-save-entry')[1]!;

    second.querySelector<HTMLButtonElement>('.hent__sum')!.click();
    await step();

    expect(second.querySelector('.hent__sum')?.getAttribute('aria-expanded')).toBe('true');
    expect(words(second.querySelector('.hdet__head'))).toBe('Saved at 14:05:12 · 6 fields in one save · Labels from Vended System v3');
    expect([...second.querySelectorAll('.lf__name')].map((n) => words(n))).toEqual(['Long description', 'Servers', 'Contract number', 'License count', 'License model', 'svc_harbor_sftp · Expires']);
    expect(words(second.querySelector('.tdiff__more'))).toBe('1 server unchanged: hrapp-p01.');
    expect(second.querySelector('.rdiff__body ins')?.textContent).toBe(' in its Central US region');
    second.querySelector<HTMLButtonElement>('.hent__sum')!.click();
    await step();
    expect(second.querySelector('.hent__det')?.hasAttribute('hidden')).toBe(true);
  });

  it('keeps its filters in the address and asks for what they say', async () => {
    const { page } = await open('?kind=components,links&person=dwhitfield&from=2026-10-04&to=2026-10-10');

    const router = TestBed.inject(Router);
    expect(words(page.querySelector('.tlog__chips'))).toBe('What: Components, Links Who: Dana Whitfield When: Last 7 days Clear all');
    expect(page.querySelector('.quick [aria-pressed="true"]')?.textContent?.trim()).toBe('7 days');

    page.querySelectorAll<HTMLButtonElement>('.hgrp__k .linkbtn')[1]!.click();
    await step();
    expect(router.url).toBe(`/systems/${HARBOR}/history?kind=record&person=dwhitfield&from=2026-10-04&to=2026-10-10`);
    const asked = request((r) => r.params.getAll('kind')?.join() === 'record');
    expect([asked.request.params.get('userName'), asked.request.params.get('from'), asked.request.params.get('to'), asked.request.params.get('take')]).toEqual([
      'dwhitfield',
      new Date(2026, 9, 4).toISOString(),
      new Date(2026, 9, 11).toISOString(),
      '15',
    ]);
    asked.flush(history({ matching: 1, saves: [history().saves[0]!], next: null }));
    await step();
    expect(words(page.querySelector('.tlog__pos'))).toBe('1 save matches');

    const select = page.querySelector<HTMLSelectElement>('#h-person')!;
    select.value = 'vitals';
    select.dispatchEvent(new Event('change'));
    await step();
    const vitals = request();
    expect([vitals.request.params.get('who'), vitals.request.params.get('userName')]).toEqual(['automatic', null]);
    vitals.flush(history());
  });

  it('shows more, older saves at the end of the page', async () => {
    const { page } = await open();

    page.querySelector<HTMLButtonElement>('.reg__foot .btn')!.click();
    await step();
    request((r) => r.params.get('before') === at(10, 9, 16, 20, 5)).flush(
      history({ saves: [save(at(9, 30, 16, 45, 30), [event({ entityType: 'Component', action: 'archive', entityId: 'x', recordId: 'x', what: 'Legacy SFTP relay', kind: 'components' })])], next: null }),
    );
    await step();

    expect(entries(page).at(-1)).toBe('Archived Legacy SFTP relay');
    expect(words(page.querySelector('.reg__foot'))).toBe('That’s everything, back to Mar 14, 2023.');
    expect(words(page.querySelector('.tlog__pos'))).toBe('Showing 4 of 214 saves');
  });

  it('says when nothing matches, and clears the filters', async () => {
    const { page } = await open('?kind=exports&person=dwhitfield', history({ matching: 0, saves: [], next: null }));

    expect(words(page.querySelector('.regmsg'))).toBe(
      'Nothing matches these filters No saves in Harbor HR’s history are exports by Dana Whitfield at any time. The history is complete back to Mar 14, 2023, so the filters are the only thing hiding anything. Anyone Clear all filters',
    );
    [...page.querySelectorAll<HTMLButtonElement>('.regmsg .btn')].at(-1)!.click();
    await step();
    expect(TestBed.inject(Router).url).toBe(`/systems/${HARBOR}/history`);
    request().flush(history());
  });

  it('says a new record has nothing else yet', async () => {
    const created = save(at(10, 10, 13, 20, 8), [event({ entityType: 'System', action: 'create', kind: 'record' })]);
    const { page } = await open('', history({ total: 1, matching: 1, saves: [created], next: null, firstAt: created.at }));

    expect(words(page.querySelector('.firstonly'))).toBe('0 Nothing else has happened to Harbor HR yet. Every change from now on appears here: who made it, when, and what each field was before.');
    expect(words(page.querySelector('.reg__foot'))).toBe('That’s everything since it was created.');
  });

  it('says when it didn’t load, and tries again', async () => {
    const harness = await RouterTestingHarness.create();
    await harness.navigateByUrl(`/systems/${HARBOR}/history`);
    await step();
    request().flush({ title: 'Server error' }, { status: 500, statusText: 'Server Error' });
    await step();
    const page = harness.fixture.nativeElement as HTMLElement;

    expect(words(page.querySelector('.regmsg h3'))).toBe('The history didn’t load');
    page.querySelector<HTMLButtonElement>('.regmsg .btn')!.click();
    await step();
    request().flush(history());
    await step();
    expect(entries(page)).toHaveLength(3);
  });
});
