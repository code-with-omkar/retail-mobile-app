import { Injectable, inject, signal } from '@angular/core';
import { ApiService } from './api.service';

export interface NewOrder { id: string; orderNumber: string; store?: string; }

const SOUND_KEY = 'qc-order-sound';
/** How often the server is asked for new orders. A browser slows this down for a tab in the background. */
export const CHECK_EVERY_MS = 15000;

interface Pending { items?: { id: string; orderNumber: string; store?: string; storeName?: string }[]; canOperate?: boolean; }

/**
 * Watches for new orders on every screen: a chime and a banner when one arrives, for those who may act on orders. Orders already waiting
 * when the portal is opened are not announced. Whether the chime sounds is remembered in this browser.
 */
@Injectable({ providedIn: 'root' })
export class NewOrdersService {
  private api = inject(ApiService);

  /** New orders not yet looked at, newest first. */
  readonly arrived = signal<NewOrder[]>([]);
  readonly soundOn = signal(readSound());
  /** The browser has not yet allowed sound: it does so after the first click or key press. */
  readonly blocked = signal(false);

  private known: Set<string> | null = null;
  private timer?: ReturnType<typeof setInterval>;
  private audio?: AudioContext;
  private asking = false;
  private run = 0;

  start() {
    this.stop();
    this.check();
    this.timer = setInterval(() => this.check(), CHECK_EVERY_MS);
  }

  /** Forgets everything, so the next person to sign in starts afresh. */
  stop() {
    clearInterval(this.timer);
    this.run++;
    this.asking = false;
    this.known = null;
    this.arrived.set([]);
    this.title(0);
  }

  check() {
    if (this.asking) return;
    this.asking = true;
    const run = this.run;
    this.api.get<Pending>('/orders/paged', { params: { status: ['Pending'], pageSize: 20 } }).subscribe({
      next: r => {
        if (run !== this.run) return;
        this.asking = false;
        const items = r.data?.items ?? [];
        const first = this.known === null;
        const fresh = first ? [] : items.filter(o => !this.known!.has(o.id));
        this.known = new Set([...(this.known ?? []), ...items.map(o => o.id)]);
        // Orders no longer waiting leave the banner: somebody has answered them.
        const waiting = new Set(items.map(o => o.id));
        const still = this.arrived().filter(o => waiting.has(o.id));
        const added = r.data?.canOperate === false ? [] : fresh.map(o => ({ id: o.id, orderNumber: o.orderNumber, store: o.storeName ?? o.store }));
        this.arrived.set([...added, ...still]);
        this.title(this.arrived().length);
        if (added.length && this.soundOn()) this.chime();
      },
      error: () => { if (run === this.run) this.asking = false; },
    });
  }

  seen() { this.arrived.set([]); this.title(0); }

  toggleSound() {
    const on = !this.soundOn();
    this.soundOn.set(on);
    try { localStorage.setItem(SOUND_KEY, on ? 'on' : 'off'); } catch { /* a private window: remembered until reload */ }
    if (on) this.chime(); // so the person hears what to listen for
  }

  /** Called on the first click or key press, which is when a browser lets a page make sound. */
  unlock() {
    if (!this.soundOn() && !this.blocked()) return;
    const audio = this.context();
    if (audio?.state === 'suspended') audio.resume().then(() => this.blocked.set(false), () => {});
    else if (audio) this.blocked.set(false);
  }

  /** Two short rising notes, made by the browser itself: no sound file. */
  chime() {
    const audio = this.context();
    if (!audio) return;
    if (audio.state === 'suspended') {
      this.blocked.set(true);
      audio.resume().catch(() => {});
      if ((audio.state as string) === 'suspended') return;
    }
    this.blocked.set(false);
    [880, 1320, 880, 1320].forEach((pitch, index) => {
      const at = audio.currentTime + index * 0.18;
      const tone = audio.createOscillator(), volume = audio.createGain();
      tone.frequency.value = pitch;
      volume.gain.setValueAtTime(0.0001, at);
      volume.gain.exponentialRampToValueAtTime(0.35, at + 0.02);
      volume.gain.exponentialRampToValueAtTime(0.0001, at + 0.16);
      tone.connect(volume).connect(audio.destination);
      tone.start(at);
      tone.stop(at + 0.17);
    });
  }

  private context(): AudioContext | undefined {
    if (!this.audio && typeof AudioContext !== 'undefined') this.audio = new AudioContext();
    return this.audio;
  }

  /** The number of new orders on the browser tab, so it is seen from another tab. */
  private title(count: number) {
    if (typeof document === 'undefined') return;
    const plain = document.title.replace(/^\(\d+\) /, '');
    document.title = count ? `(${count}) ${plain}` : plain;
  }
}

function readSound(): boolean {
  try { return localStorage.getItem(SOUND_KEY) !== 'off'; } catch { return true; }
}
