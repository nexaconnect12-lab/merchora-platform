import type {Facts, Changes} from './draft-facts.ts';

export const targets = ['name','brand','category','model','description'] as const;
export type Target = typeof targets[number];

export function canStage(key:Target, facts:Facts, changes:Changes, nameLocked:boolean) {
  return targets.includes(key) && facts[key]?.source !== 'UserConfirmed' &&
    (key==='name' ? !nameLocked : !changes[key]?.confirm);
}

export function reviewedText(key:Target, text:string) {
  const value = text.replace(/\r\n?/g,'\n').trim();
  if (!value || value.length > (key==='description'?2000:120) ||
      /[\x00-\x09\x0b-\x1f\x7f\u202a-\u202e\u2066-\u2069]/.test(value) ||
      (key!=='description' && value.includes('\n'))) return null;
  return value;
}
