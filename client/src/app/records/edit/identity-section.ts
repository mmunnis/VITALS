import { ChangeDetectionStrategy, Component, ElementRef, Injector, afterNextRender, computed, inject, input, linkedSignal } from '@angular/core';
import { type FieldTree, FormField } from '@angular/forms/signals';
import type { RecordResponse } from '../../api/types';
import { FieldErrorsView, FieldMarksView, messagesOf } from '../../fields/editors/editor-base';
import { initials } from '../../fields/editors/contact';
import type { FieldMarks } from '../../fields/field-type';
import { Icon } from '../../shared/icon';
import { LookupsService } from '../../shared/lookups.service';
import { IDENTITY, type RecordDraft, SHORT_DESCRIPTION_MAX } from './edit-model';
import type { SectionStatus } from './edit-outline';

/**
 * The edit page's first section, Identity: the record's columns, as the sample has them. Name, aliases (with commas),
 * the short description with its count, the type, the class plates with their review cycles (a component's class is
 * its system's, and says so) and the owner, shown as a card until Change opens it.
 */
@Component({
  selector: 'app-identity-section',
  imports: [FieldErrorsView, FieldMarksView, FormField, Icon],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <section class="fset" [id]="'es-' + key" [attr.aria-labelledby]="'eh-' + key">
      <div class="fset__head">
        <span class="rsec__no">01</span>
        <h2 class="rsec__title" [id]="'eh-' + key" tabindex="-1">{{ title }}</h2>
        <span class="fset__end">
          @if (status().errors > 0) {
            <span class="st st--err"><app-icon name="alert" size="xs" />{{ status().errors }} {{ status().errors === 1 ? 'error' : 'errors' }}</span>
          } @else if (status().edited) {
            <span class="edited">Edited</span>
          }
        </span>
      </div>
      <div class="fset__body">
        <div class="fgrid">
          <div class="field" id="w-column-name">
            <label class="flabel" for="id-name">Name<app-field-marks [marks]="mark('name', true)" /></label>
            <input class="input" id="id-name" [formField]="draft().name" [attr.aria-invalid]="invalid('name') || null" [attr.aria-describedby]="invalid('name') ? 'id-name-err' : null" autocomplete="off" />
            <app-field-errors for="id-name-err" [errors]="errorsOf('name')" />
          </div>
          <div class="field" id="w-column-aliases">
            <label class="flabel" for="id-aliases">Aliases<app-field-marks [marks]="mark('aliases')" /></label>
            <input class="input" id="id-aliases" [formField]="draft().aliases" [attr.aria-invalid]="invalid('aliases') || null" [attr.aria-describedby]="invalid('aliases') ? 'id-aliases-help id-aliases-err' : 'id-aliases-help'" autocomplete="off" />
            <p class="help" id="id-aliases-help">Other names people use, separated by commas. The Systems list finds a system by any of them.</p>
            <app-field-errors for="id-aliases-err" [errors]="errorsOf('aliases')" />
          </div>
          <div class="field span-2" id="w-column-shortDescription">
            <label class="flabel" for="id-short">
              Short description<app-field-marks [marks]="mark('shortDescription')" />
              <span class="counter" [class.is-over]="shortLength() > shortMax" id="id-short-count">{{ shortLength() }} / {{ shortMax }}</span>
            </label>
            <input class="input" id="id-short" [formField]="draft().shortDescription" [attr.aria-invalid]="invalid('shortDescription') || null" [attr.aria-describedby]="'id-short-help id-short-count' + (invalid('shortDescription') ? ' id-short-err' : '')" autocomplete="off" />
            <p class="help" id="id-short-help">One sentence. Shown in the Systems list and in search.</p>
            <app-field-errors for="id-short-err" [errors]="errorsOf('shortDescription')" />
          </div>
          <fieldset class="field" id="w-column-typeCode" [attr.aria-describedby]="invalid('typeCode') ? 'id-type-err' : null">
            <legend class="flabel">Type<app-field-marks [marks]="mark('typeCode', kind() === 'system')" /></legend>
            <div class="radios">
              @for (type of types(); track type.code) {
                <label class="check"><input type="radio" [formField]="draft().typeCode" [value]="type.code" />{{ type.label }}</label>
              }
            </div>
            <app-field-errors for="id-type-err" [errors]="errorsOf('typeCode')" />
          </fieldset>
          @if (kind() === 'system') {
            <fieldset class="field" id="w-column-classCode" [attr.aria-describedby]="'id-class-help' + (invalid('classCode') ? ' id-class-err' : '')">
              <legend class="flabel">Class<app-field-marks [marks]="mark('classCode', true)" /></legend>
              <div class="classpick">
                @for (plate of classes(); track plate.code) {
                  <label>
                    <input type="radio" [formField]="draft().classCode" [value]="plate.code" [attr.aria-label]="plate.spoken" />
                    <span aria-hidden="true">{{ plate.code }}<small>{{ plate.cycle }}</small></span>
                  </label>
                }
              </div>
              <p class="help" id="id-class-help">Sets the review cycle.</p>
              <app-field-errors for="id-class-err" [errors]="errorsOf('classCode')" />
            </fieldset>
          } @else {
            <div class="field">
              <span class="flabel">Class</span>
              <p class="vstate">
                <span class="cls" aria-hidden="true">{{ systemClass() ?? '?' }}</span>
                <span>{{ inheritedClass() }}</span>
              </p>
            </div>
          }
          <div class="field" id="w-column-ownerName">
            <span class="flabel" id="id-owner-label">Owner<app-field-marks [marks]="mark('ownerName')" /></span>
            @if (ownerOpen()) {
              <div class="cardfield" role="group" aria-labelledby="id-owner-label">
                <div class="cardfield__body fgrid">
                  <div class="field">
                    <label class="flabel" for="id-owner-name">Name</label>
                    <input class="input" id="id-owner-name" [formField]="draft().ownerName" [attr.aria-invalid]="invalid('ownerName') || null" [attr.aria-describedby]="invalid('ownerName') ? 'id-owner-name-err' : null" autocomplete="off" />
                    <app-field-errors for="id-owner-name-err" [errors]="errorsOf('ownerName')" />
                  </div>
                  <div class="field">
                    <label class="flabel" for="id-owner-email">Email</label>
                    <input class="input" type="email" id="id-owner-email" [formField]="draft().ownerEmail" [attr.aria-invalid]="invalid('ownerEmail') || null" [attr.aria-describedby]="invalid('ownerEmail') ? 'id-owner-email-err' : null" autocomplete="off" />
                    <app-field-errors for="id-owner-email-err" [errors]="errorsOf('ownerEmail')" />
                  </div>
                  <div class="span-2"><button class="btn btn--sm" type="button" (click)="closeOwner()" [disabled]="invalid('ownerName') || invalid('ownerEmail')">Done</button></div>
                </div>
              </div>
            } @else if (ownerName()) {
              <div class="contact" role="group" aria-labelledby="id-owner-label">
                <span class="avatar" aria-hidden="true">{{ ownerInitials() }}</span>
                <div>
                  <p class="contact__name">{{ ownerName() }}</p>
                  <p class="contact__meta">{{ ownerEmail() }}</p>
                </div>
                <button class="btn btn--sm" type="button" data-owner-button (click)="openOwner()" [attr.aria-label]="'Change the owner, ' + ownerName()">Change</button>
              </div>
            } @else {
              <div class="emptybox">
                <span>{{ inheritedOwner() ?? 'No owner yet.' }}</span>
                <button class="btn btn--sm" type="button" data-owner-button (click)="openOwner()"><app-icon name="plus" size="xs" />{{ kind() === 'component' ? 'Set an owner' : 'Add owner' }}</button>
              </div>
            }
          </div>
        </div>
      </div>
    </section>
  `,
})
export class IdentitySection {
  private readonly lookups = inject(LookupsService);
  private readonly injector = inject(Injector);
  private readonly host = inject<ElementRef<HTMLElement>>(ElementRef);

  protected readonly key = IDENTITY.key;
  protected readonly title = IDENTITY.title;
  protected readonly shortMax = SHORT_DESCRIPTION_MAX;

  /** The page's form: the record's draft. */
  readonly draft = input.required<FieldTree<RecordDraft>>();
  readonly kind = input.required<'system' | 'component'>();

  /** A component's system (its class, and its owner when the component has none). */
  readonly system = input<RecordResponse | undefined>();

  /** The columns changed since the record was read. */
  readonly edited = input<ReadonlySet<string>>(new Set());
  readonly status = input.required<SectionStatus>();

  /** The owner's form shows after Change, and once the API found a problem in it (it stays open while that is fixed). */
  private readonly openedOwner = linkedSignal<boolean, boolean>({
    source: () => this.invalid('ownerName') || this.invalid('ownerEmail'),
    computation: (problem, previous) => problem || (previous?.value ?? false),
  });

  protected readonly types = computed(() => {
    const current = this.draft().typeCode().value();
    return this.lookups.values('SystemType').filter((type) => type.isActive || type.code === current);
  });

  protected readonly classes = computed(() => {
    const current = this.draft().classCode().value();
    return this.lookups
      .values('SystemClass')
      .filter((value) => value.isActive || value.code === current)
      .map((value) => ({
        code: value.code,
        cycle: value.reviewCycleDays ? `${value.reviewCycleDays} d` : '—',
        spoken: value.reviewCycleDays ? `Class ${value.label}, reviewed every ${value.reviewCycleDays} days` : `Class ${value.label}`,
      }));
  });

  protected readonly systemClass = computed(() => this.system()?.classCode ?? null);

  protected readonly inheritedClass = computed(() => {
    const system = this.system();
    if (!system) {
      return 'Set by its system.';
    }

    const cycle = this.lookups.find('SystemClass', system.classCode)?.reviewCycleDays;
    return `Class ${system.classCode ?? '?'}, set by ${system.name}.${cycle ? ` Reviewed every ${cycle} days.` : ''}`;
  });

  protected readonly inheritedOwner = computed(() => {
    const system = this.system();
    return this.kind() === 'component' && system?.ownerName ? `Uses ${system.name}’s owner, ${system.ownerName}.` : null;
  });

  protected readonly ownerName = computed(() => this.draft().ownerName().value().trim());
  protected readonly ownerEmail = computed(() => this.draft().ownerEmail().value().trim());
  protected readonly ownerInitials = computed(() => initials(this.ownerName()));
  protected readonly shortLength = computed(() => this.draft().shortDescription().value().length);

  protected readonly ownerOpen = this.openedOwner.asReadonly();

  protected errorsOf(column: 'name' | 'aliases' | 'shortDescription' | 'typeCode' | 'classCode' | 'ownerName' | 'ownerEmail'): string[] {
    return messagesOf(this.draft()[column] as FieldTree<unknown>);
  }

  protected invalid(column: 'name' | 'aliases' | 'shortDescription' | 'typeCode' | 'classCode' | 'ownerName' | 'ownerEmail'): boolean {
    return this.errorsOf(column).length > 0;
  }

  protected mark(column: string, required = false): FieldMarks {
    return { required, local: false, edited: this.edited().has(column), todo: false };
  }

  protected openOwner(): void {
    this.openedOwner.set(true);
    afterNextRender(() => this.host.nativeElement.querySelector<HTMLElement>('#id-owner-name')?.focus(), { injector: this.injector });
  }

  protected closeOwner(): void {
    this.openedOwner.set(false);
    afterNextRender(() => this.host.nativeElement.querySelector<HTMLElement>('[data-owner-button]')?.focus(), { injector: this.injector });
  }
}
