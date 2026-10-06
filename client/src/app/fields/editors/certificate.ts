import { ChangeDetectionStrategy, Component } from '@angular/core';
import { type FieldTree, FormField } from '@angular/forms/signals';
import { ExpiryStamp } from '../../shared/expiry-tag';
import { Icon } from '../../shared/icon';
import { member } from '../values';
import { FieldErrorsView, FieldMarksView } from './editor-base';
import { ItemActions, ItemsEditorBase } from './items';

/** The parts of a certificate's form, in the sample's order; the last two go across both columns. */
const PARTS = [
  { key: 'subject', mono: true, required: true, wide: false, date: false },
  { key: 'issuer', mono: false, required: false, wide: false, date: false },
  { key: 'thumbprint', mono: true, required: false, wide: false, date: false },
  { key: 'expiresOn', mono: false, required: true, wide: false, date: true },
  { key: 'installedOn', mono: true, required: false, wide: true, date: false },
] as const;

/** Certificates as the sample's cards: subject, issuer, thumbprint, expiry, where it is installed and how it is renewed. */
@Component({
  selector: 'app-certificate-editor',
  imports: [ExpiryStamp, FieldErrorsView, FieldMarksView, FormField, Icon, ItemActions],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <div class="subfield" [class.is-local]="marks()?.local">
      @if (!ariaLabel() && !field().alone) {
        <div class="subfield__k"><span class="flabel">{{ field().label }}<app-field-marks [marks]="marks()" /></span></div>
      }
      @if (nodes().length === 0) {
        <div class="emptybox"><span>No certificates.</span></div>
      }
      @for (row of rows(); track row.key; let i = $index) {
        @let node = row.node;
        <div class="cardfield" [id]="id + '-' + i" role="group" [attr.aria-labelledby]="id + '-' + i + '-name'">
          <div class="cardfield__head">
            <app-icon name="cert" />
            <span class="kind">Certificate</span>
            <span class="cs__name" [id]="id + '-' + i + '-name'">{{ subjectOf(node) || 'New certificate' }}</span>
            <span class="cardfield__end">
              @if (expiresOf(node); as expires) {
                <app-expiry-stamp [expiresOn]="expires" />
              }
              @if (isList()) {
                <app-item-actions [index]="i" [count]="nodes().length" [what]="subjectOf(node) || 'certificate ' + (i + 1)" (moved)="move(i, $event)" (removed)="remove(i)" />
              }
            </span>
          </div>
          <div class="cardfield__body fgrid">
            @for (part of parts; track part.key) {
              <div class="field" [class.span-2]="part.wide">
                <label class="flabel" [for]="inputId(i, part.key)">
                  {{ labelOf(part.key) }}
                  @if (part.required) {
                    <span class="req" aria-hidden="true">*</span><span class="sr-only">(required)</span>
                  }
                </label>
                <input class="input" [class.mono]="part.mono" [attr.type]="part.date ? 'date' : null" [id]="inputId(i, part.key)" [formField]="text(node, part.key)" [attr.aria-invalid]="partErrors(node, part.key).length > 0 || null" [attr.aria-describedby]="partErrors(node, part.key).length > 0 ? inputId(i, part.key) + '-err' : null" autocomplete="off" />
                <app-field-errors [for]="inputId(i, part.key) + '-err'" [errors]="partErrors(node, part.key)" />
              </div>
            }
            <div class="field span-2">
              <label class="flabel" [for]="inputId(i, 'renewalNotes')">{{ labelOf('renewalNotes') }}</label>
              <textarea class="textarea" rows="2" [id]="inputId(i, 'renewalNotes')" [formField]="text(node, 'renewalNotes')" [attr.aria-invalid]="partErrors(node, 'renewalNotes').length > 0 || null" [attr.aria-describedby]="partErrors(node, 'renewalNotes').length > 0 ? inputId(i, 'renewalNotes') + '-err' : null"></textarea>
              <app-field-errors [for]="inputId(i, 'renewalNotes') + '-err'" [errors]="partErrors(node, 'renewalNotes')" />
            </div>
          </div>
        </div>
      }
      @if (isList()) {
        <div><button class="btn btn--sm" type="button" data-add (click)="add()"><app-icon name="plus" size="xs" />Add certificate</button></div>
      }
      <app-field-errors [for]="id + '-err'" [errors]="errors()" />
    </div>
  `,
})
export class CertificateEditor extends ItemsEditorBase {
  protected readonly itemType = 'certificate';
  protected readonly firstPart = 'subject';
  protected readonly parts = PARTS;

  protected subjectOf(node: FieldTree<unknown>): string {
    return member(node().value(), 'subject') ?? '';
  }

  /** The expiry date, when it is one, for the days tag in the card's head. */
  protected expiresOf(node: FieldTree<unknown>): string | null {
    const expires = member(node().value(), 'expiresOn');
    return expires && /^\d{4}-\d{2}-\d{2}$/.test(expires) ? expires : null;
  }
}
