import { readFileSync } from 'node:fs';
import { fileURLToPath } from 'node:url';

/**
 * Reads the front-end English translations so tests never hardcode UI strings:
 * `t('tripForm.save')` stays correct when a label is reworded.
 */
const enPath = fileURLToPath(new URL('../../front/public/i18n/en.json', import.meta.url));
const en = JSON.parse(readFileSync(enPath, 'utf8')) as Record<string, unknown>;

export function t(key: string, params: Record<string, string | number> = {}): string {
  const value = key.split('.').reduce<unknown>(
    (node, part) => (node && typeof node === 'object' ? (node as Record<string, unknown>)[part] : undefined),
    en,
  );
  if (typeof value !== 'string') {
    throw new Error(`Missing English translation for key "${key}"`);
  }
  return value.replace(/\{\{\s*(\w+)\s*\}\}/g, (_, name: string) => String(params[name] ?? ''));
}
