import { HttpClient } from '@angular/common/http';
import { Injectable, inject, signal } from '@angular/core';
import { firstValueFrom } from 'rxjs';
import { apiBase, type Schemas } from '../api/types';

export type ExportTheme = Schemas['ExportThemeResponse'];
export type ExportThemeLogo = Schemas['ExportThemeLogoResponse'];
export type UpdateExportTheme = Schemas['UpdateExportThemeRequest'];

/** Letter or A4, as the API names them. */
export type Paper = 'letter' | 'a4';

/** The fonts a theme may choose (the API's ThemeRules.Fonts). */
export const THEME_FONTS = ['Barlow Condensed', 'Public Sans'] as const;

/** The contrast white text needs on the accent (WCAG 2.2 AA, as the API checks it). */
export const MIN_CONTRAST = 4.5;

/** The largest logo the API takes. */
export const MAX_LOGO_BYTES = 1024 * 1024;

/** The theme every export uses until an Administrator saves one: Direction A, no organization, Letter paper. */
export const DEFAULT_THEME = {
  organizationName: null,
  logo: null,
  accent: '#111B27',
  headingFont: 'Barlow Condensed',
  bodyFont: 'Public Sans',
  footerLine: null,
  paper: 'letter',
} as const;

/** True for "#RRGGBB". */
export function isColour(value: string): boolean {
  return /^#[0-9A-Fa-f]{6}$/.test(value);
}

/** The contrast of white text on a "#RRGGBB" colour, from 1 to 21 (WCAG's relative luminance). */
export function contrastWithWhite(hex: string): number {
  const channel = (at: number) => {
    const c = parseInt(hex.slice(at, at + 2), 16) / 255;
    return c <= 0.03928 ? c / 12.92 : Math.pow((c + 0.055) / 1.055, 2.4);
  };
  const luminance = 0.2126 * channel(1) + 0.7152 * channel(3) + 0.0722 * channel(5);
  return 1.05 / (luminance + 0.05);
}

/** "17.3:1", rounded down as the API words it, so a ratio just short of 4.5 never reads "4.5:1". */
export function ratioText(ratio: number): string {
  return `${(Math.floor(ratio * 10) / 10).toFixed(1)}:1`;
}

/**
 * The export theme (sub-project 3 spec 3c): `GET settings/export-theme` for everyone (the export dialog's paper, the
 * page's form), `PUT settings/export-theme` and `PUT settings/export-theme/logo` for Administrators. The theme last read
 * or saved is kept, so the export dialog knows the paper without asking again.
 */
@Injectable({ providedIn: 'root' })
export class ExportThemes {
  private readonly http = inject(HttpClient);
  private readonly last = signal<ExportTheme | null>(null);

  /** The theme last read or saved, or null before the first read. */
  readonly current = this.last.asReadonly();

  async load(): Promise<ExportTheme> {
    const theme = await firstValueFrom(this.http.get<ExportTheme>(`${apiBase}/settings/export-theme`));
    this.last.set(theme);
    return theme;
  }

  /** Reads the theme once; later calls are answered from the first read (or the last save). */
  async ensure(): Promise<ExportTheme> {
    return this.last() ?? this.load();
  }

  async save(theme: UpdateExportTheme): Promise<ExportTheme> {
    const saved = await firstValueFrom(this.http.put<ExportTheme>(`${apiBase}/settings/export-theme`, theme));
    this.last.set(saved);
    return saved;
  }

  /** Uploads a logo for the next save, which names it by its id. */
  uploadLogo(file: File): Promise<ExportThemeLogo> {
    const form = new FormData();
    form.append('file', file, file.name);
    return firstValueFrom(this.http.put<ExportThemeLogo>(`${apiBase}/settings/export-theme/logo`, form));
  }

  /** Where the saved logo is served (the id makes a new logo a new address). */
  logoUrl(logo: ExportThemeLogo): string {
    return `${apiBase}/settings/export-theme/logo?v=${encodeURIComponent(logo.id)}`;
  }
}
