import { CommonModule } from '@angular/common';
import { AfterViewInit, Component, ElementRef, EventEmitter, InjectionToken, Input, OnChanges, OnDestroy, Output, SimpleChanges, ViewChild, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { ApiService } from '../../../core/services/api.service';
import { ConfigService } from '../../../core/services/config.service';

export const MAX_ANIMATION_BYTES = 500 * 1024;

/** Plays the animation at `path` inside `container`; the returned function stops and removes it. */
export type AnimationPlayer = (container: HTMLElement, path: string) => Promise<() => void>;

/** The light player draws only what is in the file: it cannot run script. Loaded only when a preview is shown. Tests replace it. */
export const ANIMATION_PLAYER = new InjectionToken<AnimationPlayer>('animation player', {
  providedIn: 'root',
  factory: () => async (container: HTMLElement, path: string) => {
    const lottie = (await import('lottie-web/build/player/lottie_light')).default;
    const animation = lottie.loadAnimation({ container, path, renderer: 'svg', loop: true, autoplay: true, rendererSettings: { preserveAspectRatio: 'xMidYMid meet' } });
    return () => animation.destroy();
  },
});

interface Uploaded { url: string; width: number; height: number; seconds: number; suggestedColor: string | null; }

/**
 * One Lottie (.json) animation with the colour painted around it, previewed in the shape of the place it will appear. The colour is suggested
 * from the file and can be changed.
 */
@Component({
  selector: 'app-animation-field',
  standalone: true,
  imports: [CommonModule, FormsModule],
  template: `
    <div class="card">
      <div class="head"><strong>{{ label }}</strong><small>{{ hint }}</small></div>
      <div class="body">
        <figure [class.tall]="tall" [style.aspectRatio]="shape" [style.background]="url ? (color || fallback) : null">
          <div #stage class="stage"></div>
          <span class="empty" *ngIf="!url">No animation</span>
        </figure>
        <div class="controls">
          <label class="choose">{{ busy() ? 'Uploading…' : url ? 'Replace file' : 'Choose .json file' }}<input type="file" accept=".json,application/json" [disabled]="busy()" (change)="picked($event)" /></label>
          <ng-container *ngIf="url">
            <label class="colour">Colour around it<span><input type="color" [attr.aria-label]="label + ' colour'" [ngModel]="color || fallback" [ngModelOptions]="{ standalone: true }" (ngModelChange)="setColor($event)" /><code>{{ color || fallback }}</code></span></label>
            <button type="button" class="remove" [disabled]="busy()" (click)="remove()">Remove animation</button>
          </ng-container>
          <small *ngIf="note()">{{ note() }}</small>
          <p class="error" role="alert" *ngIf="error()">{{ error() }}</p>
        </div>
      </div>
    </div>
  `,
  styles: [`
    .card{display:grid;gap:8px;color:var(--ink)}
    .head{display:grid;gap:2px;font-size:12px}
    small{color:var(--muted);font-size:11px}
    .body{display:flex;gap:12px;flex-wrap:wrap;align-items:flex-start}
    figure{margin:0;position:relative;width:240px;border:1px solid var(--line);border-radius:16px;background:#fff;overflow:hidden}
    figure.tall{width:130px}
    .stage{position:absolute;inset:0}
    .empty{position:absolute;inset:0;display:grid;place-items:center;font-size:11px;color:#5E5A66}
    .controls{display:grid;gap:8px;justify-items:start;font-size:12px}
    .choose{position:relative;border:1px solid var(--ink);border-radius:999px;padding:7px 16px;font-size:11px;font-weight:800;background:#fff;color:#141118;cursor:pointer}
    .choose input{position:absolute;opacity:0;width:1px;height:1px}
    .choose:focus-within{outline:2px solid var(--ink);outline-offset:2px}
    .colour{display:grid;gap:4px;font-weight:700}
    .colour span{display:flex;gap:8px;align-items:center}
    .remove{border:0;background:none;color:var(--danger);font:700 11px inherit;cursor:pointer;padding:0}
    .error{margin:0;color:var(--danger);font-weight:700}
  `],
})
export class AnimationFieldComponent implements OnChanges, AfterViewInit, OnDestroy {
  @Input() label = 'Animation';
  @Input() hint = '';
  /** The shape of the place it appears in, as CSS writes it (for example `9 / 16`). */
  @Input() shape = '2 / 1';
  @Input() tall = false;
  @Input() url: string | null | undefined = null;
  @Input() color: string | null | undefined = null;
  /** Used when the file suggests no colour. */
  @Input() fallback = '#141118';
  @Output() urlChange = new EventEmitter<string | null>();
  @Output() colorChange = new EventEmitter<string | null>();
  @ViewChild('stage') stage?: ElementRef<HTMLElement>;

  private readonly api = inject(ApiService);
  private readonly config = inject(ConfigService);
  private readonly play = inject(ANIMATION_PLAYER);
  readonly busy = signal(false);
  readonly error = signal<string | null>(null);
  readonly note = signal<string | null>(null);
  private stop?: () => void;
  private asked = 0;

  ngAfterViewInit() { this.show(); }
  ngOnChanges(changes: SimpleChanges) { if (changes['url'] && !changes['url'].firstChange) this.show(); }
  ngOnDestroy() { this.asked++; this.stop?.(); }

  picked(event: Event) {
    const input = event.target as HTMLInputElement;
    const file = input.files?.[0];
    input.value = '';
    if (file) this.take(file);
  }

  take(file: File) {
    if (this.busy()) return;
    this.error.set(null); this.note.set(null);
    if (!file.name.toLowerCase().endsWith('.json')) { this.error.set('Choose a Lottie .json file.'); return; }
    if (file.size > MAX_ANIMATION_BYTES) { this.error.set('The animation must be 500 KB or smaller.'); return; }
    const data = new FormData();
    data.append('file', file);
    this.busy.set(true);
    this.api.post<Uploaded>('/admin/festivals/animation', data).subscribe({
      next: r => {
        this.busy.set(false);
        const made = r.data;
        if (!made) { this.error.set('Could not upload the animation.'); return; }
        this.note.set(`${made.width} × ${made.height}, ${made.seconds} s`);
        this.url = made.url;
        this.urlChange.emit(made.url);
        this.setColor(made.suggestedColor ?? this.fallback);
        this.show();
      },
      error: e => { this.busy.set(false); this.error.set(e?.error?.message ?? e?.message ?? 'Could not upload the animation.'); },
    });
  }

  setColor(value: string) {
    this.color = value.toUpperCase();
    this.colorChange.emit(this.color);
  }

  remove() {
    this.url = null; this.color = null; this.note.set(null); this.error.set(null);
    this.urlChange.emit(null); this.colorChange.emit(null);
    this.show();
  }

  private show() {
    const request = ++this.asked;
    this.stop?.(); this.stop = undefined;
    const url = this.url, container = this.stage?.nativeElement;
    if (!url || !container) return;
    const full = url.startsWith('/') ? this.config.getBaseUrl().replace(/\/api\/?$/, '') + url : url;
    this.play(container, full).then(
      stop => { if (request === this.asked) this.stop = stop; else stop(); },
      () => { if (request === this.asked) this.error.set('The preview could not be played.'); },
    );
  }
}
