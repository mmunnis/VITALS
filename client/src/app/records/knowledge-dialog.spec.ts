import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { Component, signal, viewChild } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import type { Editor } from '@tiptap/core';
import type { KnowledgeEntry } from '../api/types';
import { provideFieldTypes } from '../fields/field-types';
import { UnsavedChanges } from '../shared/unsaved-changes';
import { supportDialogs, words } from '../testing';
import { KnowledgeDialog, tagsOf } from './knowledge-dialog';
import { FEED_ID, HARBOR_ID, entry, harbor } from './testing';

/** Writes into the drawer's rich-text part (Tiptap keeps its editor on the editable area). */
function write(drawer: HTMLElement, index: number, html: string): void {
  (drawer.querySelectorAll('.ProseMirror')[index] as unknown as { editor: Editor }).editor.commands.setContent(html, { emitUpdate: true });
}

@Component({
  selector: 'app-host',
  imports: [KnowledgeDialog],
  template: `<app-knowledge-dialog [record]="record" (saved)="saved.set($event)" />`,
})
class Host {
  readonly record = harbor();
  readonly saved = signal<KnowledgeEntry | null>(null);
  readonly dialog = viewChild.required(KnowledgeDialog);
}

describe('the knowledge drawer', () => {
  let http: HttpTestingController;

  beforeEach(() => {
    supportDialogs();
    TestBed.configureTestingModule({ providers: [provideHttpClient(), provideHttpClientTesting(), provideFieldTypes()] });
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => http.verify());

  async function open(edit?: KnowledgeEntry) {
    const fixture = TestBed.createComponent(Host);
    await fixture.whenStable();
    if (edit) {
      fixture.componentInstance.dialog().edit(edit);
    } else {
      fixture.componentInstance.dialog().open();
    }

    await fixture.whenStable();
    const drawer = (fixture.nativeElement as HTMLElement).querySelector<HTMLDialogElement>('dialog.drawer')!;
    await vi.waitFor(() => expect(drawer.querySelectorAll('.rtx__area')).toHaveLength(3));
    return { fixture, drawer };
  }

  function type(input: HTMLInputElement, text: string): void {
    input.value = text;
    input.dispatchEvent(new Event('input'));
  }

  it('asks for a title, the place, symptoms, cause, solution and tags, with only title and solution required', async () => {
    const { drawer } = await open();

    expect(words(drawer.querySelector('h2'))).toBe('Add knowledge entry');
    expect(words(drawer.querySelector('#kb-lede'))).toBe('Harbor HR · Only Title and Solution are required. You can fill in the rest later.');
    expect([...drawer.querySelectorAll('#kb-c option')].map((o) => o.textContent?.trim())).toEqual(['Whole system', 'Payroll export feed']);
    expect([...drawer.querySelectorAll('.flabel')].map((l) => words(l))).toEqual(['Title * (required)', 'Component', 'Symptoms', 'Cause', 'Solution * (required)', 'Tags Optional']);
    expect(document.activeElement?.id).toBe('kb-t');
  });

  it('says what is missing, and sends nothing', async () => {
    const { fixture, drawer } = await open();

    drawer.querySelector<HTMLButtonElement>('[type="submit"]')!.click();
    await fixture.whenStable();

    expect([...drawer.querySelectorAll('.ferror')].map((p) => words(p))).toEqual(['Enter a title.', 'Enter a solution.']);
    http.expectNone({ method: 'POST' });
  });

  it('files a new entry on the component chosen, with its tags', async () => {
    const { fixture, drawer } = await open();
    type(drawer.querySelector<HTMLInputElement>('#kb-t')!, '  Bank rejects the payroll file ');
    const place = drawer.querySelector<HTMLSelectElement>('#kb-c')!;
    place.value = FEED_ID;
    place.dispatchEvent(new Event('input'));
    type(drawer.querySelector<HTMLInputElement>('#kb-tags')!, 'sftp, bank, SFTP, ');
    write(drawer, 2, '<p>Re-send the file.</p>');
    await fixture.whenStable();

    drawer.querySelector<HTMLButtonElement>('[type="submit"]')!.click();
    const post = http.expectOne({ method: 'POST', url: `/api/v1/records/${FEED_ID}/knowledge-entries` });
    expect(post.request.body).toEqual({ title: 'Bank rejects the payroll file', symptoms: null, cause: null, solution: '<p>Re-send the file.</p>', tags: ['sftp', 'bank'] });
    const added = entry(46, 'Bank rejects the payroll file', FEED_ID, 'Payroll export feed');
    post.flush(added);
    await fixture.whenStable();

    expect(fixture.componentInstance.saved()).toEqual(added);
    expect(drawer.hasAttribute('open')).toBe(false);
  });

  it('edits an entry with the stamp it read, and says when someone else saved it first', async () => {
    const kb = entry(27, 'Users stuck in a “Session expired” loop', HARBOR_ID, 'Harbor HR', { tags: ['saml'] });
    const { fixture, drawer } = await open(kb);

    expect(words(drawer.querySelector('h2'))).toBe('Edit KB-0027');
    expect(drawer.querySelector('#kb-c')).toBeNull();
    expect(drawer.querySelector<HTMLInputElement>('#kb-tags')!.value).toBe('saml');
    type(drawer.querySelector<HTMLInputElement>('#kb-t')!, 'Users stuck in a sign-in loop');
    drawer.querySelector<HTMLButtonElement>('[type="submit"]')!.click();
    const put = http.expectOne({ method: 'PUT', url: '/api/v1/knowledge-entries/kb-id-27' });
    expect(put.request.body).toMatchObject({ title: 'Users stuck in a sign-in loop', concurrencyStamp: 'kb-stamp', tags: ['saml'] });
    put.flush({ title: 'Someone else changed this knowledge entry.', currentConcurrencyStamp: 'new' }, { status: 409, statusText: 'Conflict' });
    await fixture.whenStable();

    expect(words(drawer.querySelector('.dlg-err'))).toContain('Someone else saved this entry while you were writing.');
    expect(drawer.querySelector<HTMLInputElement>('#kb-t')!.value).toBe('Users stuck in a sign-in loop');
    drawer.querySelector<HTMLButtonElement>('.dlg-err .linkbtn')!.click();
    http.expectOne('/api/v1/knowledge-entries/kb-id-27').flush({ ...kb, title: 'Their title', concurrencyStamp: 'new' });
    await fixture.whenStable();
    await vi.waitFor(() => expect(drawer.querySelector<HTMLInputElement>('#kb-t')!.value).toBe('Their title'));
  });

  it('places the API’s problems on their fields', async () => {
    const { fixture, drawer } = await open();
    type(drawer.querySelector<HTMLInputElement>('#kb-t')!, 'A title');
    write(drawer, 2, '<p>Fixed.</p>');
    await fixture.whenStable();

    drawer.querySelector<HTMLButtonElement>('[type="submit"]')!.click();
    http.expectOne({ method: 'POST' }).flush({ title: 'Invalid', status: 400, errors: { title: ['Use at most 300 characters.'], 'tags[0]': ['Use at most 100 characters.'] } }, { status: 400, statusText: 'Bad Request' });
    await fixture.whenStable();

    expect(words(drawer.querySelector('#kb-t-err'))).toBe('Use at most 300 characters.');
    expect(words(drawer.querySelector('#kb-tags-err'))).toBe('Use at most 100 characters.');
  });

  it('asks before closing with typed text, and counts as unsaved work while open', async () => {
    const { fixture, drawer } = await open();
    type(drawer.querySelector<HTMLInputElement>('#kb-t')!, 'Half a thought');
    await fixture.whenStable();

    drawer.querySelector<HTMLButtonElement>('[aria-label="Close"]')!.click();
    await fixture.whenStable();
    expect(words(drawer.querySelector('.note'))).toBe('Discard this entry? VITALS doesn’t keep drafts, so what you typed is lost. Discard · Keep writing');
    expect(drawer.hasAttribute('open')).toBe(true);

    const leaving = TestBed.inject(UnsavedChanges).canLeave();
    [...drawer.querySelectorAll<HTMLButtonElement>('.note .linkbtn')].find((b) => b.textContent?.trim() === 'Discard')!.click();
    expect(await leaving).toBe(true);
  });

  it('reads tags typed as one line', () => {
    expect(tagsOf(' sftp,  firewall ,,SFTP, ')).toEqual(['sftp', 'firewall']);
  });
});
