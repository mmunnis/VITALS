import { DOCUMENT } from '@angular/common';
import { HttpErrorResponse } from '@angular/common/http';
import { ChangeDetectionStrategy, Component, DestroyRef, ElementRef, Injector, afterNextRender, computed, inject, signal, viewChild } from '@angular/core';
import { AuthService } from '../auth/auth.service';
import { fileSize } from '../fields/types/attachment';
import type { Change } from '../records/edit/edit-model';
import { LeaveDialog } from '../records/edit/leave-dialog';
import { CLOCK, formatDay } from '../shared/dates';
import { Icon } from '../shared/icon';
import { OrganizationService } from '../shared/organization.service';
import { actionFailure, loadFailure, validationErrors } from '../shared/problems';
import { ToastService } from '../shared/toast.service';
import { UnsavedChanges, type UnsavedWork } from '../shared/unsaved-changes';
import {
  DEFAULT_THEME,
  type ExportTheme,
  ExportThemes,
  MAX_LOGO_BYTES,
  MIN_CONTRAST,
  type Paper,
  THEME_FONTS,
  contrastWithWhite,
  isColour,
  ratioText,
} from './export-theme.service';

type Font = (typeof THEME_FONTS)[number];

/** The logo in the form: the saved one (served by the API) or one just uploaded (shown from the file itself). */
interface FormLogo {
  readonly id: string;
  readonly name: string;
  readonly src: string;
}

/** What the form holds; compared with the saved theme to know whether anything changed. */
interface ThemeForm {
  readonly organizationName: string;
  readonly logo: FormLogo | null;
  readonly accent: string;
  readonly headingFont: Font;
  readonly bodyFont: Font;
  readonly footerLine: string;
  readonly paper: Paper;
}

const STACKS: Record<Font, string> = {
  'Barlow Condensed': '"Barlow Condensed", "Arial Narrow", sans-serif',
  'Public Sans': '"Public Sans", system-ui, sans-serif',
};

/** The sample's suggested accents, each readable under white text. */
export const PRESETS = [
  { hex: '#111B27', name: 'Plate ink' },
  { hex: '#1D4E89', name: 'Link blue' },
  { hex: '#1F7A5A', name: 'Signal green' },
] as const;

const DEFAULT_FORM: ThemeForm = {
  organizationName: '',
  logo: null,
  accent: DEFAULT_THEME.accent,
  headingFont: DEFAULT_THEME.headingFont,
  bodyFont: DEFAULT_THEME.bodyFont,
  footerLine: '',
  paper: DEFAULT_THEME.paper,
};

function asFont(font: string): Font {
  return (THEME_FONTS as readonly string[]).includes(font) ? (font as Font) : DEFAULT_THEME.headingFont;
}

/** Each part of the form, as the leave dialog lists it when it has changed. */
const PARTS: readonly (Change & { readonly part: keyof ThemeForm })[] = [
  { part: 'organizationName', key: 'organizationName', section: 'Organization', label: 'Organization name' },
  { part: 'logo', key: 'logo', section: 'Organization', label: 'Logo' },
  { part: 'accent', key: 'accent', section: 'Accent colour', label: 'Accent' },
  { part: 'headingFont', key: 'headingFont', section: 'Fonts', label: 'Headings and labels' },
  { part: 'bodyFont', key: 'bodyFont', section: 'Fonts', label: 'Body text' },
  { part: 'footerLine', key: 'footerLine', section: 'Footer', label: 'Footer line' },
  { part: 'paper', key: 'paper', section: 'Paper', label: 'Page size' },
];

/** "riverton-county-logo.png · PNG · 18 KB". */
function logoName(fileName: string, contentType: string, bytes: number): string {
  return `${fileName} · ${contentType === 'image/png' ? 'PNG' : 'JPEG'} · ${fileSize(bytes)}`;
}

/**
 * The Export theme page (sub-project 3 spec 3c; the approved sample export-theme.html), for Administrators: the
 * organization and logo, the accent with its contrast checked as you type, the heading and body fonts VITALS ships,
 * the footer line and the paper, with a live preview of an export's first page drawn with the export's own stylesheet
 * (`src/Vitals.Export/Html/export.css`, built as the export-preview stylesheet and linked when the page first opens).
 * A logo is uploaded when it is chosen and used once the theme is saved. Saving sends the whole theme with the version
 * it was read at. Unsaved changes are protected as an edit page's are (spec 2): leaving the page or signing out asks
 * first ("Leave without saving?"), and closing the tab lets the browser ask.
 */
@Component({
  selector: 'app-export-theme-page',
  imports: [Icon, LeaveDialog],
  changeDetection: ChangeDetectionStrategy.OnPush,
  host: { '(window:beforeunload)': 'beforeUnload($event)' },
  template: `
    <section class="screen" aria-labelledby="page-title">
      <div class="page-head">
        <div>
          <p class="eyebrow">Administration <span class="adminbadge"><app-icon name="lock" size="xs" />Administrators only</span></p>
          <h1 class="page-title" id="page-title" tabindex="-1" data-focus>Export theme</h1>
          <p class="page-sub">How exported files look to the people who read them. It applies to every export made after you save.</p>
        </div>
        <p class="applies">
          <span>Applies to</span><span class="ftype ftype--img">html</span><span class="ftype ftype--img">pdf</span><span class="ftype ftype--img">docx</span>
          <span>· not</span><span class="ftype ftype--off">md</span><span class="ftype ftype--off">json</span>
        </p>
      </div>

      <div class="notices">
        @if (loadError(); as error) {
          <section class="notice notice--sm notice--err" aria-labelledby="tn-read">
            <div class="notice__k"><app-icon name="alert" /><span class="notice__small">Not read</span></div>
            <div class="notice__txt">
              <h2 id="tn-read" tabindex="-1">The export theme couldn’t be read.</h2>
              <p>{{ error }}</p>
            </div>
            <div class="notice__act"><button class="btn btn--sm" type="button" (click)="load()"><app-icon name="retry" size="xs" />Try again</button></div>
          </section>
        }
        @if (savedNote()) {
          <section class="notice notice--sm notice--go" aria-labelledby="tn-saved">
            <div class="notice__k"><app-icon name="check" /><span class="notice__small">Saved</span></div>
            <div class="notice__txt">
              <h2 id="tn-saved" tabindex="-1">Export theme saved.</h2>
              <p>Exports made from now on use it. Files people already downloaded keep the look they were made with.</p>
            </div>
          </section>
        }
        @if (saveError(); as error) {
          <section class="notice notice--sm notice--err" aria-labelledby="tn-unsaved">
            <div class="notice__k"><app-icon name="alert" /><span class="notice__small">Not saved</span></div>
            <div class="notice__txt">
              <h2 id="tn-unsaved" tabindex="-1">The theme wasn’t saved.</h2>
              <p>{{ error }}</p>
            </div>
            @if (stale()) {
              <div class="notice__act"><button class="btn btn--sm" type="button" (click)="load()"><app-icon name="retry" size="xs" />Load the saved theme</button></div>
            }
          </section>
        }
      </div>

      @if (loaded()) {
        <div class="tpage">
          <form class="tform" novalidate (submit)="save($event)">
            <section class="fset" aria-labelledby="t1">
              <div class="fset__head"><span class="rsec__no">01</span><h2 class="rsec__title" id="t1">Organization</h2></div>
              <div class="fset__body">
                <div class="field">
                  <label class="flabel" for="org">Organization name<span class="counter" aria-hidden="true">{{ form().organizationName.length }} / 80</span></label>
                  <input class="input" id="org" maxlength="80" autocomplete="organization" [value]="form().organizationName" [placeholder]="settingsName() ?? ''" (input)="set('organizationName', value($event))" aria-describedby="org-help org-err" [attr.aria-invalid]="errors()['organizationName'] ? 'true' : null">
                  <p class="help" id="org-help">In the header of every page, beside the logo. Left empty, exports use the organization’s name from Settings.</p>
                  @if (errors()['organizationName']; as message) {
                    <p class="ferror" id="org-err"><app-icon name="alert" size="xs" /><span>{{ message }}</span></p>
                  }
                </div>
                <fieldset class="field">
                  <legend class="flabel">Logo <small>Optional</small></legend>
                  <div class="logo">
                    @if (form().logo; as logo) {
                      <div class="logo__slot doc"><img [src]="logo.src" alt="Current logo"></div>
                    } @else {
                      <div class="logo__slot doc is-empty">No logo</div>
                    }
                    <div class="logo__side">
                      @if (form().logo; as logo) {
                        <span class="logo__name">{{ logo.name }}</span>
                      }
                      <div class="actions">
                        <button class="btn btn--sm" type="button" #logoButton [disabled]="uploading()" (click)="logoInput.click()" aria-describedby="logo-help logo-err">
                          <app-icon name="upload" size="xs" />{{ uploading() ? 'Uploading…' : form().logo ? 'Replace logo' : 'Upload logo' }}
                        </button>
                        <input class="sr-only" type="file" #logoInput accept="image/png,image/jpeg" tabindex="-1" aria-hidden="true" (change)="chooseLogo($event)">
                        @if (form().logo) {
                          <button class="btn btn--sm btn--quiet" type="button" (click)="removeLogo()">Remove</button>
                        }
                      </div>
                    </div>
                  </div>
                  <p class="help" id="logo-help">PNG or JPEG, up to 1 MB. Printed about 7 mm high; a wide logo on a white or clear background works best.</p>
                  @if (logoError(); as error) {
                    <p class="ferror" id="logo-err"><app-icon name="alert" size="xs" /><span>{{ error.message }}<span class="ferror__fix">{{ error.fix }}</span></span></p>
                  }
                </fieldset>
              </div>
            </section>

            <section class="fset" aria-labelledby="t2">
              <div class="fset__head"><span class="rsec__no">02</span><h2 class="rsec__title" id="t2">Accent colour</h2></div>
              <div class="fset__body">
                <div class="field">
                  <label class="flabel" for="hex">Accent</label>
                  <div class="accent">
                    <span class="accent__pick"><input type="color" [value]="swatch()" (input)="pickAccent(value($event).toUpperCase())" aria-label="Pick the accent colour"></span>
                    <input class="input" id="hex" #hex maxlength="7" spellcheck="false" autocomplete="off" [value]="form().accent" (input)="typeAccent(value($event))" aria-describedby="hex-help contrast-txt hex-err" [attr.aria-invalid]="hexError() ? 'true' : null">
                    <div class="presets" role="group" aria-label="Suggested colours">
                      <span class="presets__k">Try</span>
                      @for (preset of presets; track preset.hex) {
                        <button class="preset" type="button" [attr.aria-pressed]="preset.hex === form().accent.toUpperCase()" (click)="pickAccent(preset.hex)"><i aria-hidden="true" [style.background]="preset.hex"></i>{{ preset.name }}</button>
                      }
                    </div>
                  </div>
                  <p class="help" id="hex-help">Fills the class letter, the section numbers and the KB plates, always with white text on it. Amber and red keep their meaning for expiry dates and don’t change.</p>
                </div>
                <div class="cstrip" [class.is-pass]="readable()" [class.is-fail]="!readable()">
                  <div class="cstrip__sample doc" aria-hidden="true" [style.--d-accent]="previewAccent()"><b>A</b><span>Class · 01 Overview</span></div>
                  <div class="cstrip__txt" id="contrast-txt" role="status">
                    @if (!colour()) {
                      <strong>Not a colour yet</strong><span>Type six hex digits after #, for example #1D4E89.</span>
                    } @else if (readable()) {
                      <strong>Readable</strong><span>White text on {{ accentText() }} is easy to read, in print and on screen. It needs 4.5:1 or more.</span>
                    } @else {
                      <strong>Too light for white text</strong><span>White on {{ accentText() }} is {{ ratio() }}. It needs 4.5:1 or more; pick a darker colour.</span>
                    }
                  </div>
                  <div class="cstrip__ratio"><b>{{ colour() ? ratio() : '—' }}</b><span>{{ readable() ? 'Passes' : 'Too light' }}</span></div>
                </div>
                @if (hexError(); as error) {
                  <p class="ferror" id="hex-err"><app-icon name="alert" size="xs" /><span>{{ error }}<span class="ferror__fix">Pick a colour with 4.5:1 or more, such as Plate ink or Link blue.</span></span></p>
                }
              </div>
            </section>

            <section class="fset" aria-labelledby="t3">
              <div class="fset__head">
                <span class="rsec__no">03</span><h2 class="rsec__title" id="t3">Fonts</h2>
                <span class="fset__desc">Chosen from the fonts VITALS ships, so a PDF looks the same on every computer. Host names, IPs and code always use Martian Mono.</span>
              </div>
              <div class="fset__body">
                <fieldset class="specpick">
                  <legend class="flabel">Headings and labels</legend>
                  @for (font of fonts; track font) {
                    <label class="spec">
                      <input type="radio" name="fhead" [value]="font" [checked]="form().headingFont === font" (change)="set('headingFont', font)">
                      <span class="spec__aa spec__aa--head" [style.font-family]="stack(font)">Harbor HR</span>
                      <span class="spec__cap"><span>{{ font }}@if (font === 'Barlow Condensed') { {{ ' ' }}<small>· default</small> }</span><span class="spec__lamp" aria-hidden="true"></span></span>
                    </label>
                  }
                </fieldset>
                <fieldset class="specpick">
                  <legend class="flabel">Body text</legend>
                  @for (font of bodyFonts; track font) {
                    <label class="spec">
                      <input type="radio" name="fbody" [value]="font" [checked]="form().bodyFont === font" (change)="set('bodyFont', font)">
                      <span class="spec__aa spec__aa--body" [style.font-family]="stack(font)">Re-apply rule RIV-HR-SFTP, then re-run the export from the job console.</span>
                      <span class="spec__cap"><span>{{ font }}@if (font === 'Public Sans') { {{ ' ' }}<small>· default</small> }</span><span class="spec__lamp" aria-hidden="true"></span></span>
                    </label>
                  }
                </fieldset>
              </div>
            </section>

            <section class="fset" aria-labelledby="t4">
              <div class="fset__head"><span class="rsec__no">04</span><h2 class="rsec__title" id="t4">Footer</h2></div>
              <div class="fset__body">
                <div class="field">
                  <label class="flabel" for="foot">Footer line <small>Optional</small><span class="counter" aria-hidden="true">{{ form().footerLine.length }} / 120</span></label>
                  <input class="input" id="foot" maxlength="120" placeholder="For example: Riverton County IT · Internal use" [value]="form().footerLine" (input)="set('footerLine', value($event))" aria-describedby="foot-help foot-err" [attr.aria-invalid]="errors()['footerLine'] ? 'true' : null">
                  <p class="help" id="foot-help">At the foot of every page, after the export date. Say who may read the file.</p>
                  @if (errors()['footerLine']; as message) {
                    <p class="ferror" id="foot-err"><app-icon name="alert" size="xs" /><span>{{ message }}</span></p>
                  }
                </div>
              </div>
            </section>

            <section class="fset" aria-labelledby="t5">
              <div class="fset__head">
                <span class="rsec__no">05</span><h2 class="rsec__title" id="t5">Paper</h2>
                <span class="fset__desc">The page size of PDF and Word files, and of an HTML file when it is printed.</span>
              </div>
              <div class="fset__body">
                <fieldset class="specpick">
                  <legend class="flabel">Page size</legend>
                  @for (paper of papers; track paper.value) {
                    <label class="spec">
                      <input type="radio" name="paper" [value]="paper.value" [checked]="form().paper === paper.value" (change)="set('paper', paper.value)">
                      <span class="spec__aa spec__aa--paper">{{ paper.size }}</span>
                      <span class="spec__cap"><span>{{ paper.label }}@if (paper.value === 'letter') { {{ ' ' }}<small>· default</small> }</span><span class="spec__lamp" aria-hidden="true"></span></span>
                    </label>
                  }
                </fieldset>
              </div>
            </section>

            <div class="savebar">
              <div class="savebar__status" role="status">
                @if (dirty()) {
                  <span class="dirty">Unsaved changes</span>
                } @else {
                  <span class="clean">No unsaved changes</span>
                }
              </div>
              <div class="actions tsave">
                <button class="btn" type="button" [disabled]="isDefault() || saving()" (click)="reset()"><app-icon name="retry" />Reset to default</button>
                <button class="btn btn--primary" type="submit" [attr.aria-disabled]="saving() || uploading() ? 'true' : null">
                  @if (saving()) {
                    <span class="spin" aria-hidden="true"><i></i><i></i><i></i></span>Saving…
                  } @else {
                    <app-icon name="check" />Save theme
                  }
                </button>
              </div>
            </div>
          </form>

          <aside class="tprev" aria-labelledby="pv-h">
            <div class="proof">
              <div class="proof__strip"><h2 id="pv-h">Preview</h2><span class="proof__live" [class.is-dirty]="dirty()">{{ dirty() ? 'Your changes, not saved' : 'Saved theme' }}</span></div>
              <div
                class="proof__desk doc"
                role="img"
                aria-label="Sample export page: Harbor HR, page 1, with this theme"
                [style.--d-accent]="previewAccent()"
                [style.--d-f-head]="stack(form().headingFont)"
                [style.--d-f-body]="stack(form().bodyFont)"
                [style.--d-paper-w]="form().paper === 'a4' ? 'var(--d-paper-a4)' : 'var(--d-paper-letter)'"
              >
                <div class="d-desk">
                  <div class="d-sheet">
                    <header class="d-run">
                      <span class="d-org">
                        @if (form().logo; as logo) {
                          <img [src]="logo.src" alt="">
                        }
                        <span class="d-org__name">{{ organization() }}</span>
                      </span>
                      <span>System record · Exported {{ today() }}</span>
                    </header>
                    <section class="d-plate">
                      <div class="d-plate__strip"><span>VITALS · System record</span><span>Vended System template v1</span><span>Exported {{ today() }}</span></div>
                      <div class="d-plate__body">
                        <div class="d-class"><span class="d-class__k">Class</span><span class="d-class__v">A</span><span class="d-class__f">90-day review</span></div>
                        <div class="d-plate__main">
                          <div class="d-plate__title"><h3 class="d-title">Harbor HR</h3><p class="d-plate__desc">Cloud HR and payroll platform used by all 1,900 county employees for time entry, pay, and benefits.</p></div>
                          <dl class="d-cells">
                            <div class="d-cell"><dt class="d-label">ServiceNow CI</dt><dd><span class="d-mono">CI0004127</span><small>Harbor HR Production</small></dd></div>
                            <div class="d-cell"><dt class="d-label">Type</dt><dd>Vended</dd></div>
                            <div class="d-cell"><dt class="d-label">Owner</dt><dd>Dana Whitfield<small>System owner · x4412</small></dd></div>
                          </dl>
                        </div>
                      </div>
                    </section>
                    <section class="d-sec">
                      <h3 class="d-h2"><span class="d-no">03</span>Support contacts</h3>
                      <table class="d-table">
                        <thead><tr><th>Name</th><th>Role</th><th>Phone</th></tr></thead>
                        <tbody>
                          <tr><td><strong>Dana Whitfield</strong></td><td>System owner</td><td><span class="d-mono">x4412</span></td></tr>
                          <tr><td><strong>HRIS Team</strong></td><td>Primary support (team)</td><td><span class="d-mono">x4400</span></td></tr>
                          <tr><td><strong>Northwind Support Desk</strong></td><td>Vendor support</td><td><span class="d-mono">1-800-555-0142</span></td></tr>
                        </tbody>
                      </table>
                    </section>
                    <section class="d-sec">
                      <h3 class="d-h2"><span class="d-no">09</span>Common problems and solutions</h3>
                      <article class="d-kb">
                        <span class="d-kbplate"><span>KB</span><span>0031</span></span>
                        <div>
                          <h4 class="d-kb__title">Payroll export fails with SFTP timeout</h4>
                          <p class="d-kb__meta"><span class="d-chip">Payroll export feed</span><span>Sep 12, 2026 · Marcus Lee</span></p>
                          <dl class="d-kb__body">
                            <dt class="d-label">Solution</dt>
                            <dd>Re-apply rule RIV-HR-SFTP, then run <code>Test-NetConnection sftp.northwind.example -Port 22</code> and re-run the export from the job console.</dd>
                          </dl>
                        </div>
                      </article>
                    </section>
                    <footer class="d-pagefoot"><span>{{ footer() }}</span><b>Page 1 of 8</b></footer>
                  </div>
                </div>
              </div>
              <p class="proof__foot"><app-icon name="info" /><span>Harbor HR’s first page, as a PDF prints it. Files already downloaded keep the theme they were made with.</span></p>
            </div>
          </aside>
        </div>
      }
      <app-leave-dialog name="the export theme" [changes]="changes()" />
    </section>
  `,
})
export class ExportThemePage implements UnsavedWork {
  private readonly themes = inject(ExportThemes);
  private readonly toasts = inject(ToastService);
  private readonly auth = inject(AuthService);
  private readonly now = inject(CLOCK);
  private readonly injector = inject(Injector);
  private readonly host = inject<ElementRef<HTMLElement>>(ElementRef);
  private readonly hex = viewChild<ElementRef<HTMLInputElement>>('hex');
  private readonly logoButton = viewChild<ElementRef<HTMLButtonElement>>('logoButton');
  private readonly leaveDialog = viewChild(LeaveDialog);

  protected readonly fonts = THEME_FONTS;
  protected readonly bodyFonts = [...THEME_FONTS].reverse() as Font[];
  protected readonly presets = PRESETS;
  protected readonly papers = [
    { value: 'letter' as Paper, label: 'Letter', size: '8.5 × 11 in' },
    { value: 'a4' as Paper, label: 'A4', size: '210 × 297 mm' },
  ];

  /** The theme as saved (or read), with its version: what "unsaved changes" compares with. */
  private readonly saved = signal<ExportTheme | null>(null);
  private readonly savedForm = signal<ThemeForm>(DEFAULT_FORM);

  protected readonly form = signal<ThemeForm>(DEFAULT_FORM);
  protected readonly loaded = computed(() => this.saved() !== null);
  protected readonly loadError = signal<string | null>(null);
  protected readonly saving = signal(false);
  protected readonly uploading = signal(false);
  protected readonly savedNote = signal(false);
  protected readonly saveError = signal<string | null>(null);
  protected readonly stale = signal(false);
  protected readonly hexError = signal<string | null>(null);
  protected readonly logoError = signal<{ message: string; fix: string } | null>(null);
  protected readonly errors = signal<Readonly<Record<string, string>>>({});

  protected readonly colour = computed(() => isColour(this.form().accent));
  protected readonly ratioValue = computed(() => (this.colour() ? contrastWithWhite(this.form().accent) : 0));
  protected readonly ratio = computed(() => ratioText(this.ratioValue()));
  protected readonly readable = computed(() => this.colour() && this.ratioValue() >= MIN_CONTRAST);
  protected readonly accentText = computed(() => this.form().accent.toUpperCase());

  /** While a hex is half typed, the preview keeps the saved accent. */
  protected readonly previewAccent = computed(() => (this.colour() ? this.form().accent.toUpperCase() : this.savedForm().accent.toUpperCase()));
  protected readonly swatch = computed(() => this.previewAccent().toLowerCase());

  protected readonly dirty = computed(() => !same(this.form(), this.savedForm()));

  /** What differs from the saved theme, for the leave dialog. */
  protected readonly changes = computed<readonly Change[]>(() => {
    const form = this.form();
    const savedForm = this.savedForm();
    return PARTS.filter(({ part }) => !same({ ...savedForm, [part]: form[part] }, savedForm));
  });
  protected readonly isDefault = computed(() => same(this.form(), DEFAULT_FORM));
  /** The organization's name in Settings, which exports use when the theme has none of its own. */
  protected readonly settingsName = inject(OrganizationService).name;
  protected readonly organization = computed(() => this.form().organizationName.trim() || this.settingsName() || 'VITALS');
  protected readonly today = computed(() => formatDay(this.now().toISOString().slice(0, 10)));
  protected readonly footer = computed(() => {
    const line = this.form().footerLine.trim();
    return `Exported ${this.today()} by ${this.auth.user()?.displayName ?? 'you'}${line ? ` · ${line}` : ''}`;
  });

  constructor() {
    linkPreviewStyles(inject(DOCUMENT));
    inject(DestroyRef).onDestroy(inject(UnsavedChanges).register(this));
    void this.load();
  }

  /** Changes not saved, or a logo still uploading. */
  hasUnsavedChanges(): boolean {
    return this.dirty() || this.uploading();
  }

  /** Asks before the page goes ("Leave without saving?"); true to leave. */
  confirmLeave(): Promise<boolean> {
    return this.leaveDialog()?.ask('leave') ?? Promise.resolve(!this.hasUnsavedChanges());
  }

  /** Closing or reloading the tab with unsaved changes: the browser asks with its own words. */
  protected beforeUnload(event: BeforeUnloadEvent): void {
    if (this.hasUnsavedChanges()) {
      event.preventDefault();
      event.returnValue = '';
    }
  }

  async load(): Promise<void> {
    this.loadError.set(null);
    this.saveError.set(null);
    this.stale.set(false);
    try {
      this.adopt(await this.themes.load());
    } catch (error) {
      this.loadError.set(loadFailure(error));
      this.focusNotice();
    }
  }

  protected value(event: Event): string {
    return (event.target as HTMLInputElement).value;
  }

  protected stack(font: string): string {
    return STACKS[asFont(font)];
  }

  protected set<K extends keyof ThemeForm>(key: K, value: ThemeForm[K]): void {
    this.form.update((form) => ({ ...form, [key]: value }));
    this.errors.update((errors) => ({ ...errors, [key]: '' }));
    this.savedNote.set(false);
  }

  /** The hex as typed: a leading # is added when it is missing. */
  protected typeAccent(text: string): void {
    const value = text.trim();
    this.set('accent', value && !value.startsWith('#') ? `#${value}` : value);
    this.hexError.set(null);
  }

  protected pickAccent(hex: string): void {
    this.set('accent', hex);
    this.hexError.set(null);
    const input = this.hex()?.nativeElement;
    if (input) {
      input.value = hex;
    }
  }

  /**
   * A chosen logo is checked here first (PNG or JPEG, up to 1 MB; the API checks again, and its pixel size), then
   * uploaded, and shown from the file itself until the theme is saved.
   */
  protected async chooseLogo(event: Event): Promise<void> {
    const input = event.target as HTMLInputElement;
    const file = input.files?.[0];
    input.value = '';
    if (!file) {
      return;
    }

    this.logoError.set(null);
    const svg = /svg/.test(file.type) || /\.svgz?$/i.test(file.name);
    if (!/^image\/(png|jpeg)$/.test(file.type) || svg) {
      this.logoError.set(
        svg
          ? { message: `${file.name} is an SVG, and exports never embed SVG.`, fix: 'Save it as a PNG (about 600 px wide) and upload that.' }
          : { message: `${file.name} isn’t a PNG or JPEG.`, fix: 'Save it as PNG or JPEG and upload that.' },
      );
      return;
    }

    if (file.size > MAX_LOGO_BYTES) {
      this.logoError.set({ message: `${file.name} is ${(file.size / 1048576).toFixed(1)} MB; a logo can be up to 1 MB.`, fix: 'Save a smaller copy, about 600 px wide, and upload that.' });
      return;
    }

    this.uploading.set(true);
    try {
      const [logo, src] = await Promise.all([this.themes.uploadLogo(file), dataUrl(file)]);
      this.set('logo', { id: logo.id, name: logoName(logo.fileName, logo.contentType, logo.sizeBytes), src });
      this.toasts.show('Logo uploaded. Save the theme to use it.');
    } catch (error) {
      const message = validationErrors(error)?.['file']?.[0] ?? actionFailure(error, 'change the export theme');
      this.logoError.set({ message, fix: '' });
    } finally {
      this.uploading.set(false);
    }
  }

  protected removeLogo(): void {
    this.set('logo', null);
    this.logoError.set(null);
    afterNextRender(() => this.logoButton()?.nativeElement.focus(), { injector: this.injector });
  }

  protected reset(): void {
    this.form.set(DEFAULT_FORM);
    this.errors.set({});
    this.hexError.set(null);
    this.logoError.set(null);
    this.savedNote.set(false);
    this.toasts.show('Default theme in the form. Save to use it.');
  }

  protected async save(event: Event): Promise<void> {
    event.preventDefault();
    const saved = this.saved();
    // While a logo uploads, saving waits for it: the theme would be saved with the logo it had.
    if (this.saving() || this.uploading() || !saved) {
      return;
    }

    const form = this.form();
    this.savedNote.set(false);
    this.saveError.set(null);
    if (!this.readable()) {
      this.hexError.set(`The theme wasn’t saved: white text on this accent is ${this.colour() ? this.ratio() : 'not a colour'}.`);
      this.hex()?.nativeElement.focus();
      return;
    }

    this.saving.set(true);
    try {
      const theme = await this.themes.save({
        organizationName: form.organizationName.trim() || null,
        logoId: form.logo?.id ?? null,
        accent: form.accent.toUpperCase(),
        headingFont: form.headingFont,
        bodyFont: form.bodyFont,
        footerLine: form.footerLine.trim() || null,
        paper: form.paper,
        expectedVersion: saved.version,
      });
      this.adopt(theme, form.logo);
      this.savedNote.set(true);
      this.focusNotice();
    } catch (error) {
      this.refused(error);
    } finally {
      this.saving.set(false);
    }
  }

  /** The API refused the save: its reasons go to their fields, anything else to the notice. */
  private refused(error: unknown): void {
    const errors = validationErrors(error);
    if (errors) {
      const first = (key: string) => errors[key]?.[0] ?? '';
      this.errors.set({ organizationName: first('organizationName'), footerLine: first('footerLine') });
      if (first('accent')) {
        this.hexError.set(first('accent'));
      }

      if (first('logoId')) {
        this.logoError.set({ message: first('logoId'), fix: '' });
      }

      this.saveError.set(Object.values(errors).flat().join(' '));
    } else {
      this.stale.set(error instanceof HttpErrorResponse && error.status === 409);
      this.saveError.set(actionFailure(error, 'change the export theme'));
    }

    this.focusNotice();
  }

  /** The theme read or saved: the form shows it, and nothing is unsaved. A logo just saved keeps its picture. */
  private adopt(theme: ExportTheme, logo: FormLogo | null = null): void {
    const form: ThemeForm = {
      organizationName: theme.organizationName ?? '',
      logo: theme.logo ? { id: theme.logo.id, name: logoName(theme.logo.fileName, theme.logo.contentType, theme.logo.sizeBytes), src: logo?.id === theme.logo.id ? logo.src : this.themes.logoUrl(theme.logo) } : null,
      accent: theme.accent,
      headingFont: asFont(theme.headingFont),
      bodyFont: asFont(theme.bodyFont),
      footerLine: theme.footerLine ?? '',
      paper: theme.paper === 'a4' ? 'a4' : 'letter',
    };
    this.saved.set(theme);
    this.savedForm.set(form);
    this.form.set(form);
    this.errors.set({});
    this.hexError.set(null);
  }

  private focusNotice(): void {
    afterNextRender(() => this.host.nativeElement.querySelector<HTMLElement>('.notices h2')?.focus(), { injector: this.injector });
  }
}

/**
 * The export's stylesheet, scoped to .doc, for the preview: linked once, and kept for the rest of the visit. Its only
 * rules outside .doc are its print rules and the same reduced-motion rule the app's own base.css has, so it changes
 * nothing else in the app. The API sends it with no-cache, as it is not renamed by each build.
 */
export function linkPreviewStyles(document: Document): void {
  if (!document.getElementById('export-preview-css')) {
    const link = document.createElement('link');
    link.id = 'export-preview-css';
    link.rel = 'stylesheet';
    link.href = 'export-preview.css';
    document.head.append(link);
  }
}

/** Two forms say the same theme (the logo by its id). */
function same(a: ThemeForm, b: ThemeForm): boolean {
  return (
    a.organizationName.trim() === b.organizationName.trim() &&
    (a.logo?.id ?? null) === (b.logo?.id ?? null) &&
    a.accent.toUpperCase() === b.accent.toUpperCase() &&
    a.headingFont === b.headingFont &&
    a.bodyFont === b.bodyFont &&
    a.footerLine.trim() === b.footerLine.trim() &&
    a.paper === b.paper
  );
}

/** A file's content as a data: address (the app's policy allows data: images, not blob: ones). */
function dataUrl(file: File): Promise<string> {
  return new Promise((resolve, reject) => {
    const reader = new FileReader();
    reader.onload = () => resolve(String(reader.result));
    reader.onerror = () => reject(reader.error);
    reader.readAsDataURL(file);
  });
}
