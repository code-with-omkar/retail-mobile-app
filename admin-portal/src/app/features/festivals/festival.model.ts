import { OFFER_CARD_DESIGNS, OfferCardDesign } from '../../shared/components/offer-card/offer-card-designs';

export type Effect = 'none' | 'petals' | 'sparkles' | 'confetti';

/** A festival as `/admin/festivals` returns it. Dates are `yyyy-MM-dd`. */
export interface Festival {
  id: string;
  nameEnglish: string; nameMarathi: string;
  greetingEnglish: string | null; greetingMarathi: string | null;
  lineEnglish: string | null; lineMarathi: string | null;
  startDate: string; endDate: string;
  backgroundColor: string; textColor: string; accentColor: string;
  motif: string | null; effect: Effect; imageUrl: string | null; showOnWelcome?: boolean;
  welcomeAnimationUrl?: string | null; welcomeAnimationColor?: string | null;
  headerAnimationUrl?: string | null; headerAnimationColor?: string | null;
  status: 'Draft' | 'Published' | 'Off';
  when: 'Running' | 'Upcoming' | 'Past';
  warnings: string[];
}

/** What the form holds and what is sent to the server. */
export type FestivalForm = Omit<Festival, 'id' | 'status' | 'when' | 'warnings'>;

/** The longest a festival may run; the server refuses more. */
export const MAX_DAYS = 60;

export const EFFECTS: { key: Effect; name: string }[] = [
  { key: 'none', name: 'Nothing falls' }, { key: 'petals', name: 'Petals' }, { key: 'sparkles', name: 'Sparkles' }, { key: 'confetti', name: 'Confetti' },
];

const EFFECT_OF: Record<string, Effect> = { diwali: 'sparkles', ganesh: 'petals', navratri: 'petals', holi: 'confetti', sankranti: 'confetti', padwa: 'petals', eid: 'sparkles', christmas: 'confetti' };

/** The ready looks: the eight festival card designs. */
export const PRESETS: (OfferCardDesign & { effect: Effect })[] = OFFER_CARD_DESIGNS.filter(d => d.festive).map(d => ({ ...d, effect: EFFECT_OF[d.key] ?? 'none' }));

export const emptyForm = (): FestivalForm => ({
  nameEnglish: '', nameMarathi: '', greetingEnglish: '', greetingMarathi: '', lineEnglish: '', lineMarathi: '', startDate: '', endDate: '',
  backgroundColor: '#4A0E2E', textColor: '#FFFFFF', accentColor: '#FFC94D', motif: null, effect: 'none', imageUrl: null, showOnWelcome: false,
  welcomeAnimationUrl: null, welcomeAnimationColor: null, headerAnimationUrl: null, headerAnimationColor: null,
});

export const isColor = (value: string): boolean => /^#[0-9a-f]{6}$/i.test(value);

const luminance = (color: string): number => {
  const channel = (at: number) => {
    const v = parseInt(color.slice(at, at + 2), 16) / 255;
    return v <= 0.03928 ? v / 12.92 : Math.pow((v + 0.055) / 1.055, 2.4);
  };
  return 0.2126 * channel(1) + 0.7152 * channel(3) + 0.0722 * channel(5);
};

/** The WCAG contrast of two `#RRGGBB` colours, from 1 to 21. The server warns with the same figure. */
export function contrast(first: string, second: string): number {
  const a = luminance(first), b = luminance(second);
  return (Math.max(a, b) + 0.05) / (Math.min(a, b) + 0.05);
}

/** Dark or white, whichever reads better on a colour. */
export const readableOn = (color: string): string => (!isColor(color) || contrast(color, '#141118') >= contrast(color, '#FFFFFF') ? '#141118' : '#FFFFFF');

/** The number of days from the first to the last, both included; 0 when they are not a range. */
export function dayCount(start: string, end: string): number {
  const days = Math.round((Date.parse(end) - Date.parse(start)) / 86_400_000) + 1;
  return Number.isFinite(days) && days > 0 ? days : 0;
}
