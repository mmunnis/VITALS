import { ChangeDetectionStrategy, Component, DestroyRef, ElementRef, Injector, afterNextRender, computed, effect, inject, signal, untracked, viewChild } from '@angular/core';
import { Editor } from '@tiptap/core';
import { Image } from '@tiptap/extension-image';
import { Link } from '@tiptap/extension-link';
import { Table, TableCell, TableHeader, TableRow } from '@tiptap/extension-table';
import { Placeholder } from '@tiptap/extensions';
import { StarterKit } from '@tiptap/starter-kit';
import { apiBase } from '../../api/types';
import { Icon, type IconName } from '../../shared/icon';
import { EditContext } from '../edit-context';
import { FieldEditorBase, FieldErrorsView, FieldMarksView, describedBy, messagesOf } from './editor-base';
import { type ChosenImage, InsertImage } from './insert-image';

/** Link addresses the server keeps (spec 1, 11): web, mail and a record's own files. */
const ALLOWED_LINK = /^(https?:|mailto:|attachment:)/i;

const ATTACHMENT = /^attachment:([0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12})$/i;

/**
 * Images are only ever a record's own files (`attachment:{id}`, spec 1, 4.4). The editor shows the file from the API and
 * keeps the `attachment:` address in what it writes; an image from anywhere else isn't read in at all.
 */
const AttachmentImage = Image.extend({
  parseHTML() {
    return [{ tag: 'img[src^="attachment:"]' }];
  },
  addNodeView() {
    return ({ node }) => {
      const image = document.createElement('img');
      const id = ATTACHMENT.exec(String(node.attrs['src'] ?? ''))?.[1];
      if (id) {
        image.src = `${apiBase}/attachments/${id.toLowerCase()}`;
      }

      image.alt = String(node.attrs['alt'] ?? '');
      return { dom: image };
    };
  },
});

/** Links carry their address and nothing else (no target, rel or class), which is all the server keeps. */
const AddressLink = Link.extend({
  addAttributes() {
    return { href: { default: null, parseHTML: (element: HTMLElement) => element.getAttribute('href') } };
  },
});

/** A table is written as rows and cells only: no column widths or inline styles, which the server would drop anyway. */
const PlainTable = Table.extend({
  renderHTML() {
    return ['table', ['tbody', 0]];
  },
});

/**
 * The editor's schema: exactly the server's sanitized subset (spec 1, 4.4: p, h3, h4, strong, em, code, pre, ul, ol,
 * li, a[href], blockquote, table, thead, tbody, tr, th, td, br, img[src=attachment:]). Anything pasted outside it is
 * dropped by the schema before it reaches the record, and the server sanitizes again on save.
 */
export function richTextExtensions(placeholder: string) {
  return [
    StarterKit.configure({
      heading: { levels: [3, 4] },
      strike: false,
      underline: false,
      horizontalRule: false,
      trailingNode: false,
      link: false,
    }),
    AddressLink.configure({
      openOnClick: false,
      autolink: true,
      linkOnPaste: true,
      defaultProtocol: 'https',
      // Links open safely when they are read (fields/rich-text.ts); here they are only addresses.
      HTMLAttributes: { target: null, rel: null, class: null },
      isAllowedUri: (url) => ALLOWED_LINK.test(url),
    }),
    PlainTable.configure({ resizable: false }),
    TableRow,
    TableHeader,
    TableCell,
    AttachmentImage.configure({ inline: false, allowBase64: false }),
    Placeholder.configure({ placeholder }),
  ];
}

interface ToolbarButton {
  readonly label: string;
  readonly icon: IconName;
  readonly active: (editor: Editor) => boolean;
  readonly run: (editor: Editor) => void;
}

/** The sample's toolbar: bold and italic, the two lists, then link and code (and, on the edit page, Insert image). */
const TOOLBAR: readonly (ToolbarButton | 'sep')[] = [
  { label: 'Bold', icon: 'bold', active: (e) => e.isActive('bold'), run: (e) => e.chain().focus().toggleBold().run() },
  { label: 'Italic', icon: 'italic', active: (e) => e.isActive('italic'), run: (e) => e.chain().focus().toggleItalic().run() },
  'sep',
  { label: 'Bulleted list', icon: 'list', active: (e) => e.isActive('bulletList'), run: (e) => e.chain().focus().toggleBulletList().run() },
  { label: 'Numbered list', icon: 'olist', active: (e) => e.isActive('orderedList'), run: (e) => e.chain().focus().toggleOrderedList().run() },
  'sep',
  { label: 'Add link', icon: 'link', active: (e) => e.isActive('link'), run: () => undefined },
  { label: 'Code', icon: 'code', active: (e) => e.isActive('code'), run: (e) => e.chain().focus().toggleCode().run() },
];

/** Insert image: on the edit page only, where the record's files are (the approved sample uploads.html). */
const IMAGE: readonly (ToolbarButton | 'sep')[] = ['sep', { label: 'Insert image', icon: 'image', active: () => false, run: () => undefined }];

/**
 * Rich text in Tiptap (MIT, loaded only with the edit page's rich-text fields), limited to the server's sanitized subset.
 * It writes the HTML into the draft as it changes ('' when empty) and takes a new value from outside (Discard, a
 * merge) without counting it as an edit. The toolbar is one tab stop; the arrow keys move along it.
 */
@Component({
  selector: 'app-rich-text-editor',
  imports: [FieldErrorsView, FieldMarksView, Icon, InsertImage],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <div class="field" [class.is-local]="marks()?.local">
      @if (!ariaLabel()) {
        <span class="flabel" [id]="id + '-label'">{{ field().label }}<app-field-marks [marks]="marks()" /></span>
      }
      <div class="rtx" [class.is-invalid]="errors().length > 0">
        <div class="rtx__bar" role="toolbar" [attr.aria-label]="'Formatting for ' + (ariaLabel() ?? field().label)">
          @for (button of toolbar; track $index) {
            @if (button === 'sep') {
              <span class="rtx__sep" aria-hidden="true"></span>
            } @else {
              <button class="rtx__btn" type="button" [attr.aria-label]="button.label" [attr.aria-pressed]="pressed()[$index]" [tabindex]="$index === stop() ? 0 : -1" (mousedown)="$event.preventDefault()" (click)="press(button, $index)" (keydown)="moveAlong($event)">
                <app-icon [name]="button.icon" />
              </button>
            }
          }
        </div>
        @if (linking()) {
          <div class="rtx__link">
            <div class="field">
              <label class="help" [for]="id + '-href'">Link address</label>
              <input class="input input--sm mono" [id]="id + '-href'" #href type="url" placeholder="https://" [value]="linkHref()" (keydown.enter)="applyLink(href.value, $event)" (keydown.escape)="closeLink()" />
            </div>
            <button class="btn btn--sm" type="button" (click)="applyLink(href.value)">Apply</button>
            @if (linkHref()) {
              <button class="btn btn--sm" type="button" (click)="applyLink('')">Remove link</button>
            }
            <button class="btn btn--sm btn--quiet" type="button" (click)="closeLink()">Cancel</button>
          </div>
        }
        <div #area></div>
      </div>
      @if (field().help && !ariaLabel()) {
        <p class="help" [id]="id + '-help'">{{ field().help }}</p>
      }
      <app-field-errors [for]="id + '-err'" [errors]="errors()" />
    </div>
    @if (images) {
      <app-insert-image [field]="ariaLabel() ?? field().label" (inserted)="insertImage($event)" />
    }
  `,
})
export class RichTextEditor extends FieldEditorBase {
  private readonly area = viewChild.required<ElementRef<HTMLElement>>('area');
  private readonly host = inject<ElementRef<HTMLElement>>(ElementRef);
  private readonly injector = inject(Injector);
  private readonly insertDialog = viewChild(InsertImage);

  /** On the edit page, images come from the record's own files. */
  protected readonly images = inject(EditContext, { optional: true }) !== null;

  protected readonly toolbar = this.images ? [...TOOLBAR, ...IMAGE] : TOOLBAR;
  protected readonly errors = computed(() => messagesOf(this.control()));

  /** The toolbar's one tab stop (its first button until the arrow keys move it). */
  protected readonly stop = signal(0);

  /** Whether each toolbar button's format is on where the cursor is. */
  protected readonly pressed = signal<readonly (boolean | null)[]>(this.toolbar.map(() => null));

  protected readonly linking = signal(false);
  protected readonly linkHref = signal('');

  private editor: Editor | null = null;

  /** The last HTML the editor itself wrote, so its own changes coming back aren't loaded into it again. */
  private written: string | null = null;

  private readonly describedBy = computed(() => describedBy(this.field().help && !this.ariaLabel() && `${this.id}-help`, this.errors().length > 0 && `${this.id}-err`));

  constructor() {
    super();
    afterNextRender(() => this.create());
    inject(DestroyRef).onDestroy(() => this.editor?.destroy());

    // A value set from outside the editor (Discard, a merge, the record reloaded) replaces what it shows.
    effect(() => {
      const value = this.text();
      if (this.editor && value !== this.written) {
        untracked(() => {
          this.written = value;
          this.editor?.commands.setContent(value, { emitUpdate: false });
        });
      }
    });

    // The editable area's name, description and state follow the field.
    effect(() => {
      const attributes = this.attributes();
      untracked(() => this.editor?.setOptions({ editorProps: { attributes } }));
    });
  }

  private readonly text = computed(() => {
    const value = this.control()().value();
    return typeof value === 'string' ? value : '';
  });

  private readonly attributes = computed<Record<string, string>>(() => {
    const attributes: Record<string, string> = { class: 'rtx__area rte', role: 'textbox', 'aria-multiline': 'true' };
    const name = this.ariaLabel();
    if (name) {
      attributes['aria-label'] = name;
    } else {
      attributes['aria-labelledby'] = `${this.id}-label`;
    }

    const described = this.describedBy();
    if (described) {
      attributes['aria-describedby'] = described;
    }

    if (this.errors().length > 0) {
      attributes['aria-invalid'] = 'true';
    }

    return attributes;
  });

  private create(): void {
    this.written = this.text();
    this.editor = new Editor({
      element: this.area().nativeElement,
      extensions: richTextExtensions('Write here. Paragraphs, lists, links and code.'),
      content: this.written,
      // Nothing is injected into the page: the few rules ProseMirror needs are in styles/edit.css.
      injectCSS: false,
      editorProps: { attributes: this.attributes() },
      onUpdate: ({ editor }) => {
        this.written = editor.isEmpty ? '' : editor.getHTML();
        this.control()().value.set(this.written);
      },
      onTransaction: ({ editor }) => this.pressed.set(this.toolbar.map((button) => (button === 'sep' ? null : button.active(editor)))),
    });
  }

  protected press(button: ToolbarButton, index: number): void {
    this.stop.set(index);
    if (!this.editor) {
      return;
    }

    if (button.icon === 'image') {
      this.insertDialog()?.open();
      return;
    }

    if (button.icon === 'link') {
      this.linkHref.set(String(this.editor.getAttributes('link')['href'] ?? ''));
      this.linking.set(true);
      afterNextRender(() => this.host.nativeElement.querySelector<HTMLInputElement>(`#${this.id}-href`)?.focus(), { injector: this.injector });
      return;
    }

    button.run(this.editor);
  }

  /** Links the selection to an address (or takes the link off when the address is empty), and goes back to the text. */
  protected applyLink(href: string, event?: Event): void {
    event?.preventDefault();
    const address = href.trim();
    const chain = this.editor?.chain().focus().extendMarkRange('link');
    if (!address) {
      chain?.unsetLink().run();
    } else if (ALLOWED_LINK.test(address) || !/^[a-z][a-z0-9+.-]*:/i.test(address)) {
      chain?.setLink({ href: ALLOWED_LINK.test(address) ? address : `https://${address}` }).run();
    }

    this.linking.set(false);
  }

  /** Puts the chosen image where the cursor was, as `attachment:{id}` with its alt text. */
  protected insertImage(image: ChosenImage): void {
    this.editor?.chain().focus().setImage({ src: `attachment:${image.id}`, alt: image.alt }).run();
  }

  protected closeLink(): void {
    this.linking.set(false);
    this.editor?.commands.focus();
  }

  /** Left and right (and Home and End) move along the toolbar. */
  protected moveAlong(event: KeyboardEvent): void {
    const buttons = [...this.host.nativeElement.querySelectorAll<HTMLButtonElement>('.rtx__btn')];
    const current = buttons.indexOf(event.target as HTMLButtonElement);
    if (current < 0) {
      return;
    }

    const next =
      event.key === 'ArrowRight' ? (current + 1) % buttons.length
      : event.key === 'ArrowLeft' ? (current - 1 + buttons.length) % buttons.length
      : event.key === 'Home' ? 0
      : event.key === 'End' ? buttons.length - 1
      : null;
    if (next !== null) {
      event.preventDefault();
      buttons[next]!.focus();
      this.stop.set(this.toolbar.indexOf(this.toolbar.filter((b) => b !== 'sep')[next]!));
    }
  }
}
