import type { TemplateDetails } from '../api/types';
import { SEEDED_TEMPLATES, templateCode } from '../shared/template-codes';

/** The sections every template has (spec 1, 4.2): they add nothing to tell templates apart. */
const CORE_SECTIONS = new Set(['overview', 'environments', 'supportContacts']);

/** A template as the create dialog offers it (the sample's template cards). */
export interface TemplateCard {
  readonly id: string;
  readonly name: string;
  readonly version: number;
  readonly description: string | null;
  /** "VND": a seeded template's code, or the first three letters of another's name. */
  readonly code: string;
  /** The titles of the sections it adds that the other templates on offer don't all have. */
  readonly adds: readonly string[];
  /** When it adds one section: what is in it ("repositories, build and deploy"). */
  readonly fields: string | null;
}

/**
 * The cards of the templates on offer, in the order given: what each adds compared with the others, so people can
 * tell them apart at a glance. Sections every template has (the core ones, and any every template on offer shares,
 * such as "Certificates and secrets") are left out.
 */
export function templateCards(templates: readonly TemplateDetails[]): TemplateCard[] {
  const shared = (key: string) => templates.length > 1 && templates.every((t) => t.sections.some((s) => s.key === key));
  return templates.map((template) => {
    const adds = template.sections.filter((section) => !CORE_SECTIONS.has(section.key) && !shared(section.key)).sort((a, b) => a.order - b.order);
    const only = adds.length === 1 ? adds[0]! : null;
    const fields = only
      ? template.fields
          .filter((field) => field.section === only.key)
          .sort((a, b) => a.order - b.order)
          .map((field) => field.label.charAt(0).toLowerCase() + field.label.slice(1))
          .join(', ')
      : null;
    return {
      id: template.id,
      name: template.name,
      version: template.currentVersion,
      description: template.description,
      code: templateCode(template.id, template.name),
      adds: adds.map((section) => section.title),
      fields: fields || null,
    };
  });
}

/**
 * The system type a template suggests: Infrastructure for the seeded Database server template (spec 2 section 3a), or
 * the type whose label starts its name ("Vended System" → Vended).
 */
export function suggestedType(templateName: string, types: readonly { readonly code: string; readonly label: string }[], templateId?: string): string | null {
  if (templateId?.toLowerCase() === SEEDED_TEMPLATES.databaseServer) {
    return types.find((type) => type.code.toLowerCase() === 'infrastructure')?.code ?? null;
  }

  const first = templateName.trim().split(/\s+/)[0]?.toLowerCase();
  return types.find((type) => type.label.toLowerCase() === first)?.code ?? null;
}
